namespace MapAPI.Data;

public static class TerrainConfig
{
    public static readonly Dictionary<string, TerrainProperties> All = new()
    {
        ["water"] = new("Water", Walkable: false),
        ["land"] = new("Land", Walkable: true),
        ["lava"] = new("Lava", Walkable: true, DamagePerTurn: 15, DamageTarget: "enemy"),
        ["void"] = new("Void", Walkable: false),
        ["mountain"] = new("Mountain", Walkable: false),
        ["spawn"] = new("Spawn", Walkable: true, CanSpawn: true),
        ["flag"] = new("Flag", Walkable: true),
    };

    public static bool IsWalkable(string terrain) => All.GetValueOrDefault(terrain)?.Walkable ?? false;
    public static bool CanSpawn(string terrain) => All.GetValueOrDefault(terrain)?.CanSpawn ?? false;
    public static int GetDamage(string terrain) => All.GetValueOrDefault(terrain)?.DamagePerTurn ?? 0;
    public static string GetDamageTarget(string terrain) => All.GetValueOrDefault(terrain)?.DamageTarget ?? "none";
}

public record TerrainProperties(
    string Name,
    bool Walkable,
    int DamagePerTurn = 0,
    string DamageTarget = "none",
    bool CanSpawn = false
);
