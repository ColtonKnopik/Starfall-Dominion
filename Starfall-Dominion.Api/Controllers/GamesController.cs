using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MapAPI.Models;
using MapAPI.Services;
using MapAPI.Utilities;

namespace MapAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class GamesController : ControllerBase
{
    private readonly IGameLogicService _gameLogic;
    private readonly IConfiguration _config;

    public GamesController(IGameLogicService gameLogic, IConfiguration config)
    {
        _gameLogic = gameLogic;
        _config = config;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost]
    public async Task<ActionResult> CreateGame(CreateGameRequest request)
    {
        var maxGames = _config.GetValue<int>("GameRules:MaxActiveGamesPerPlayer", 30);
        var activeCount = await _gameLogic.GetActiveGameCountAsync(UserId);
        if (activeCount >= maxGames)
            return BadRequest(new { error = $"You already have {activeCount} active games (max {maxGames})" });

        var game = await _gameLogic.CreateGameAsync(UserId, request.MapId);
        return CreatedAtAction(nameof(GetGame), new { id = game.Id }, MapToDto(game));
    }

    [HttpGet]
    public async Task<ActionResult> GetGames([FromQuery] string? filter)
    {
        var games = await _gameLogic.GetGamesForPlayerAsync(UserId, filter);
        return Ok(games.Select(MapToDto));
    }

