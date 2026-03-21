# 🌐 Starfall: Dominion — Online Multiplayer Implementation Plan

## Table of Contents

1. [Executive Summary](#1-executive-summary)
2. [Current Architecture Audit](#2-current-architecture-audit)
3. [Phase 1 — Authentication & User Accounts](#3-phase-1--authentication--user-accounts)
4. [Phase 2 — Server-Side Game Logic](#4-phase-2--server-side-game-logic)
5. [Phase 3 — Persistent Game State & Async Play](#5-phase-3--persistent-game-state--async-play)
6. [Phase 4 — Matchmaking & Game Lobby](#6-phase-4--matchmaking--game-lobby)
7. [Phase 5 — Real-Time Notifications](#7-phase-5--real-time-notifications)
8. [Phase 6 — Frontend Integration](#8-phase-6--frontend-integration)
9. [Phase 7 — Security & Anti-Cheat](#9-phase-7--security--anti-cheat)
10. [Phase 8 — Testing Strategy](#10-phase-8--testing-strategy)
11. [Phase 9 — Deployment & Infrastructure](#11-phase-9--deployment--infrastructure)
12. [Database Schema Reference](#12-database-schema-reference)
13. [API Endpoint Reference](#13-api-endpoint-reference)
14. [Resolved Design Decisions](#14-resolved-design-decisions)

---

## 1. Executive Summary

This document describes how to transform Starfall: Dominion from a **local-only, frontend-driven** game into a **fully online, asynchronous multiplayer** experience where:

- Players create accounts, sign in, and maintain a persistent identity.
- All game logic (movement, combat, economy, victory) executes on the **backend API**, making the frontend a pure UI layer.
- Game state is persisted in the database so players can take turns **asynchronously** (like chess by mail) — no requirement for both players to be online simultaneously.
- Players are notified when it's their turn.
- The system is secure against client-side cheating.

### Guiding Principles

| Principle | Why |
|---|---|
| **Server is the authority** | Prevents cheating; clients send *intents*, server validates and applies them. |
| **Async-first, real-time optional** | Core loop works without WebSockets; SignalR is layered on for UX polish. |
| **Incremental migration** | Each phase is independently deployable; local play continues to work throughout. |
| **Minimal new dependencies** | Use ASP.NET Core Identity (already in the ecosystem) and EF Core (already used). |

---

## 2. Current Architecture Audit

### What exists today

| Layer | Status | Details |
|---|---|---|
| **Frontend (Nuxt 4 / Vue 3)** | ✅ Fully built | `Game.vue` contains ALL game logic — movement, combat, gold/income, flag capture, doomsday, victory detection, unit purchasing. |
| **Backend (ASP.NET Core 8)** | 🟡 Partial | `MapsController` with full CRUD. `GameLogicService` exists but only wraps map operations. The `AddGameTables` migration is **empty** — no game tables in the database yet. |
| **Database (Azure SQL)** | 🟡 Partial | `Maps` and `TerrainCells` tables exist. No `Users`, `Games`, `GameUnits`, or `GameActions` tables. |
| **Auth** | ❌ None | No user accounts, no authentication, no authorization. |
| **Composables** | 🟡 Scaffolded | `useGameApi.ts` has methods for `createGame`, `moveUnit`, `attackUnit`, etc., but **no backend controllers handle these routes yet**. |
| **API Types** | ✅ Defined | `apiTypes.ts` has `GameDto`, `GameDetailDto`, `GameUnitDto`, `FlagStateDto`, `GameActionDto` — these are a great contract to build toward. |

### Key files to understand

| File | Role |
|---|---|
| `components/Game/Game.vue` | ~1000 lines of game logic + UI (lines 256–932 are pure logic) |
| `types/gameTypes.ts` | `Unit`, `GameState`, `Player`, hex math helpers |
| `types/apiTypes.ts` | DTO shapes the frontend expects from the API |
| `data/unitDefinitions.ts` | Unit stats, costs, animations — **canonical source of balance data** |
| `utils/Terrainconfig.ts` | Terrain rules (walkable, damage, spawn) |
| `composables/useGameApi.ts` | Frontend API client (methods already match planned endpoints) |
| `Starfall-Dominion.Api/Services/GameLogicService.cs` | Currently only maps; will become the core game engine |
| `Starfall-Dominion.Api/Data/MapDbContext.cs` | EF Core context — needs `Games`, `GameUnits`, etc. |

---

## 3. Phase 1 — Authentication & User Accounts

### Goal
Players can register, log in, and have a persistent identity tied to their games.

### Approach: ASP.NET Core Identity + JWT

Use **ASP.NET Core Identity** for user management (password hashing, account lockout) with **JWT bearer tokens** for stateless API authentication. This avoids session/cookie complexity for a SPA. An email address is **required** at registration but email verification is **not enforced** — accounts are active immediately upon creation.

### 3.1 Backend Changes

#### 3.1.1 Add NuGet Packages

```xml
<!-- MapAPI.csproj -->
<PackageReference Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="8.0.0" />
<PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="8.0.0" />
```

#### 3.1.2 Create the User Model

```
Starfall-Dominion.Api/Models/AppUser.cs
```

```csharp
using Microsoft.AspNetCore.Identity;

namespace MapAPI.Models;

public class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    // Stats (denormalized for quick reads)
    public int GamesPlayed { get; set; }
    public int GamesWon { get; set; }
    public int GamesLost { get; set; }
    public int Elo { get; set; } = 1000; // Placeholder — Elo calculation is post-MVP; field exists to avoid a future migration

    // Navigation
    public ICollection<Game> GamesAsPlayer1 { get; set; } = new List<Game>();
    public ICollection<Game> GamesAsPlayer2 { get; set; } = new List<Game>();
}
```

#### 3.1.3 Update `MapDbContext` → `AppDbContext`

Rename the context and inherit from `IdentityDbContext<AppUser>` instead of `DbContext`:

```csharp
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

public class AppDbContext : IdentityDbContext<AppUser>
{
    public DbSet<Map> Maps { get; set; }
    public DbSet<TerrainCell> TerrainCells { get; set; }
    public DbSet<Game> Games { get; set; }
    public DbSet<GameUnit> GameUnits { get; set; }
    public DbSet<GameFlag> GameFlags { get; set; }
    public DbSet<GameAction> GameActions { get; set; }

    // ... existing OnModelCreating + new entity configs
}
```

> **Migration note:** You can also keep the name `MapDbContext` to reduce churn, and just change the base class. Either way, generate a new migration after this change.

#### 3.1.4 Create `AuthController`

```
Starfall-Dominion.Api/Controllers/AuthController.cs
```

| Endpoint | Method | Auth | Description |
|---|---|---|---|
| `POST /api/auth/register` | Public | ❌ | Create account (email, password, displayName) |
| `POST /api/auth/login` | Public | ❌ | Returns JWT access token + refresh token |
| `POST /api/auth/refresh` | Public | ❌ | Exchange refresh token for new access token |
| `GET /api/auth/me` | Authenticated | ✅ | Return current user profile + stats |
| `PUT /api/auth/me` | Authenticated | ✅ | Update display name |
| `POST /api/auth/logout` | Authenticated | ✅ | Invalidate refresh token |

> **Email policy:** Email is a required registration field but accounts are **immediately active** with no verification step. ASP.NET Identity's `EmailConfirmed` column is present in the schema and can be enforced later without a migration.

**Registration Request:**
```json
{
  "email": "player@example.com",
  "password": "SecureP@ss1",
  "displayName": "StarCommander42"
}
```

**Login Response:**
```json
{
  "accessToken": "eyJhbG...",
  "refreshToken": "d4f8a2...",
  "expiresIn": 3600,
  "user": {
    "id": "guid-here",
    "displayName": "StarCommander42",
    "email": "player@example.com",
    "gamesPlayed": 12,
    "gamesWon": 7,
    "elo": 1150
  }
}
```

#### 3.1.5 Configure JWT in `Program.cs`

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetimeLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
    });

builder.Services.AddAuthorization();
```

Add to `appsettings.json`:
```json
{
  "Jwt": {
    "Key": "your-256-bit-secret-key-change-in-production",
    "Issuer": "StarfallDominion",
    "Audience": "StarfallDominion",
    "AccessTokenExpirationMinutes": 60,
    "RefreshTokenExpirationDays": 30
  }
}
```

#### 3.1.6 Refresh Token Storage

Create a `RefreshToken` model stored in the database:

```csharp
public class RefreshToken
{
    public int Id { get; set; }
    public string Token { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsRevoked { get; set; }

    public AppUser User { get; set; } = null!;
}
```

### 3.2 Frontend Changes

#### 3.2.1 Create `composables/useAuth.ts`

```typescript
export const useAuth = () => {
  const config = useRuntimeConfig()
  const baseUrl = config.public.apiBase
  const user = useState<UserDto | null>('auth-user', () => null)
  const token = useState<string | null>('auth-token', () => null)

  // On app init, load token from localStorage
  const init = () => {
    if (import.meta.client) {
      token.value = localStorage.getItem('accessToken')
    }
  }

  const register = async (email: string, password: string, displayName: string) => { ... }
  const login = async (email: string, password: string) => { ... }
  const logout = () => { ... }
  const refreshToken = async () => { ... }
  const getMe = async () => { ... }

  // Helper: returns headers with Authorization bearer token
  const authHeaders = computed(() => ({
    Authorization: token.value ? `Bearer ${token.value}` : ''
  }))

  return { user, token, init, register, login, logout, refreshToken, getMe, authHeaders }
}
```

#### 3.2.2 Create Auth Pages

| Page | Route | Description |
|---|---|---|
| `pages/login.vue` | `/login` | Email + password login form |
| `pages/register.vue` | `/register` | Registration form with display name |
| `pages/profile.vue` | `/profile` | View stats, change display name |

#### 3.2.3 Auth Middleware

Create `middleware/auth.ts` to protect game routes:

```typescript
export default defineNuxtRouteMiddleware((to) => {
  const { user } = useAuth()
  if (!user.value && to.path.startsWith('/online')) {
    return navigateTo('/login')
  }
})
```

#### 3.2.4 Update `useGameApi.ts`

Add auth headers to all API calls:

```typescript
const { authHeaders } = useAuth()

const createGame = async (...) => {
  return await $fetch(`${baseUrl}/games`, {
    method: 'POST',
    headers: authHeaders.value,  // <-- add this
    body: { ... }
  })
}
```

---

## 4. Phase 2 — Server-Side Game Logic

### Goal
Move ALL game rules from `Game.vue` to the backend `GameLogicService`. The frontend sends **intents** (move here, attack that, end turn, buy unit); the server validates and returns the new state.

### 4.1 What Moves to the Backend

Every function in `Game.vue` between lines ~256–932 needs a server-side equivalent:

| Frontend Function | Backend Service Method | Validation |
|---|---|---|
| Captain placement (`onCellClick` placement branch) | `PlaceUnit(gameId, userId, unitType, row, col)` | Correct phase, correct player, valid zone, terrain check |
| `moveUnit()` | `MoveUnit(gameId, userId, unitId, toRow, toCol)` | Correct turn, unit ownership, actions remaining, valid path, terrain walkable, no unit collision |
| `attackUnit()` | `AttackUnit(gameId, userId, attackerUnitId, targetUnitId)` | Correct turn, unit ownership, actions remaining, target in range, target is enemy |
| `handlePurchase()` | `PurchaseUnit(gameId, userId, unitType, row, col)` | Correct turn, sufficient gold, valid spawn point, spawn point belongs to player |
| `endTurn()` | `EndTurn(gameId, userId)` | Correct turn, correct player. Server applies: terrain damage, flag capture/contest, doomsday check, income, action reset, player switch |
| `checkWinCondition()` | Called internally after attacks | Captain elimination → victory |
| `checkDoomsdayCondition()` | Called internally during `EndTurn` | All flags held for N turns → victory |
| Gold/income tracking | Server state | Income from flag captures, deductions from purchases |

### 4.2 Backend Models

#### `Game` Entity

```csharp
namespace MapAPI.Models;

public class Game
{
    public int Id { get; set; }
    public int MapId { get; set; }
    public string Player1Id { get; set; } = string.Empty;  // AppUser.Id
    public string? Player2Id { get; set; }                   // null = waiting for opponent
    public string CurrentPlayerId { get; set; } = string.Empty;
    public int Turn { get; set; } = 1;
    public GamePhase Phase { get; set; } = GamePhase.WaitingForOpponent;
    public string? WinnerId { get; set; }
    public VictoryCondition? VictoryCondition { get; set; }

    // Economy
    public int Player1Gold { get; set; } = 100;
    public int Player2Gold { get; set; } = 100;
    public int Player1Income { get; set; } = 10;
    public int Player2Income { get; set; } = 10;

    // Doomsday
    public string? DoomsdayControllingPlayerId { get; set; }
    public int DoomsdayTurnsHeld { get; set; }
    public int DoomsdayThreshold { get; set; } = 4;

    // Timestamps
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? LastActionAt { get; set; }
    public DateTime? TurnStartedAt { get; set; }   // Reset on every turn switch; drives the 48-hour timeout check

    // Navigation
    public Map Map { get; set; } = null!;
    public AppUser Player1 { get; set; } = null!;
    public AppUser? Player2 { get; set; }
    public AppUser? Winner { get; set; }
    public ICollection<GameUnit> Units { get; set; } = new List<GameUnit>();
    public ICollection<GameFlag> Flags { get; set; } = new List<GameFlag>();
    public ICollection<GameAction> Actions { get; set; } = new List<GameAction>();
}

public enum GamePhase
{
    WaitingForOpponent,
    Placement,
    Playing,
    Victory,
    Abandoned
}

public enum VictoryCondition
{
    CaptainEliminated,
    Doomsday,
    Forfeit,
    Timeout
}
```

#### `GameUnit` Entity

```csharp
public class GameUnit
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public string UnitId { get; set; } = string.Empty;       // e.g., "player1-captain"
    public string OwnerId { get; set; } = string.Empty;      // AppUser.Id
    public string UnitType { get; set; } = string.Empty;     // "captain", "marine", etc.
    public int Row { get; set; }
    public int Col { get; set; }
    public int Health { get; set; }
    public int MaxHealth { get; set; }
    public int AttackPower { get; set; }
    public int MoveRange { get; set; }
    public int AttackRange { get; set; }
    public int ActionsRemaining { get; set; }
    public int MaxActions { get; set; }
    public bool IsAlive { get; set; } = true;

    // Navigation
    public Game Game { get; set; } = null!;
}
```

#### `GameFlag` Entity

```csharp
public class GameFlag
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public string? OwnerId { get; set; }        // AppUser.Id or null
    public string? ContestedById { get; set; }   // AppUser.Id or null

    public Game Game { get; set; } = null!;
}
```

#### `GameAction` Entity (Audit Log)

```csharp
public class GameAction
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public int Turn { get; set; }
    public string ActionType { get; set; } = string.Empty; // "move", "attack", "purchase", "end-turn", "place"
    public string? Details { get; set; }                    // JSON or descriptive text
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    public Game Game { get; set; } = null!;
}
```

### 4.3 `IGameLogicService` Expanded Interface

```csharp
public interface IGameLogicService
{
    // Map operations (existing)
    Task<Map?> GetMapAsync(int mapId);
    Task<IEnumerable<Map>> GetAllMapsAsync();
    Task<Map> CreateMapAsync(Map map);
    Task<Map?> UpdateMapAsync(int mapId, Map map);
    Task<bool> DeleteMapAsync(int mapId);

    // Game lifecycle
    Task<Game> CreateGameAsync(string player1Id, int mapId);
    Task<Game?> JoinGameAsync(int gameId, string player2Id);
    Task<Game?> GetGameAsync(int gameId);
    Task<IEnumerable<Game>> GetGamesForPlayerAsync(string playerId);
    Task<IEnumerable<Game>> GetOpenGamesAsync(); // Games waiting for opponent

    // Game actions (each validates turn/phase/ownership)
    Task<GameActionResult> PlaceUnitAsync(int gameId, string playerId, string unitType, int row, int col);
    Task<GameActionResult> MoveUnitAsync(int gameId, string playerId, string unitId, int toRow, int toCol);
    Task<GameActionResult> AttackUnitAsync(int gameId, string playerId, string attackerUnitId, string targetUnitId);
    Task<GameActionResult> PurchaseUnitAsync(int gameId, string playerId, string unitType, int row, int col);
    Task<GameActionResult> EndTurnAsync(int gameId, string playerId);
    Task<GameActionResult> ForfeitAsync(int gameId, string playerId, VictoryCondition reason = VictoryCondition.Forfeit);

    // Query helpers
    Task<IEnumerable<CellPosition>> GetValidMovesAsync(int gameId, string unitId);
    Task<IEnumerable<CellPosition>> GetValidAttacksAsync(int gameId, string unitId);
}

public class GameActionResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public Game? Game { get; set; }  // Updated game state after the action
}
```

### 4.4 Server-Side Unit Definitions

Port `data/unitDefinitions.ts` to C# so the server has the canonical balance data:

```
Starfall-Dominion.Api/Data/UnitDefinitions.cs
```

```csharp
public static class UnitDefinitions
{
    public static readonly Dictionary<string, UnitStats> All = new()
    {
        ["captain"] = new UnitStats("Captain", 0, 150, 30, 0, 1, 1),
        ["berserker"] = new UnitStats("Berserker", 50, 100, 25, 2, 1, 2),
        ["marine"] = new UnitStats("Marine", 40, 75, 20, 2, 2, 2),
        ["daft"] = new UnitStats("Daft", 60, 80, 30, 2, 1, 2),
        ["punk"] = new UnitStats("Punk", 60, 80, 30, 2, 1, 2),
        ["tank"] = new UnitStats("Tank", 100, 150, 40, 1, 2, 2),
        ["kobold"] = new UnitStats("Kobold", 25, 50, 15, 3, 1, 2),
        ["roman"] = new UnitStats("Roman Legionnaire", 100, 100, 40, 2, 1, 2),
        ["alienshieldbearer"] = new UnitStats("Alien Shield Bearer", 50, 100, 20, 2, 1, 2),
    };
}

public record UnitStats(
    string DisplayName,
    int Cost,
    int MaxHealth,
    int AttackPower,
    int MoveRange,
    int AttackRange,
    int MaxActions
);
```

### 4.5 Server-Side Terrain Config

Port `utils/Terrainconfig.ts` to C#:

```
Starfall-Dominion.Api/Data/TerrainConfig.cs
```

```csharp
public static class TerrainConfig
{
    public static readonly Dictionary<string, TerrainProperties> All = new()
    {
        ["water"]    = new("Water",    Walkable: false),
        ["land"]     = new("Land",     Walkable: true),
        ["lava"]     = new("Lava",     Walkable: true,  DamagePerTurn: 15, DamageTarget: "enemy"),
        ["void"]     = new("Void",     Walkable: false),
        ["mountain"] = new("Mountain", Walkable: false),
        ["spawn"]    = new("Spawn",    Walkable: true,  CanSpawn: true),
        ["flag"]     = new("Flag",     Walkable: true),
    };

    public static bool IsWalkable(string terrain) => All.GetValueOrDefault(terrain)?.Walkable ?? false;
    public static bool CanSpawn(string terrain)    => All.GetValueOrDefault(terrain)?.CanSpawn ?? false;
    public static int  GetDamage(string terrain)   => All.GetValueOrDefault(terrain)?.DamagePerTurn ?? 0;
    public static string GetDamageTarget(string t) => All.GetValueOrDefault(t)?.DamageTarget ?? "none";
}

public record TerrainProperties(
    string Name,
    bool Walkable,
    int DamagePerTurn = 0,
    string DamageTarget = "none",
    bool CanSpawn = false
);
```

### 4.6 Server-Side Hex Math

Port `getHexDistance`, `getNeighbors`, `getCellsInRange` from `types/gameTypes.ts` to a C# utility:

```
Starfall-Dominion.Api/Utilities/HexMath.cs
```

This is critical for validating movement range and attack range on the server.

### 4.7 `GamesController`

```
Starfall-Dominion.Api/Controllers/GamesController.cs
```

| Endpoint | Method | Auth | Description |
|---|---|---|---|
| `POST /api/games` | POST | ✅ | Create a new game (select map) |
| `GET /api/games` | GET | ✅ | List player's games (active + completed) |
| `GET /api/games/open` | GET | ✅ | List games waiting for an opponent |
| `GET /api/games/{id}` | GET | ✅ | Get full game state (only if participant) |
| `POST /api/games/{id}/join` | POST | ✅ | Join an open game as player 2 |
| `POST /api/games/{id}/place` | POST | ✅ | Place captain during placement phase |
| `POST /api/games/{id}/move` | POST | ✅ | Move a unit |
| `POST /api/games/{id}/attack` | POST | ✅ | Attack a unit |
| `POST /api/games/{id}/purchase` | POST | ✅ | Buy a unit at a spawn point |
| `POST /api/games/{id}/end-turn` | POST | ✅ | End the current player's turn |
| `POST /api/games/{id}/forfeit` | POST | ✅ | Forfeit the game |
| `GET /api/games/{id}/valid-moves/{unitId}` | GET | ✅ | Get valid move targets |
| `GET /api/games/{id}/valid-attacks/{unitId}` | GET | ✅ | Get valid attack targets |
| `DELETE /api/games/{id}` | DELETE | ✅ | Delete a completed game |

Every action endpoint must:
1. Verify the JWT and extract the user ID
2. Load the game and verify the user is a participant
3. Verify it's the user's turn
4. Delegate to `IGameLogicService`
5. Return the updated `GameDetailDto` or an error

---

## 5. Phase 3 — Persistent Game State & Async Play

### Goal
Games are fully stored in the database. Either player can close their browser and come back later. The game resumes exactly where it was left off.

### 5.1 How Async Play Works

```
┌──────────┐                    ┌──────────┐                    ┌──────────┐
│ Player 1 │                    │  Server  │                    │ Player 2 │
│ (online) │                    │ (always) │                    │(offline) │
└────┬─────┘                    └────┬─────┘                    └────┬─────┘
     │  POST /games                  │                               │
     │──────────────────────────────>│  Create game                  │
     │  { mapId: 3 }                 │  Phase: WaitingForOpponent    │
     │<──────────────────────────────│                               │
     │  GameDto { id: 42 }           │                               │
     │                               │                               │
     │         (Player 2 logs in hours later)                        │
     │                               │                               │
     │                               │  GET /games/open              │
     │                               │<──────────────────────────────│
     │                               │──────────────────────────────>│
     │                               │  POST /games/42/join          │
     │                               │<──────────────────────────────│
     │                               │  Phase → Placement            │
     │                               │──────────────────────────────>│
     │                               │                               │
     │  (Player 1 is notified)       │                               │
     │  POST /games/42/place         │                               │
     │──────────────────────────────>│                               │
     │  { unitType: "captain", ... } │                               │
     │<──────────────────────────────│                               │
     │                               │                               │
     │         (Player 2 places captain next time they log in)       │
     │                               │  POST /games/42/place         │
     │                               │<──────────────────────────────│
     │                               │  Phase → Playing              │
     │                               │──────────────────────────────>│
     │                               │                               │
     │    ... game proceeds turn by turn, each player at their own pace ...
```

### 5.2 Game State Loading

When a player opens a game, the frontend:

1. Calls `GET /api/games/{id}` — returns the full `GameDetailDto`
2. Renders the board from `terrainData`, places `units`, shows `flags`, gold, turn info
3. If `currentPlayerId === myId`, enables controls; otherwise shows "Waiting for opponent's turn"
4. Optionally starts polling or listens via SignalR for state changes

### 5.3 Database Persistence Strategy

**Every action** writes to the database immediately via `SaveChangesAsync()`. There is no in-memory game cache for the MVP. This ensures:
- Crash safety (server restart loses nothing)
- Multiple server instances work correctly
- Game state is always consistent

**Performance note:** For the scale of a turn-based game (a few writes per turn), direct DB writes are perfectly fine. If needed later, add Redis caching.

### 5.4 Game Listing & Dashboard

The player's dashboard (`/online` page) should show:

| Section | Query |
|---|---|
| **Your Turn** | Games where `CurrentPlayerId == myId` and `Phase == Playing` |
| **Waiting for Opponent** | Games where `Phase == WaitingForOpponent` and `Player1Id == myId` |
| **Opponent's Turn** | Games where `CurrentPlayerId != myId` and `Phase == Playing` |
| **Completed** | Games where `Phase == Victory` and player participated |

```
GET /api/games?filter=my-turn
GET /api/games?filter=waiting
GET /api/games?filter=opponent-turn
GET /api/games?filter=completed
```

### 5.5 Turn Timer (48-Hour Hard Limit)

Every game enforces a **48-hour turn clock**. If the active player does not take any action within 48 hours of their turn starting, they **automatically forfeit** the game. This applies equally to the placement phase and the playing phase.

`Game.TurnStartedAt` (already in the entity above) is reset every time `CurrentPlayerId` changes. The timeout is driven by a background service.

**Configuration** — stored in `appsettings.json` so the value can be changed without a code change:

```json
{
  "GameRules": {
    "TurnTimeoutHours": 48,
    "MaxActiveGamesPerPlayer": 30
  }
}
```

**Background service** — polls every 5 minutes, finds games where the active player has exceeded the timeout, and applies an automatic forfeit with `VictoryCondition.Timeout`:

```csharp
public class TurnTimeoutService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;

    public TurnTimeoutService(IServiceScopeFactory scopeFactory, IConfiguration config)
    {
        _scopeFactory = scopeFactory;
        _config = config;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await CheckExpiredTurns();
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }

    private async Task CheckExpiredTurns()
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logic = scope.ServiceProvider.GetRequiredService<IGameLogicService>();
        var timeoutHours = _config.GetValue<int>("GameRules:TurnTimeoutHours", 48);

        var cutoff = DateTime.UtcNow.AddHours(-timeoutHours);
        var timedOut = await db.Games
            .Where(g => g.Phase == GamePhase.Playing || g.Phase == GamePhase.Placement)
            .Where(g => g.TurnStartedAt != null && g.TurnStartedAt < cutoff)
            .ToListAsync();

        foreach (var game in timedOut)
        {
            // Current player forfeits; opponent wins
            await logic.ForfeitAsync(game.Id, game.CurrentPlayerId, VictoryCondition.Timeout);
        }
    }
}
```

Register in `Program.cs`:
```csharp
builder.Services.AddHostedService<TurnTimeoutService>();
```

---

## 6. Phase 4 — Matchmaking & Game Lobby

### Goal
Players can create games, browse open games, and join them.

### 6.1 Game Creation Flow

1. Player navigates to `/online`
2. Clicks "Create Game"
3. Selects a map from the available maps list
4. `POST /api/games` → creates game with `Phase: WaitingForOpponent` and the 48-hour turn clock starts when an opponent joins
5. Player sees "Waiting for opponent..." screen with the game's share link
6. Game appears in the "Open Games" list for other players

> **Active game cap:** The server rejects game creation if the player already has **30 or more** non-completed games. This limit is read from `GameRules:MaxActiveGamesPerPlayer` in `appsettings.json` — change it in one place to adjust for all environments.

### 6.2 Joining a Game

1. Player navigates to `/online`
2. Sees list of open games (map name, creator's display name, created time)
3. Clicks "Join" on a game
4. `POST /api/games/{id}/join` → `Phase` changes to `Placement`
5. Both players are now in the game

### 6.3 Quick Match (Optional)

For players who don't want to browse:
1. `POST /api/games/quick-match`
2. Server checks for any open game → joins it. If none exist → creates one.
3. Returns the game (either joined or newly created)

### 6.4 Private Games (Optional)

- Game creator gets an invite code: `POST /api/games` with `isPrivate: true`
- Returns a 6-character join code
- Friend enters code at `/online/join?code=ABC123`
- Private games don't appear in the open games list

---

## 7. Phase 5 — Real-Time Notifications

### Goal
When your opponent makes a move, you see it immediately (if you're online). If you're offline, you get notified when you return.

### 7.1 Approach: Polling First, SignalR Second

**Start with polling** (simpler, works everywhere):

```typescript
// In the game view, poll every 5 seconds when it's not your turn
const pollInterval = setInterval(async () => {
  if (currentPlayerId !== myId) {
    const updated = await gameApi.getGame(gameId)
    if (updated.updatedAt !== lastKnownUpdate) {
      applyGameState(updated)
    }
  }
}, 5000)
```

**Upgrade to SignalR** when ready:

#### 7.1.1 Backend SignalR Hub

```csharp
// Starfall-Dominion.Api/Hubs/GameHub.cs
public class GameHub : Hub
{
    public async Task JoinGame(int gameId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"game-{gameId}");
    }

    public async Task LeaveGame(int gameId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"game-{gameId}");
    }
}
```

After each game action in `GameLogicService`, broadcast:

```csharp
await _hubContext.Clients.Group($"game-{gameId}")
    .SendAsync("GameUpdated", gameDetailDto);
```

#### 7.1.2 NuGet Package

```xml
<!-- Already included in ASP.NET Core, just add client-side -->
```

#### 7.1.3 Frontend SignalR Client

```bash
npm install @microsoft/signalr
```

```typescript
// composables/useGameHub.ts
import { HubConnectionBuilder } from '@microsoft/signalr'

export const useGameHub = () => {
  const connection = new HubConnectionBuilder()
    .withUrl('/hubs/game', { accessTokenFactory: () => token.value })
    .withAutomaticReconnect()
    .build()

  const onGameUpdated = (callback: (game: GameDetailDto) => void) => {
    connection.on('GameUpdated', callback)
  }

  const joinGame = (gameId: number) => connection.invoke('JoinGame', gameId)
  const leaveGame = (gameId: number) => connection.invoke('LeaveGame', gameId)

  return { connection, onGameUpdated, joinGame, leaveGame }
}
```

### 7.2 Notifications When Not in Game

For the dashboard/lobby:
- SignalR group `user-{userId}` — broadcast "YourTurn" events
- Or poll `GET /api/games?filter=my-turn` every 30 seconds on the dashboard

### 7.3 Email Notifications (Optional, Later)

- When it becomes your turn and you haven't been online for >1 hour, send an email
- Use Azure Communication Services or SendGrid
- Respect user notification preferences

---

## 8. Phase 6 — Frontend Integration

### Goal
Update the frontend to work in two modes: **Local Play** (existing, unchanged) and **Online Play** (new, API-driven).

### 8.1 Architecture: Dual Mode

Keep the existing local play working. Create a **new** online game component that uses the API:

```
components/
  Game/
    Game.vue              ← Existing local play (UNCHANGED)
    OnlineGame.vue        ← New: API-driven online play
```

### 8.2 `OnlineGame.vue` — Key Differences from `Game.vue`

| Concern | Local `Game.vue` | Online `OnlineGame.vue` |
|---|---|---|
| Game state source | Local reactive `gameState` | Fetched from `GET /api/games/{id}` |
| Move unit | Mutate local object | `POST /api/games/{id}/move` → re-render from response |
| Attack | Mutate local object | `POST /api/games/{id}/attack` → re-render from response |
| End turn | Mutate local object | `POST /api/games/{id}/end-turn` → re-render from response |
| Purchase unit | Mutate local object | `POST /api/games/{id}/purchase` → re-render from response |
| Valid moves | Computed locally (hex math) | `GET /api/games/{id}/valid-moves/{unitId}` |
| Opponent's turn | Immediate (same screen) | Show "Waiting..." + poll/SignalR |
| Win condition | Checked locally | Server returns `phase: "victory"` in response |

### 8.3 Shared UI Components

The board rendering, unit sprites, animations, and sounds are **identical** between modes. Extract shared components:

```
components/
  Board/
    GameBoard.vue         ← Already exists, reuse for both modes
    Cell.vue              ← Already exists
  UI/
    GameHeader.vue        ← Already exists
    UnitInfo.vue          ← Already exists
    LeftSidebar.vue       ← Already exists
    RightSidebar.vue      ← Show "ONLINE" instead of "LOCAL 1v1"
  Modals/
    UnitShop.vue          ← Already exists
    VictoryScreen.vue     ← Already exists
```

### 8.4 `OnlineGame.vue` Pseudocode

```vue
<script setup lang="ts">
const props = defineProps<{ gameId: number }>()
const { user } = useAuth()
const gameApi = useGameApi()

// Game state from server
const gameState = ref<GameDetailDto | null>(null)
const myPlayerId = computed(() => user.value?.id)
const isMyTurn = computed(() => gameState.value?.currentPlayerId === myPlayerId.value)

// Load game state
async function loadGame() {
  gameState.value = await gameApi.getGame(props.gameId)
}

// All actions go through the API
async function onCellClick(row: number, col: number) {
  if (!isMyTurn.value) return

  if (selectedUnit && isValidMove(row, col)) {
    const result = await gameApi.moveUnit(props.gameId, selectedUnit.unitId, row, col)
    gameState.value = result  // Server returns updated state
  }
  // ... similar for attack, purchase
}

async function endTurn() {
  const result = await gameApi.endTurn(props.gameId)
  gameState.value = result
}

// Poll for updates when it's opponent's turn
watchEffect(() => {
  if (!isMyTurn.value) {
    startPolling()
  } else {
    stopPolling()
  }
})

onMounted(() => loadGame())
</script>
```

### 8.5 Updated Routing

```
pages/
  index.vue          ← Main menu (unchanged)
  game.vue           ← Local play (unchanged)
  online.vue         ← Game lobby / dashboard (replace placeholder)
  online/
    [id].vue         ← Online game view (uses OnlineGame.vue)
  login.vue          ← New
  register.vue       ← New
  profile.vue        ← New
```

### 8.6 Online Dashboard Page (`pages/online.vue`)

Replace the current "Under Construction" placeholder with:

```
┌─────────────────────────────────────────────────┐
│  STARFALL: DOMINION — ONLINE                    │
├─────────────────────────────────────────────────┤
│                                                 │
│  [Create Game]  [Quick Match]  [Join by Code]   │
│                                                 │
│  ── YOUR TURN (2) ──────────────────────────    │
│  │ vs StarCommander42  │ Turn 5  │ Map: Lava  │ │
│  │ vs NoobSlayer99     │ Turn 12 │ Map: Ice   │ │
│                                                 │
│  ── OPPONENT'S TURN (1) ────────────────────    │
│  │ vs HexMaster        │ Turn 3  │ Map: Base  │ │
│                                                 │
│  ── OPEN GAMES ─────────────────────────────    │
│  │ by CoolPlayer  │ Map: Volcano │ [Join]     │ │
│  │ by NewbieX      │ Map: Base    │ [Join]     │ │
│                                                 │
│  ── COMPLETED ──────────────────────────────    │
│  │ vs OldRival  │ WIN  │ Turn 18 │ Doomsday  │ │
│  │ vs ProGamer  │ LOSS │ Turn 7  │ Captain   │ │
│                                                 │
└─────────────────────────────────────────────────┘
```

---

## 9. Phase 7 — Security & Anti-Cheat

### 9.1 Server-Side Validation Checklist

Every game action endpoint MUST verify:

| Check | Description |
|---|---|
| **Authentication** | Valid JWT, user exists |
| **Participation** | User is Player1 or Player2 in this game |
| **Turn** | `game.CurrentPlayerId == userId` |
| **Phase** | Action is valid for current phase (e.g., can't move during placement) |
| **Unit ownership** | The unit being moved/attacking belongs to the acting player |
| **Actions remaining** | Unit has `ActionsRemaining > 0` |
| **Move validity** | Target cell is within `MoveRange` (hex distance), terrain is walkable, no unit collision |
| **Attack validity** | Target is within `AttackRange`, target is enemy, target is alive |
| **Gold sufficiency** | Player has enough gold for purchases |
| **Spawn validity** | Spawn cell is a `spawn` terrain, belongs to the correct player's side |
| **Active game cap** | Player has fewer than `MaxActiveGamesPerPlayer` (default: 30) non-completed games when creating or joining a game |

### 9.2 Rate Limiting

Add rate limiting to prevent API abuse:

```csharp
// Program.cs
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("game-actions", opt =>
    {
        opt.PermitLimit = 30;     // 30 actions
        opt.Window = TimeSpan.FromMinutes(1);
    });
});
```

### 9.3 Data Isolation

- Players can only see games they participate in (or open games)
- `GET /api/games/{id}` returns 403 if you're not a participant
- Full game state is visible to both participants — there is no fog of war. Both players see all units and flags at all times.

### 9.4 Input Validation

Use FluentValidation or Data Annotations on all request DTOs:

```csharp
public class MoveUnitRequest
{
    [Required]
    public string UnitId { get; set; } = string.Empty;

    [Range(0, 7)]
    public int ToRow { get; set; }

    [Range(0, 7)]
    public int ToCol { get; set; }
}
```

---

## 10. Phase 8 — Testing Strategy

### 10.1 Backend Unit Tests

Test the `GameLogicService` in isolation:

| Test | Description |
|---|---|
| `CreateGame_SetsCorrectInitialState` | Phase=WaitingForOpponent, gold=100, income=10 |
| `JoinGame_TransitionsToPlacement` | Phase changes, Player2 set |
| `PlaceUnit_ValidPlacement_AddsCaptain` | Captain placed in correct zone |
| `PlaceUnit_WrongZone_ReturnsError` | Player 1 can't place in columns 5-7 |
| `PlaceUnit_WrongPhase_ReturnsError` | Can't place during Playing phase |
| `MoveUnit_ValidMove_UpdatesPosition` | Unit moves, actions decremented |
| `MoveUnit_OutOfRange_ReturnsError` | Beyond moveRange hex distance |
| `MoveUnit_OntoWater_ReturnsError` | Non-walkable terrain blocked |
| `MoveUnit_WrongTurn_ReturnsError` | Can't move on opponent's turn |
| `AttackUnit_ValidAttack_DealsDamage` | Health reduced by attackPower |
| `AttackUnit_KillsCaptain_TriggersVictory` | Phase→Victory, winner set |
| `EndTurn_AppliesLavaDamage` | Units on lava take 15 damage |
| `EndTurn_CapturesContestedFlag` | Flag ownership changes, income updated |
| `EndTurn_DoomsdayWin` | 4 consecutive turns all flags → victory |
| `PurchaseUnit_DeductsGold` | Gold reduced, unit spawned |
| `PurchaseUnit_InsufficientGold_ReturnsError` | Can't buy what you can't afford |

### 10.2 Integration Tests

Test the full HTTP pipeline (already have pattern from `MapsControllerIntegrationTests.cs`):

```csharp
[Fact]
public async Task FullGameFlow_CaptainElimination()
{
    // Register two players
    // Create game
    // Player 2 joins
    // Both place captains
    // Play turns until one captain dies
    // Assert winner
}
```

### 10.3 Frontend Tests

- Test `useGameApi` composable with mocked `$fetch`
- Test `useAuth` composable
- Test `OnlineGame.vue` component with mocked API responses
- E2E test with Playwright: full game flow from login to victory

---

## 11. Phase 9 — Deployment & Infrastructure

### 11.1 Azure Resources (Existing + New)

| Resource | Status | Purpose |
|---|---|---|
| Azure SQL Database | ✅ Exists | Add new tables via migration |
| Azure App Service (API) | ✅ Exists | Deploy updated API |
| Azure Static Web Apps (Frontend) | ✅ Exists | Deploy updated frontend |
| Azure SignalR Service | 🆕 New | Managed SignalR for real-time (when ready) |
| Azure Key Vault | 🆕 Recommended | Store JWT secret, connection strings |

### 11.2 Migration Steps

1. **Run EF migration** to create new tables:
   ```bash
   cd Starfall-Dominion.Api
   dotnet ef migrations add AddAuthAndGameTables
   dotnet ef database update
   ```

2. **Update App Service settings** with JWT configuration

3. **Deploy API** — existing pipeline works, just new code

4. **Deploy Frontend** — update `NUXT_PUBLIC_API_BASE` to production URL

### 11.3 Environment Configuration

```json
// appsettings.Production.json
{
  "Jwt": {
    "Key": "FROM_KEY_VAULT",
    "Issuer": "StarfallDominion",
    "Audience": "StarfallDominion"
  },
  "GameRules": {
    "TurnTimeoutHours": 48,
    "MaxActiveGamesPerPlayer": 30
  },
  "AllowedOrigins": [
    "https://your-frontend-domain.com"
  ]
}
```

### 11.4 Local Development with SQLite

To avoid requiring an Azure SQL connection for local development, configure the API to use **SQLite in development** and **Azure SQL in production**. This means new contributors can run the backend with zero database setup.

#### Add NuGet Package

```xml
<!-- MapAPI.csproj -->
<PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="8.0.0" />
```

#### `Program.cs` — Provider Switch

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (builder.Environment.IsDevelopment())
    {
        // SQLite — zero config, file is auto-created on first run
        options.UseSqlite("Data Source=starfall-dev.db");
    }
    else
    {
        // Azure SQL — used in staging and production
        options.UseSqlServer(
            builder.Configuration.GetConnectionString("DefaultConnection"),
            sqlOptions => sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null));
    }
});
```

#### `appsettings.Development.json`

No connection string needed for SQLite. The file is created automatically:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "GameRules": {
    "TurnTimeoutHours": 48,
    "MaxActiveGamesPerPlayer": 30
  }
}
```

#### First-Time Local Setup

```bash
cd Starfall-Dominion.Api
dotnet ef database update   # Creates starfall-dev.db with all migrations applied
dotnet run --launch-profile http
```

> **Note:** Add `starfall-dev.db` and `starfall-dev.db-shm` and `starfall-dev.db-wal` to `.gitignore`.

---

## 12. Database Schema Reference

### Entity Relationship Diagram

```
┌───────────┐       ┌───────────────┐       ┌───────────┐
│  AppUser  │──1:N──│     Game      │──N:1──│    Map    │
│           │       │               │       │           │
│ Id (PK)   │       │ Id (PK)       │       │ Id (PK)   │
│ UserName  │       │ MapId (FK)    │       │ Name      │
│ Email     │       │ Player1Id(FK) │       │ Desc      │
│ Display   │       │ Player2Id(FK) │       └─────┬─────┘
│ Elo       │       │ CurrentPlayer │             │
│ GamesWon  │       │ Turn          │             1:N
│ GamesLost │       │ Phase         │             │
└─────┬─────┘       │ WinnerId(FK)  │       ┌─────┴─────┐
      │             │ P1Gold/Income │       │TerrainCell│
      │             │ P2Gold/Income │       │           │
      │             │ Doomsday...   │       │ MapId(FK) │
      │             │ CreatedAt     │       │ Row, Col  │
      │             │ UpdatedAt     │       │ Type      │
      │             └───┬───┬───┬───┘       └───────────┘
      │                 │   │   │
      │                 │   │   │
      │            1:N  │   │   │ 1:N
      │                 │   │   │
      │          ┌──────┘   │   └──────┐
      │          │          │          │
      │    ┌─────┴─────┐   │    ┌─────┴─────┐
      │    │ GameUnit   │   │    │ GameAction │
      │    │            │   │    │            │
      │    │ GameId(FK) │   │    │ GameId(FK) │
      │    │ UnitId     │   │    │ PlayerId   │
      │    │ OwnerId    │   │    │ Turn       │
      │    │ UnitType   │   │    │ ActionType │
      │    │ Row, Col   │   │    │ Details    │
      │    │ Health     │   │    │ Timestamp  │
      │    │ IsAlive    │   │    └────────────┘
      │    └────────────┘   │
      │                     │
      │               ┌────┴────┐
      │               │GameFlag │
      │               │         │
      │               │GameId   │
      │               │Row, Col │
      │               │OwnerId  │
      │               │Contest  │
      │               └─────────┘
      │
      │        ┌──────────────┐
      └──1:N───│ RefreshToken │
               │              │
               │ UserId(FK)   │
               │ Token        │
               │ ExpiresAt    │
               │ IsRevoked    │
               └──────────────┘
```

### Migration Checklist

New tables to create:
- [x] `Maps` (exists)
- [x] `TerrainCells` (exists)
- [ ] `AspNetUsers` (via Identity — extends to `AppUser`)
- [ ] `AspNetRoles`, `AspNetUserRoles`, etc. (auto-created by Identity)
- [ ] `RefreshTokens`
- [ ] `Games`
- [ ] `GameUnits`
- [ ] `GameFlags`
- [ ] `GameActions`

---

## 13. API Endpoint Reference

### Auth Endpoints

| Method | Path | Auth | Body | Response |
|---|---|---|---|---|
| POST | `/api/auth/register` | ❌ | `{ email, password, displayName }` | `{ user, accessToken, refreshToken }` |
| POST | `/api/auth/login` | ❌ | `{ email, password }` | `{ user, accessToken, refreshToken }` |
| POST | `/api/auth/refresh` | ❌ | `{ refreshToken }` | `{ accessToken, refreshToken }` |
| GET | `/api/auth/me` | ✅ | — | `UserDto` |
| PUT | `/api/auth/me` | ✅ | `{ displayName }` | `UserDto` |
| POST | `/api/auth/logout` | ✅ | `{ refreshToken }` | 204 |

### Game Endpoints

| Method | Path | Auth | Body | Response |
|---|---|---|---|---|
| POST | `/api/games` | ✅ | `{ mapId }` | `GameDto` |
| GET | `/api/games` | ✅ | Query: `?filter=my-turn\|waiting\|opponent-turn\|completed` | `GameDto[]` |
| GET | `/api/games/open` | ✅ | — | `GameDto[]` |
| GET | `/api/games/{id}` | ✅ | — | `GameDetailDto` |
| POST | `/api/games/{id}/join` | ✅ | — | `GameDetailDto` |
| POST | `/api/games/{id}/place` | ✅ | `{ unitType, row, col }` | `GameDetailDto` |
| POST | `/api/games/{id}/move` | ✅ | `{ unitId, toRow, toCol }` | `GameDetailDto` |
| POST | `/api/games/{id}/attack` | ✅ | `{ attackerUnitId, targetUnitId }` | `GameDetailDto` |
| POST | `/api/games/{id}/purchase` | ✅ | `{ unitType, row, col }` | `GameDetailDto` |
| POST | `/api/games/{id}/end-turn` | ✅ | — | `GameDetailDto` |
| POST | `/api/games/{id}/forfeit` | ✅ | — | `GameDetailDto` |
| GET | `/api/games/{id}/valid-moves/{unitId}` | ✅ | — | `CellPosition[]` |
| GET | `/api/games/{id}/valid-attacks/{unitId}` | ✅ | — | `CellPosition[]` |
| DELETE | `/api/games/{id}` | ✅ | — | 204 |

### Map Endpoints (Existing — No Changes)

| Method | Path | Auth | Body | Response |
|---|---|---|---|---|
| GET | `/api/maps` | ❌ | — | `MapDto[]` |
| GET | `/api/maps/{id}` | ❌ | — | `MapDto` |
| POST | `/api/maps` | ❌→✅ | `CreateMapDto` | `MapDto` |
| PUT | `/api/maps/{id}` | ❌→✅ | `UpdateMapDto` | 204 |
| DELETE | `/api/maps/{id}` | ❌→✅ | — | 204 |

> **Note:** Map write endpoints (POST/PUT/DELETE) should be protected with auth once accounts exist. GET can remain public.

---

## 14. Resolved Design Decisions

All major design questions are answered. These decisions are final for the MVP and are reflected throughout this document.

| # | Decision | Choice | Implementation Detail |
|---|---|---|---|
| 1 | **Turn time limit** | **48 hours — auto-forfeit** | The active player forfeits if they don't act within 48h of their turn starting. Applies to placement and playing phases. Value is in `appsettings.json` → `GameRules:TurnTimeoutHours`. See §5.5. |
| 2 | **Simultaneous active games** | **Cap at 30** | Server rejects create/join if the player already has ≥30 non-completed games. Configured via `GameRules:MaxActiveGamesPerPlayer`. See §6.1 and §9.1. |
| 3 | **Captain placement** | **Sequential** | Player 1 places first, then Player 2. Matches existing local play behavior and is straightforward for async — each placement is just one API call. |
| 4 | **Fog of War** | **No** | All units and flags are fully visible to both players at all times. No per-player state filtering is needed. |
| 5 | **Email verification** | **Email required, not verified** | An email address must be provided at registration. Accounts are immediately active — no verification email is sent. `EmailConfirmed` remains `false` in the Identity schema; verification can be added later without a migration. |
| 6 | **Local dev database** | **SQLite for dev, Azure SQL for prod** | `builder.Environment.IsDevelopment()` switches the EF Core provider. No connection string setup required locally. See §11.4. |
| 7 | **OAuth / Social login** | **Post-MVP** | JWT infrastructure is compatible with OAuth providers. No changes needed now — add Google/Discord login after the core online system ships. |
| 8 | **Elo / Leaderboards** | **Post-MVP** | `AppUser.Elo` field is initialized to 1000 as a placeholder. No Elo calculation is implemented in this plan. Rankings will be designed after online play is stable. |
| 9 | **Spectator mode** | **Post-MVP** | Not in scope for the initial release. |
| 10 | **Game replay** | **Data now, viewer later** | Every action is recorded in `GameActions` (already in this plan). The replay viewer UI is a post-MVP feature. |

---

## Implementation Order (Recommended)

```
Week 1-2:  Phase 1 — Auth (accounts, JWT, login/register pages)
Week 3-4:  Phase 2 — Server game logic (port Game.vue rules to GameLogicService)
Week 5:    Phase 3 — Persistence (database models, migrations, async game flow)
Week 6:    Phase 4 — Matchmaking (lobby, create/join, dashboard)
Week 7:    Phase 6 — Frontend (OnlineGame.vue, routing, dual-mode)
Week 8:    Phase 7 — Security hardening + Phase 8 — Testing
Week 9:    Phase 5 — Real-time (SignalR polish, notifications)
Week 10:   Phase 9 — Deployment + QA

Total: ~10 weeks for a solo developer, less with a team.
```

> **Critical path:** Phase 2 (server logic) is the hardest and most important. Get this right and everything else layers on cleanly. Start by writing tests for every game rule, then implement the service to pass them.
