namespace MapAPI.Models;

public class Game
{
    public int Id { get; set; }
    public int MapId { get; set; }
    public string Player1Id { get; set; } = string.Empty;
    public string? Player2Id { get; set; }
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
    public DateTime? TurnStartedAt { get; set; }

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