    [HttpGet("open")]
    public async Task<ActionResult> GetOpenGames()
    {
        var games = await _gameLogic.GetOpenGamesAsync();
        return Ok(games.Select(MapToDto));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult> GetGame(int id)
    {
        var game = await _gameLogic.GetGameAsync(id);
        if (game == null) return NotFound();
        if (game.Player1Id != UserId && game.Player2Id != UserId)
            return Forbid();

        return Ok(MapToDetailDto(game));
    }

    [HttpPost("{id}/join")]
    public async Task<ActionResult> JoinGame(int id)
    {
        var maxGames = _config.GetValue<int>("GameRules:MaxActiveGamesPerPlayer", 30);
        var activeCount = await _gameLogic.GetActiveGameCountAsync(UserId);
        if (activeCount >= maxGames)
            return BadRequest(new { error = $"You already have {activeCount} active games (max {maxGames})" });

        var game = await _gameLogic.JoinGameAsync(id, UserId);
        if (game == null) return BadRequest(new { error = "Cannot join this game" });
        return Ok(MapToDetailDto(game));
    }

    [HttpPost("{id}/place")]
    public async Task<ActionResult> PlaceUnit(int id, PlaceUnitRequest request)
    {
        var result = await _gameLogic.PlaceUnitAsync(id, UserId, request.UnitType, request.Row, request.Col);
        return HandleResult(result);
    }

    [HttpPost("{id}/move")]
    public async Task<ActionResult> MoveUnit(int id, MoveUnitRequest request)
    {
        var result = await _gameLogic.MoveUnitAsync(id, UserId, request.UnitId, request.ToRow, request.ToCol);
        return HandleResult(result);
    }

    [HttpPost("{id}/attack")]
    public async Task<ActionResult> AttackUnit(int id, AttackUnitRequest request)
    {
        var result = await _gameLogic.AttackUnitAsync(id, UserId, request.AttackerUnitId, request.TargetUnitId);
        return HandleResult(result);
    }

    [HttpPost("{id}/purchase")]
    public async Task<ActionResult> PurchaseUnit(int id, PurchaseUnitRequest request)
    {
        var result = await _gameLogic.PurchaseUnitAsync(id, UserId, request.UnitType, request.Row, request.Col);
        return HandleResult(result);
    }

    [HttpPost("{id}/end-turn")]
    public async Task<ActionResult> EndTurn(int id)
    {
        var result = await _gameLogic.EndTurnAsync(id, UserId);
        return HandleResult(result);
    }

    [HttpPost("{id}/forfeit")]
    public async Task<ActionResult> Forfeit(int id)
    {
        var result = await _gameLogic.ForfeitAsync(id, UserId);
        return HandleResult(result);
    }

    [HttpGet("{id}/valid-moves/{unitId}")]
    public async Task<ActionResult> GetValidMoves(int id, string unitId)
    {
        var game = await _gameLogic.GetGameAsync(id);
        if (game == null) return NotFound();
        if (game.Player1Id != UserId && game.Player2Id != UserId) return Forbid();

        var moves = await _gameLogic.GetValidMovesAsync(id, unitId);
        return Ok(moves.Select(p => new { row = p.Row, col = p.Col }));
    }

    [HttpGet("{id}/valid-attacks/{unitId}")]
    public async Task<ActionResult> GetValidAttacks(int id, string unitId)
    {
        var game = await _gameLogic.GetGameAsync(id);
        if (game == null) return NotFound();
        if (game.Player1Id != UserId && game.Player2Id != UserId) return Forbid();

        var attacks = await _gameLogic.GetValidAttacksAsync(id, unitId);
        return Ok(attacks.Select(p => new { row = p.Row, col = p.Col }));
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteGame(int id)
    {
        var deleted = await _gameLogic.DeleteGameAsync(id, UserId);
        if (!deleted) return BadRequest(new { error = "Cannot delete this game" });
        return NoContent();
    }

    private ActionResult HandleResult(GameActionResult result)
    {
        if (!result.Success)
            return BadRequest(new { error = result.Error });
        return Ok(MapToDetailDto(result.Game!));
    }

    private static GameListDto MapToDto(Game game)
    {
        return new GameListDto
        {
            Id = game.Id,
            MapId = game.MapId,
            MapName = game.Map?.Name ?? "Unknown",
            Player1Id = game.Player1Id,
            Player1Name = game.Player1?.DisplayName ?? "",
            Player2Id = game.Player2Id,
            Player2Name = game.Player2?.DisplayName,
            CurrentPlayerId = game.CurrentPlayerId,
            Turn = game.Turn,
            Phase = game.Phase.ToString(),
            WinnerId = game.WinnerId,
            VictoryCondition = game.VictoryCondition?.ToString(),
            CreatedAt = game.CreatedAt,
            UpdatedAt = game.UpdatedAt,
            TurnStartedAt = game.TurnStartedAt,
        };
    }

    private static GameDetailResponseDto MapToDetailDto(Game game)
    {
        return new GameDetailResponseDto
        {
            Id = game.Id,
            MapId = game.MapId,
            MapName = game.Map?.Name ?? "Unknown",
            Player1Id = game.Player1Id,
            Player1Name = game.Player1?.DisplayName ?? "",
            Player2Id = game.Player2Id,
            Player2Name = game.Player2?.DisplayName,
            CurrentPlayerId = game.CurrentPlayerId,
            Turn = game.Turn,
            Phase = game.Phase.ToString(),
            WinnerId = game.WinnerId,
            VictoryCondition = game.VictoryCondition?.ToString(),
            Player1Gold = game.Player1Gold,
            Player2Gold = game.Player2Gold,
            Player1Income = game.Player1Income,
            Player2Income = game.Player2Income,
            DoomsdayControllingPlayerId = game.DoomsdayControllingPlayerId,
            DoomsdayTurnsHeld = game.DoomsdayTurnsHeld,
            DoomsdayThreshold = game.DoomsdayThreshold,
            CreatedAt = game.CreatedAt,
            UpdatedAt = game.UpdatedAt,
            TurnStartedAt = game.TurnStartedAt,
            Units = game.Units.Where(u => u.IsAlive).Select(u => new GameUnitResponseDto
            {
                UnitId = u.UnitId,
                OwnerId = u.OwnerId,
                UnitType = u.UnitType,
                Row = u.Row,
                Col = u.Col,
                Health = u.Health,
                MaxHealth = u.MaxHealth,
                AttackPower = u.AttackPower,
                MoveRange = u.MoveRange,
                AttackRange = u.AttackRange,
                ActionsRemaining = u.ActionsRemaining,
                MaxActions = u.MaxActions,
            }).ToList(),
            Flags = game.Flags.Select(f => new GameFlagResponseDto
            {
                Row = f.Row,
                Col = f.Col,
                OwnerId = f.OwnerId,
                ContestedById = f.ContestedById,
            }).ToList(),
            RecentActions = game.Actions.OrderByDescending(a => a.Timestamp).Take(50).Select(a => new GameActionResponseDto
            {
                Turn = a.Turn,
                PlayerId = a.PlayerId,
                ActionType = a.ActionType,
                Details = a.Details,
                Timestamp = a.Timestamp,
            }).ToList(),
        };
    }
}

#region Request DTOs

public class CreateGameRequest
{
    [Required]
    public int MapId { get; set; }
}

public class PlaceUnitRequest
{
    [Required]
    public string UnitType { get; set; } = string.Empty;

    [Range(0, 7)]
    public int Row { get; set; }

    [Range(0, 7)]
    public int Col { get; set; }
}

public class MoveUnitRequest
{
    [Required]
    public string UnitId { get; set; } = string.Empty;

    [Range(0, 7)]
    public int ToRow { get; set; }

    [Range(0, 7)]
    public int ToCol { get; set; }
}

public class AttackUnitRequest
{
    [Required]
    public string AttackerUnitId { get; set; } = string.Empty;

    [Required]
    public string TargetUnitId { get; set; } = string.Empty;
}

public class PurchaseUnitRequest
{
    [Required]
    public string UnitType { get; set; } = string.Empty;

    [Range(0, 7)]
    public int Row { get; set; }

    [Range(0, 7)]
    public int Col { get; set; }
}

#endregion

#region Response DTOs

public class GameListDto
{
    public int Id { get; set; }
    public int MapId { get; set; }
    public string MapName { get; set; } = string.Empty;
    public string Player1Id { get; set; } = string.Empty;
    public string Player1Name { get; set; } = string.Empty;
    public string? Player2Id { get; set; }
    public string? Player2Name { get; set; }
    public string CurrentPlayerId { get; set; } = string.Empty;
    public int Turn { get; set; }
    public string Phase { get; set; } = string.Empty;
    public string? WinnerId { get; set; }
    public string? VictoryCondition { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? TurnStartedAt { get; set; }
}

public class GameDetailResponseDto : GameListDto
{
    public int Player1Gold { get; set; }
    public int Player2Gold { get; set; }
    public int Player1Income { get; set; }
    public int Player2Income { get; set; }
    public string? DoomsdayControllingPlayerId { get; set; }
    public int DoomsdayTurnsHeld { get; set; }
    public int DoomsdayThreshold { get; set; }
    public List<GameUnitResponseDto> Units { get; set; } = new();
    public List<GameFlagResponseDto> Flags { get; set; } = new();
    public List<GameActionResponseDto> RecentActions { get; set; } = new();
}

public class GameUnitResponseDto
{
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
}

public class GameFlagResponseDto
{
    public int Row { get; set; }
    public int Col { get; set; }
    public string? OwnerId { get; set; }
    public string? ContestedById { get; set; }
}

public class GameActionResponseDto
{
    public int Turn { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime Timestamp { get; set; }
}

#endregion
