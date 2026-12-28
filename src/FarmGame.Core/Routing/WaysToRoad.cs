namespace FarmGame.Core.Routing;

/// <summary>
/// The least way over ground between everywhere and a road, in map pixels, with some ground counting more
/// than other ground. Never changes, so copies of a simulation share it.
/// </summary>
internal sealed class WaysToRoad
{
    private readonly int _firstCell;
    private readonly double[] _ofCell;
    private readonly double[] _ofField;

    /// <param name="weightOf">How many times a map pixel of a cell counts.</param>
    public WaysToRoad(TravelGraph graph, Func<TravelGraph.Cell, double> weightOf)
    {
        _firstCell = graph.CellVertex(0);
        _ofCell = new double[graph.Cells.Length];
        Array.Fill(_ofCell, double.PositiveInfinity);
        var open = new PriorityQueue<int, (double Way, int Cell)>();
        foreach (var access in graph.Accesses) Reach(access.Cell, graph.LengthOf(access));
        while (open.TryDequeue(out var cell, out var key))
        {
            if (key.Way > _ofCell[cell]) continue;
            foreach (var (next, lengthPx) in graph.Neighbours(cell))
                Reach(next, key.Way + lengthPx * (weightOf(graph.Cells[cell]) + weightOf(graph.Cells[next])) / 2);
        }

        _ofField = new double[graph.FieldCount];
        Array.Fill(_ofField, double.PositiveInfinity);
        for (var c = 0; c < _ofCell.Length; c++) _ofField[graph.Cells[c].Field] = Math.Min(_ofField[graph.Cells[c].Field], _ofCell[c]);

        void Reach(int cell, double way)
        {
            if (way >= _ofCell[cell]) return;
            _ofCell[cell] = way;
            open.Enqueue(cell, (way, cell));
        }
    }

    /// <summary>From a vertex of the graph; 0 if it is on a road.</summary>
    public double OfVertex(int vertex) => vertex < _firstCell ? 0 : _ofCell[vertex - _firstCell];

    /// <summary>From the nearest ground of a field, by its index in the graph.</summary>
    public double OfField(int field) => _ofField[field];
}
