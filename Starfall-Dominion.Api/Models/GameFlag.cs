namespace MapAPI.Models;

public class GameFlag
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public string? OwnerId { get; set; }
    public string? ContestedById { get; set; }

    // Navigation
    public Game Game { get; set; } = null!;
}
