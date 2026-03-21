namespace MapAPI.Data;

public static class UnitDefinitions
{
    public static readonly Dictionary<string, UnitStats> All = new()
    {
        ["captain"] = new UnitStats("Captain", 0, 150, 30, 0, 1, 1),
        ["berserker"] = new UnitStats("Berserker", 50, 100, 25, 2, 1, 2),
        ["marine"] = new UnitStats("Marine", 40, 75, 20, 2, 2, 2),
        ["daft"] = new UnitStats("Daft", 60, 80, 30, 2, 1, 2),
        ["punk"] = new UnitStats("Punk", 60, 80, 30, 2, 1, 2),
        ["tank"] = new UnitStats("Tank", 100, 150, 40, 1, 2, 2),
        ["kobold"] = new UnitStats("Kobold", 25, 50, 15, 3, 1, 2),
        ["roman"] = new UnitStats("Roman Legionnaire", 100, 100, 40, 2, 1, 2),
        ["alienshieldbearer"] = new UnitStats("Alien Shield Bearer", 50, 100, 20, 2, 1, 2),
    };

    public static UnitStats? Get(string unitType)
    {
        return All.GetValueOrDefault(unitType);
    }
}

public record UnitStats(
    string DisplayName,
    int Cost,
    int MaxHealth,
    int AttackPower,
    int MoveRange,
    int AttackRange,
    int MaxActions
);
