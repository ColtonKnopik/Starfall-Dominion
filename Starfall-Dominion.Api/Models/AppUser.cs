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
    public int Elo { get; set; } = 1000; // Placeholder — Elo calculation is post-MVP

    // Navigation
    public ICollection<Game> GamesAsPlayer1 { get; set; } = new List<Game>();
    public ICollection<Game> GamesAsPlayer2 { get; set; } = new List<Game>();
}
