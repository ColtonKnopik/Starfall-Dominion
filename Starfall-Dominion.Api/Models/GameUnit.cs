namespace MapAPI.Models;

public class GameUnit
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public string UnitId { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string UnitType { get; set; } = string.Empty;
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
