namespace MapAPI.Models;

public class GameAction
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public int Turn { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // Navigation
    public Game Game { get; set; } = null!;
}
