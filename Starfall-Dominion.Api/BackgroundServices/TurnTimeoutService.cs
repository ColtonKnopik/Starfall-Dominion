using Microsoft.EntityFrameworkCore;
using MapAPI.Data;
using MapAPI.Models;
using MapAPI.Services;

namespace MapAPI.BackgroundServices;

public class TurnTimeoutService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<TurnTimeoutService> _logger;

    public TurnTimeoutService(
        IServiceScopeFactory scopeFactory,
        IConfiguration config,
        ILogger<TurnTimeoutService> logger)
    {
        _scopeFactory = scopeFactory;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckExpiredTurns();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking expired turns");
            }

            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }

    private async Task CheckExpiredTurns()
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MapDbContext>();
        var logic = scope.ServiceProvider.GetRequiredService<IGameLogicService>();
        var timeoutHours = _config.GetValue<int>("GameRules:TurnTimeoutHours", 48);

        var cutoff = DateTime.UtcNow.AddHours(-timeoutHours);

        var timedOut = await db.Games
            .Where(g => g.Phase == GamePhase.Playing || g.Phase == GamePhase.Placement)
            .Where(g => g.TurnStartedAt != null && g.TurnStartedAt < cutoff)
            .ToListAsync();

        foreach (var game in timedOut)
        {
            _logger.LogInformation("Game {GameId} timed out for player {PlayerId}", game.Id, game.CurrentPlayerId);
            await logic.ForfeitAsync(game.Id, game.CurrentPlayerId, VictoryCondition.Timeout);
        }
    }
}
