using Microsoft.EntityFrameworkCore;
using MapAPI.Data;
using MapAPI.Models;
using MapAPI.Utilities;

namespace MapAPI.Services;

public class GameLogicService : IGameLogicService
{
    private readonly MapDbContext _context;
    private const int BoardSize = 8;
    private const int ColsPerRow = 8;

    public GameLogicService(MapDbContext context)
    {
        _context = context;
    }

    #region Map Operations (existing)

    public async Task<Map?> GetMapAsync(int mapId)
    {
        return await _context.Maps
            .Include(m => m.TerrainCells)
            .FirstOrDefaultAsync(m => m.Id == mapId);
    }

    public async Task<IEnumerable<Map>> GetAllMapsAsync()
    {
        return await _context.Maps
            .Include(m => m.TerrainCells)
            .ToListAsync();
    }

    public async Task<Map> CreateMapAsync(Map map)
    {
        map.CreatedAt = DateTime.UtcNow;
        _context.Maps.Add(map);
        await _context.SaveChangesAsync();
        return map;
    }

    public async Task<Map?> UpdateMapAsync(int mapId, Map updatedMap)
    {
        var map = await _context.Maps
            .Include(m => m.TerrainCells)
            .FirstOrDefaultAsync(m => m.Id == mapId);

        if (map == null)
            return null;

        map.Name = updatedMap.Name;
        map.Description = updatedMap.Description;
        map.UpdatedAt = DateTime.UtcNow;

        _context.TerrainCells.RemoveRange(map.TerrainCells);
        map.TerrainCells = updatedMap.TerrainCells.Select(tc => new TerrainCell
        {
            MapId = mapId,
            Row = tc.Row,
            Col = tc.Col,
            TerrainType = tc.TerrainType
        }).ToList();

        await _context.SaveChangesAsync();
        return map;
    }

    public async Task<bool> DeleteMapAsync(int mapId)
    {
        var map = await _context.Maps.FindAsync(mapId);
        if (map == null)
            return false;

        _context.Maps.Remove(map);
        await _context.SaveChangesAsync();
        return true;
    }

    #endregion

    #region Game Lifecycle

    public async Task<Game> CreateGameAsync(string player1Id, int mapId)
    {
        var game = new Game
        {
            MapId = mapId,
            Player1Id = player1Id,
            CurrentPlayerId = player1Id,
            Phase = GamePhase.WaitingForOpponent,
            CreatedAt = DateTime.UtcNow,
        };

        _context.Games.Add(game);
        await _context.SaveChangesAsync();
        return game;
    }

    public async Task<Game?> JoinGameAsync(int gameId, string player2Id)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return null;
        if (game.Phase != GamePhase.WaitingForOpponent) return null;
        if (game.Player1Id == player2Id) return null;

        game.Player2Id = player2Id;
        game.Phase = GamePhase.Placement;
        game.CurrentPlayerId = game.Player1Id;
        game.TurnStartedAt = DateTime.UtcNow;
        game.UpdatedAt = DateTime.UtcNow;

        // Initialize flags from the map terrain
        var terrainCells = await _context.TerrainCells
            .Where(tc => tc.MapId == game.MapId)
            .ToListAsync();

        foreach (var cell in terrainCells.Where(c => c.TerrainType == "flag"))
        {
            game.Flags.Add(new GameFlag
            {
                GameId = gameId,
                Row = cell.Row,
                Col = cell.Col,
            });
        }

