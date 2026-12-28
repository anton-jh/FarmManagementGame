namespace FarmGame.Core.Routing;

/// <summary>
/// The least that the last stretch of a way costs, from where it comes onto the goal's field for good. Counts what
/// is on the ground around the goal, so a search doesn't look everywhere for a way around what every way has to cross.
/// </summary>
internal sealed class LastStretch(TravelGraph graph)
{
    // What it costs from a cell to the goal without leaving the field. An entry counts only if its number is the current one.
    private readonly double[] _cost = new double[graph.Cells.Length];
    private readonly int[] _stretch = new int[graph.Cells.Length];
    private readonly PriorityQueue<int, (double Cost, int Cell)> _open = new();
    private int _stretches;
    private double _fromEdge;

    /// <summary>Looks around a goal, up to the nearest cell where a way can come onto its field.</summary>
    public void Explore(int goal, GroundCosts costs)
    {
        _stretches++;
        _open.Clear();
        _fromEdge = double.PositiveInfinity;
        Reach(goal, 0);
        while (_open.TryDequeue(out var cell, out var key))
        {
            if (key.Cost > _cost[cell]) continue;
            if (IsAtEdge(cell))
            {
                _fromEdge = key.Cost;
                return;
            }
            var weight = costs.WeightOf(cell);
            foreach (var next in graph.Neighbours(cell)) Reach(next.Cell, key.Cost + costs.To(next, weight));
        }
    }

    /// <summary>From a cell of the goal's field, whether or not the way leaves the field again.</summary>
    public double From(int cell) => _stretch[cell] == _stretches ? Math.Min(_cost[cell], _fromEdge) : _fromEdge;

    /// <summary>From anywhere outside the field, once it is reached.</summary>
    public double FromEdge => _fromEdge;

    private bool IsAtEdge(int cell)
    {
        if (graph.AccessesOf(cell).Length > 0) return true;
        foreach (var next in graph.Neighbours(cell))
            if (graph.Cells[next.Cell].Field != graph.Cells[cell].Field) return true;
        return false;
    }

    private void Reach(int cell, double cost)
    {
        if (_stretch[cell] == _stretches && cost >= _cost[cell]) return;
        _stretch[cell] = _stretches;
        _cost[cell] = cost;
        _open.Enqueue(cell, (cost, cell));
    }
}
