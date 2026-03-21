using MapAPI.Models;
using MapAPI.Utilities;

namespace MapAPI.Services;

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
    Task<IEnumerable<Game>> GetGamesForPlayerAsync(string playerId, string? filter = null);
    Task<IEnumerable<Game>> GetOpenGamesAsync();
    Task<int> GetActiveGameCountAsync(string playerId);

    // Game actions
    Task<GameActionResult> PlaceUnitAsync(int gameId, string playerId, string unitType, int row, int col);
    Task<GameActionResult> MoveUnitAsync(int gameId, string playerId, string unitId, int toRow, int toCol);
    Task<GameActionResult> AttackUnitAsync(int gameId, string playerId, string attackerUnitId, string targetUnitId);
    Task<GameActionResult> PurchaseUnitAsync(int gameId, string playerId, string unitType, int row, int col);
    Task<GameActionResult> EndTurnAsync(int gameId, string playerId);
    Task<GameActionResult> ForfeitAsync(int gameId, string playerId, VictoryCondition reason = VictoryCondition.Forfeit);
    Task<bool> DeleteGameAsync(int gameId, string playerId);

    // Query helpers
    Task<IEnumerable<CellPosition>> GetValidMovesAsync(int gameId, string unitId);
    Task<IEnumerable<CellPosition>> GetValidAttacksAsync(int gameId, string unitId);
}

public class GameActionResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public Game? Game { get; set; }

    public static GameActionResult Ok(Game game) => new() { Success = true, Game = game };
    public static GameActionResult Fail(string error) => new() { Success = false, Error = error };
}
