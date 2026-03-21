using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MapAPI.Models;

namespace MapAPI.Data;

public class MapDbContext : IdentityDbContext<AppUser>
{
    public MapDbContext(DbContextOptions<MapDbContext> options) : base(options)
    {
    }

    public DbSet<Map> Maps { get; set; }
    public DbSet<TerrainCell> TerrainCells { get; set; }
    public DbSet<Game> Games { get; set; }
    public DbSet<GameUnit> GameUnits { get; set; }
    public DbSet<GameFlag> GameFlags { get; set; }
    public DbSet<GameAction> GameActions { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Map>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.HasMany(e => e.TerrainCells)
                  .WithOne(e => e.Map)
                  .HasForeignKey(e => e.MapId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TerrainCell>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TerrainType).IsRequired().HasMaxLength(20);
            entity.HasIndex(e => new { e.MapId, e.Row, e.Col }).IsUnique();
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.Property(e => e.DisplayName).HasMaxLength(50);
        });

        modelBuilder.Entity<Game>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Phase).HasConversion<string>().HasMaxLength(30);
            entity.Property(e => e.VictoryCondition).HasConversion<string>().HasMaxLength(30);

            entity.HasOne(e => e.Map)
                  .WithMany()
                  .HasForeignKey(e => e.MapId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Player1)
                  .WithMany(u => u.GamesAsPlayer1)
                  .HasForeignKey(e => e.Player1Id)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Player2)
                  .WithMany(u => u.GamesAsPlayer2)
                  .HasForeignKey(e => e.Player2Id)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Winner)
                  .WithMany()
                  .HasForeignKey(e => e.WinnerId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(e => e.Units)
                  .WithOne(u => u.Game)
                  .HasForeignKey(u => u.GameId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.Flags)
                  .WithOne(f => f.Game)
                  .HasForeignKey(f => f.GameId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.Actions)
                  .WithOne(a => a.Game)
                  .HasForeignKey(a => a.GameId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GameUnit>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UnitId).HasMaxLength(50);
            entity.Property(e => e.UnitType).IsRequired().HasMaxLength(30);
            entity.HasIndex(e => new { e.GameId, e.UnitId }).IsUnique();
        });

        modelBuilder.Entity<GameFlag>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.GameId, e.Row, e.Col }).IsUnique();
        });

        modelBuilder.Entity<GameAction>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ActionType).IsRequired().HasMaxLength(30);
            entity.HasIndex(e => new { e.GameId, e.Turn });
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Token).IsUnique();
            entity.HasOne(e => e.User)
                  .WithMany()
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
