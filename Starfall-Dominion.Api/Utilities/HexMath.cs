namespace MapAPI.Utilities;

public record CellPosition(int Row, int Col);

public static class HexMath
{
    public static int GetHexDistance(CellPosition a, CellPosition b)
    {
        int x1 = a.Col - (a.Row - (a.Row & 1)) / 2;
        int z1 = a.Row;
        int y1 = -x1 - z1;

        int x2 = b.Col - (b.Row - (b.Row & 1)) / 2;
        int z2 = b.Row;
        int y2 = -x2 - z2;

        return (Math.Abs(x1 - x2) + Math.Abs(y1 - y2) + Math.Abs(z1 - z2)) / 2;
    }

    public static List<CellPosition> GetNeighbors(CellPosition pos)
    {
        int row = pos.Row;
        int col = pos.Col;
        bool isEvenRow = row % 2 == 0;

        if (isEvenRow)
        {
            return new List<CellPosition>
            {
                new(row - 1, col - 1),
                new(row - 1, col),
                new(row, col + 1),
                new(row + 1, col),
                new(row + 1, col - 1),
                new(row, col - 1),
            };
        }
        else
        {
            return new List<CellPosition>
            {
                new(row - 1, col),
                new(row - 1, col + 1),
                new(row, col + 1),
                new(row + 1, col + 1),
                new(row + 1, col),
                new(row, col - 1),
            };
        }
    }

    public static List<CellPosition> GetCellsInRange(CellPosition center, int range, int maxRow, int maxCol)
    {
        var cells = new List<CellPosition>();

        for (int row = 0; row < maxRow; row++)
        {
            for (int col = 0; col < maxCol; col++)
            {
                var pos = new CellPosition(row, col);
                int distance = GetHexDistance(center, pos);
                if (distance <= range && distance > 0)
                {
                    cells.Add(pos);
                }
            }
        }

        return cells;
    }
}