        await _context.SaveChangesAsync();
        return game;
    }

    public async Task<Game?> GetGameAsync(int gameId)
    {
        return await LoadFullGame(gameId);
    }

    public async Task<IEnumerable<Game>> GetGamesForPlayerAsync(string playerId, string? filter = null)
    {
        var query = _context.Games
            .Include(g => g.Map)
            .Include(g => g.Player1)
            .Include(g => g.Player2)
            .Where(g => g.Player1Id == playerId || g.Player2Id == playerId);

        query = filter switch
        {
            "my-turn" => query.Where(g => g.CurrentPlayerId == playerId &&
                (g.Phase == GamePhase.Playing || g.Phase == GamePhase.Placement)),
            "waiting" => query.Where(g => g.Phase == GamePhase.WaitingForOpponent && g.Player1Id == playerId),
            "opponent-turn" => query.Where(g => g.CurrentPlayerId != playerId &&
                (g.Phase == GamePhase.Playing || g.Phase == GamePhase.Placement)),
            "completed" => query.Where(g => g.Phase == GamePhase.Victory || g.Phase == GamePhase.Abandoned),
            _ => query
        };

        return await query.OrderByDescending(g => g.UpdatedAt ?? g.CreatedAt).ToListAsync();
    }

    public async Task<IEnumerable<Game>> GetOpenGamesAsync()
    {
        return await _context.Games
            .Include(g => g.Map)
            .Include(g => g.Player1)
            .Where(g => g.Phase == GamePhase.WaitingForOpponent)
            .OrderByDescending(g => g.CreatedAt)
            .ToListAsync();
    }

    public async Task<int> GetActiveGameCountAsync(string playerId)
    {
        return await _context.Games
            .Where(g => (g.Player1Id == playerId || g.Player2Id == playerId) &&
                        g.Phase != GamePhase.Victory && g.Phase != GamePhase.Abandoned)
            .CountAsync();
    }

    #endregion

    #region Game Actions

    public async Task<GameActionResult> PlaceUnitAsync(int gameId, string playerId, string unitType, int row, int col)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return GameActionResult.Fail("Game not found");
        if (game.Phase != GamePhase.Placement) return GameActionResult.Fail("Game is not in placement phase");
        if (game.CurrentPlayerId != playerId) return GameActionResult.Fail("Not your turn");
        if (unitType != "captain") return GameActionResult.Fail("Only captains can be placed during placement");

        // Check if this player already has a captain
        if (game.Units.Any(u => u.OwnerId == playerId && u.UnitType == "captain" && u.IsAlive))
            return GameActionResult.Fail("Captain already placed");

        // Validate placement zone
        var terrain = GetTerrainAt(game.MapId, row, col);
        if (terrain == null) return GameActionResult.Fail("Invalid position");
        if (terrain != "land") return GameActionResult.Fail("Captains can only be placed on land");

        bool isPlayer1 = playerId == game.Player1Id;
        bool isValidZone = isPlayer1 ? col <= 2 : col >= 5;
        if (!isValidZone) return GameActionResult.Fail("Invalid placement zone");

        // Check no unit already at position
        if (game.Units.Any(u => u.Row == row && u.Col == col && u.IsAlive))
            return GameActionResult.Fail("Cell already occupied");

        var stats = UnitDefinitions.Get("captain")!;
        var unit = new GameUnit
        {
            GameId = gameId,
            UnitId = $"{(isPlayer1 ? "p1" : "p2")}-captain",
            OwnerId = playerId,
            UnitType = "captain",
            Row = row,
            Col = col,
            Health = stats.MaxHealth,
            MaxHealth = stats.MaxHealth,
            AttackPower = stats.AttackPower,
            MoveRange = stats.MoveRange,
            AttackRange = stats.AttackRange,
            ActionsRemaining = stats.MaxActions,
            MaxActions = stats.MaxActions,
            IsAlive = true,
        };

        game.Units.Add(unit);
        LogAction(game, playerId, "place", $"Placed captain at ({row},{col})");

        // Advance: if player1 placed, switch to player2; if player2 placed, start playing
        if (isPlayer1)
        {
            game.CurrentPlayerId = game.Player2Id!;
            game.TurnStartedAt = DateTime.UtcNow;
        }
        else
        {
            game.Phase = GamePhase.Playing;
            game.CurrentPlayerId = game.Player1Id;
            game.TurnStartedAt = DateTime.UtcNow;
        }

        game.UpdatedAt = DateTime.UtcNow;
        game.LastActionAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return GameActionResult.Ok(game);
    }

    public async Task<GameActionResult> MoveUnitAsync(int gameId, string playerId, string unitId, int toRow, int toCol)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return GameActionResult.Fail("Game not found");
        if (game.Phase != GamePhase.Playing) return GameActionResult.Fail("Game is not in playing phase");
        if (game.CurrentPlayerId != playerId) return GameActionResult.Fail("Not your turn");

        var unit = game.Units.FirstOrDefault(u => u.UnitId == unitId && u.IsAlive);
        if (unit == null) return GameActionResult.Fail("Unit not found");
        if (unit.OwnerId != playerId) return GameActionResult.Fail("Not your unit");
        if (unit.ActionsRemaining <= 0) return GameActionResult.Fail("No actions remaining");

        // Validate destination
        var terrain = GetTerrainAt(game.MapId, toRow, toCol);
        if (terrain == null) return GameActionResult.Fail("Invalid position");
        if (!TerrainConfig.IsWalkable(terrain)) return GameActionResult.Fail("Terrain is not walkable");
        if (game.Units.Any(u => u.Row == toRow && u.Col == toCol && u.IsAlive))
            return GameActionResult.Fail("Cell already occupied");

        // Validate range
        int distance = HexMath.GetHexDistance(new CellPosition(unit.Row, unit.Col), new CellPosition(toRow, toCol));
        if (distance > unit.MoveRange) return GameActionResult.Fail("Out of move range");

        LogAction(game, playerId, "move", $"{unit.UnitType} from ({unit.Row},{unit.Col}) to ({toRow},{toCol})");

        unit.Row = toRow;
        unit.Col = toCol;
        unit.ActionsRemaining--;

        game.UpdatedAt = DateTime.UtcNow;
        game.LastActionAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return GameActionResult.Ok(game);
    }

    public async Task<GameActionResult> AttackUnitAsync(int gameId, string playerId, string attackerUnitId, string targetUnitId)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return GameActionResult.Fail("Game not found");
        if (game.Phase != GamePhase.Playing) return GameActionResult.Fail("Game is not in playing phase");
        if (game.CurrentPlayerId != playerId) return GameActionResult.Fail("Not your turn");

        var attacker = game.Units.FirstOrDefault(u => u.UnitId == attackerUnitId && u.IsAlive);
        if (attacker == null) return GameActionResult.Fail("Attacker not found");
        if (attacker.OwnerId != playerId) return GameActionResult.Fail("Not your unit");
        if (attacker.ActionsRemaining <= 0) return GameActionResult.Fail("No actions remaining");

        var target = game.Units.FirstOrDefault(u => u.UnitId == targetUnitId && u.IsAlive);
        if (target == null) return GameActionResult.Fail("Target not found");
        if (target.OwnerId == playerId) return GameActionResult.Fail("Cannot attack own unit");

        // Validate range
        int distance = HexMath.GetHexDistance(
            new CellPosition(attacker.Row, attacker.Col),
            new CellPosition(target.Row, target.Col));
        if (distance > attacker.AttackRange) return GameActionResult.Fail("Out of attack range");

        int damage = attacker.AttackPower;
        target.Health -= damage;
        attacker.ActionsRemaining--;

        if (target.Health <= 0)
        {
            target.IsAlive = false;
            target.Health = 0;
            LogAction(game, playerId, "attack", $"{attacker.UnitType} eliminated {target.UnitType} at ({target.Row},{target.Col})");

            // Check captain elimination victory
            if (target.UnitType == "captain")
            {
                game.Phase = GamePhase.Victory;
                game.WinnerId = playerId;
                game.VictoryCondition = Models.VictoryCondition.CaptainEliminated;
                LogAction(game, playerId, "victory", "Captain eliminated — game over");
                UpdatePlayerStats(game);
            }
        }
        else
        {
            LogAction(game, playerId, "attack", $"{attacker.UnitType} dealt {damage} to {target.UnitType} at ({target.Row},{target.Col})");
        }

        game.UpdatedAt = DateTime.UtcNow;
        game.LastActionAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return GameActionResult.Ok(game);
    }

    public async Task<GameActionResult> PurchaseUnitAsync(int gameId, string playerId, string unitType, int row, int col)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return GameActionResult.Fail("Game not found");
        if (game.Phase != GamePhase.Playing) return GameActionResult.Fail("Game is not in playing phase");
        if (game.CurrentPlayerId != playerId) return GameActionResult.Fail("Not your turn");

        var stats = UnitDefinitions.Get(unitType);
        if (stats == null) return GameActionResult.Fail("Unknown unit type");
        if (stats.Cost <= 0) return GameActionResult.Fail("Unit cannot be purchased");

        // Validate spawn point
        var terrain = GetTerrainAt(game.MapId, row, col);
        if (terrain == null) return GameActionResult.Fail("Invalid position");
        if (!TerrainConfig.CanSpawn(terrain)) return GameActionResult.Fail("Not a spawn point");

        bool isPlayer1 = playerId == game.Player1Id;
        bool isValidSide = isPlayer1 ? col <= 3 : col >= 4;
        if (!isValidSide) return GameActionResult.Fail("Spawn point belongs to opponent");

        if (game.Units.Any(u => u.Row == row && u.Col == col && u.IsAlive))
            return GameActionResult.Fail("Spawn point occupied");

        // Check gold
        int gold = isPlayer1 ? game.Player1Gold : game.Player2Gold;
        if (gold < stats.Cost) return GameActionResult.Fail("Insufficient gold");

        // Deduct gold
        if (isPlayer1) game.Player1Gold -= stats.Cost;
        else game.Player2Gold -= stats.Cost;

        // Generate unique unit ID
        int unitCount = game.Units.Count;
        var unit = new GameUnit
        {
            GameId = gameId,
            UnitId = $"{(isPlayer1 ? "p1" : "p2")}-unit{unitCount + 1}",
            OwnerId = playerId,
            UnitType = unitType,
            Row = row,
            Col = col,
            Health = stats.MaxHealth,
            MaxHealth = stats.MaxHealth,
            AttackPower = stats.AttackPower,
            MoveRange = stats.MoveRange,
            AttackRange = stats.AttackRange,
            ActionsRemaining = stats.MaxActions,
            MaxActions = stats.MaxActions,
            IsAlive = true,
        };

        game.Units.Add(unit);
        LogAction(game, playerId, "purchase", $"Recruited {unitType} at ({row},{col}) for {stats.Cost} gold");

        game.UpdatedAt = DateTime.UtcNow;
        game.LastActionAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return GameActionResult.Ok(game);
    }

    public async Task<GameActionResult> EndTurnAsync(int gameId, string playerId)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return GameActionResult.Fail("Game not found");
        if (game.Phase != GamePhase.Playing) return GameActionResult.Fail("Game is not in playing phase");
        if (game.CurrentPlayerId != playerId) return GameActionResult.Fail("Not your turn");

        bool isPlayer1 = playerId == game.Player1Id;
        var terrainLookup = await GetTerrainLookup(game.MapId);

        // Apply terrain damage (lava)
        foreach (var unit in game.Units.Where(u => u.IsAlive).ToList())
        {
            var key = $"{unit.Row}-{unit.Col}";
            if (terrainLookup.TryGetValue(key, out var t))
            {
                int damage = TerrainConfig.GetDamage(t);
                string target = TerrainConfig.GetDamageTarget(t);
                if (damage > 0)
                {
                    bool shouldDamage = target == "all" ||
                        (target == "enemy" && unit.OwnerId != playerId);
                    if (shouldDamage)
                    {
                        unit.Health -= damage;
                        if (unit.Health <= 0)
                        {
                            unit.IsAlive = false;
                            unit.Health = 0;
                            LogAction(game, playerId, "terrain-kill", $"{unit.UnitType} perished from terrain hazard");

                            if (unit.UnitType == "captain")
                            {
                                string winnerId = unit.OwnerId == game.Player1Id ? game.Player2Id! : game.Player1Id;
                                game.Phase = GamePhase.Victory;
                                game.WinnerId = winnerId;
                                game.VictoryCondition = Models.VictoryCondition.CaptainEliminated;
                                game.UpdatedAt = DateTime.UtcNow;
                                UpdatePlayerStats(game);
                                await _context.SaveChangesAsync();
                                return GameActionResult.Ok(game);
                            }
                        }
                    }
                }
            }
        }

        // Process flag captures
        foreach (var unit in game.Units.Where(u => u.IsAlive && u.OwnerId == playerId))
        {
            var flag = game.Flags.FirstOrDefault(f => f.Row == unit.Row && f.Col == unit.Col);
            if (flag == null) continue;

            if (flag.ContestedById == playerId)
            {
                // Capture the flag
                string? previousOwner = flag.OwnerId;
                flag.OwnerId = playerId;
                flag.ContestedById = null;

                if (previousOwner == null)
                {
                    if (isPlayer1) game.Player1Income += 25;
                    else game.Player2Income += 25;
                }
                else if (previousOwner != playerId)
                {
                    if (isPlayer1) { game.Player1Income += 25; game.Player2Income -= 25; }
                    else { game.Player2Income += 25; game.Player1Income -= 25; }
                }
            }
            else if (flag.OwnerId != playerId)
            {
                flag.ContestedById = playerId;
            }
        }

        // Reset contested flags with no unit
        foreach (var flag in game.Flags)
        {
            var unitOnFlag = game.Units.FirstOrDefault(u => u.Row == flag.Row && u.Col == flag.Col && u.IsAlive);
            if (unitOnFlag == null || unitOnFlag.OwnerId != flag.ContestedById)
            {
                flag.ContestedById = null;
            }
        }

        // Doomsday check (after player 2 ends turn)
        if (!isPlayer1)
        {
            var allFlags = game.Flags.ToList();
            if (allFlags.Count > 0)
            {
                var firstOwner = allFlags[0].OwnerId;
                bool allSameOwner = firstOwner != null && allFlags.All(f => f.OwnerId == firstOwner);

                if (allSameOwner)
                {
                    if (game.DoomsdayControllingPlayerId == firstOwner)
                    {
                        game.DoomsdayTurnsHeld++;
                    }
                    else
                    {
                        game.DoomsdayControllingPlayerId = firstOwner;
                        game.DoomsdayTurnsHeld = 1;
                    }

                    if (game.DoomsdayTurnsHeld >= game.DoomsdayThreshold)
                    {
                        game.Phase = GamePhase.Victory;
                        game.WinnerId = firstOwner;
                        game.VictoryCondition = Models.VictoryCondition.Doomsday;
                        LogAction(game, playerId, "victory", "Doomsday — total flag domination");
                        game.UpdatedAt = DateTime.UtcNow;
                        UpdatePlayerStats(game);
                        await _context.SaveChangesAsync();
                        return GameActionResult.Ok(game);
                    }
                }
                else
                {
                    game.DoomsdayControllingPlayerId = null;
                    game.DoomsdayTurnsHeld = 0;
                }
            }
        }

        // Reset current player's unit actions
        foreach (var unit in game.Units.Where(u => u.IsAlive && u.OwnerId == playerId))
        {
            unit.ActionsRemaining = unit.MaxActions;
        }

        // Apply gold income
        if (isPlayer1) game.Player1Gold += game.Player1Income;
        else game.Player2Gold += game.Player2Income;

        // Switch player
        game.CurrentPlayerId = isPlayer1 ? game.Player2Id! : game.Player1Id;
        game.TurnStartedAt = DateTime.UtcNow;

        // Increment turn after player 2
        if (!isPlayer1) game.Turn++;

        LogAction(game, playerId, "end-turn", $"Ended turn {game.Turn}");
        game.UpdatedAt = DateTime.UtcNow;
        game.LastActionAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return GameActionResult.Ok(game);
    }

    public async Task<GameActionResult> ForfeitAsync(int gameId, string playerId, VictoryCondition reason = VictoryCondition.Forfeit)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return GameActionResult.Fail("Game not found");
        if (game.Phase == GamePhase.Victory || game.Phase == GamePhase.Abandoned)
            return GameActionResult.Fail("Game already ended");

        string winnerId = playerId == game.Player1Id ? (game.Player2Id ?? "") : game.Player1Id;
        if (string.IsNullOrEmpty(winnerId))
        {
            game.Phase = GamePhase.Abandoned;
        }
        else
        {
            game.Phase = GamePhase.Victory;
            game.WinnerId = winnerId;
            game.VictoryCondition = reason;
            UpdatePlayerStats(game);
        }

        LogAction(game, playerId, reason == VictoryCondition.Timeout ? "timeout" : "forfeit",
            reason == VictoryCondition.Timeout ? "Forfeited due to turn timeout" : "Player forfeited");
        game.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return GameActionResult.Ok(game);
    }

    public async Task<bool> DeleteGameAsync(int gameId, string playerId)
    {
        var game = await _context.Games.FindAsync(gameId);
        if (game == null) return false;
        if (game.Phase != GamePhase.Victory && game.Phase != GamePhase.Abandoned) return false;
        if (game.Player1Id != playerId && game.Player2Id != playerId) return false;

        _context.Games.Remove(game);
        await _context.SaveChangesAsync();
        return true;
    }

    #endregion

    #region Query Helpers

    public async Task<IEnumerable<CellPosition>> GetValidMovesAsync(int gameId, string unitId)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return Enumerable.Empty<CellPosition>();

        var unit = game.Units.FirstOrDefault(u => u.UnitId == unitId && u.IsAlive);
        if (unit == null || unit.ActionsRemaining <= 0) return Enumerable.Empty<CellPosition>();

        var terrainLookup = await GetTerrainLookup(game.MapId);

        return HexMath.GetCellsInRange(new CellPosition(unit.Row, unit.Col), unit.MoveRange, BoardSize, ColsPerRow)
            .Where(pos =>
            {
                var key = $"{pos.Row}-{pos.Col}";
                if (!terrainLookup.TryGetValue(key, out var terrain)) return false;
                if (!TerrainConfig.IsWalkable(terrain)) return false;
                if (game.Units.Any(u => u.Row == pos.Row && u.Col == pos.Col && u.IsAlive)) return false;
                return true;
            });
    }

    public async Task<IEnumerable<CellPosition>> GetValidAttacksAsync(int gameId, string unitId)
    {
        var game = await LoadFullGame(gameId);
        if (game == null) return Enumerable.Empty<CellPosition>();

        var unit = game.Units.FirstOrDefault(u => u.UnitId == unitId && u.IsAlive);
        if (unit == null || unit.ActionsRemaining <= 0) return Enumerable.Empty<CellPosition>();

        return HexMath.GetCellsInRange(new CellPosition(unit.Row, unit.Col), unit.AttackRange, BoardSize, ColsPerRow)
            .Where(pos => game.Units.Any(u => u.Row == pos.Row && u.Col == pos.Col && u.IsAlive && u.OwnerId != unit.OwnerId));
    }

    #endregion

    #region Helpers

    private async Task<Game?> LoadFullGame(int gameId)
    {
        return await _context.Games
            .Include(g => g.Map)
            .Include(g => g.Player1)
            .Include(g => g.Player2)
            .Include(g => g.Units)
            .Include(g => g.Flags)
            .Include(g => g.Actions.OrderByDescending(a => a.Timestamp).Take(50))
            .FirstOrDefaultAsync(g => g.Id == gameId);
    }

    private string? GetTerrainAt(int mapId, int row, int col)
    {
        return _context.TerrainCells
            .Where(tc => tc.MapId == mapId && tc.Row == row && tc.Col == col)
            .Select(tc => tc.TerrainType)
            .FirstOrDefault();
    }

    private async Task<Dictionary<string, string>> GetTerrainLookup(int mapId)
    {
        return await _context.TerrainCells
            .Where(tc => tc.MapId == mapId)
            .ToDictionaryAsync(tc => $"{tc.Row}-{tc.Col}", tc => tc.TerrainType);
    }

    private static void LogAction(Game game, string playerId, string actionType, string details)
    {
        game.Actions.Add(new GameAction
        {
            GameId = game.Id,
            PlayerId = playerId,
            Turn = game.Turn,
            ActionType = actionType,
            Details = details,
            Timestamp = DateTime.UtcNow,
        });
    }

    private void UpdatePlayerStats(Game game)
    {
        // Update stats — handled async; caller must SaveChanges
        if (game.WinnerId == game.Player1Id)
        {
            game.Player1.GamesWon++;
            game.Player1.GamesPlayed++;
            if (game.Player2 != null)
            {
                game.Player2.GamesLost++;
                game.Player2.GamesPlayed++;
            }
        }
        else if (game.WinnerId == game.Player2Id)
        {
            if (game.Player2 != null)
            {
                game.Player2.GamesWon++;
                game.Player2.GamesPlayed++;
            }
            game.Player1.GamesLost++;
            game.Player1.GamesPlayed++;
        }
    }

    #endregion
}
