namespace NfaDemo;

// ─────────────────────────────────────────────────────────────
// DIAGRAM STEP 1 – WORKING OUT WHERE EVERYTHING GOES
//
// Goal: draw the NFA left-to-right like a textbook diagram.
//
//   1. Find the "loop-back" arrows (they would make the drawing
//      circular), using a depth-first search.
//   2. Ignoring those, give each state a COLUMN = the longest
//      path of arrows from the start state.
//   3. Within a column, stack the states vertically, placing each
//      one near the average height of the states that feed it.
//
// This class only does maths. NfaDiagram.cs does the painting.
// ─────────────────────────────────────────────────────────────
public sealed class DiagramLayout
{
    public const float Radius = 17f;

    private const float ColumnGap = 85f;
    private const float RowGap = 62f;
    private const float MarginX = 70f;
    private const float MarginY = 115f;   // room for the arcs above and below

    public Dictionary<State, PointF> Positions { get; } = new();
    public Dictionary<State, int> Columns { get; } = new();
    public HashSet<Transition> BackEdges { get; } = new();

    public float Width { get; }
    public float Height { get; }

    public DiagramLayout(Nfa nfa)
    {
        var order = FindBackEdges(nfa.Start);
        AssignColumns(order);
        var heights = AssignHeights(order);

        // Turn "column + height" into real pixel positions.
        float minY = heights.Values.Min();
        float maxY = heights.Values.Max();
        int lastColumn = Columns.Values.Max();

        foreach (var state in order)
            Positions[state] = new PointF(
                MarginX + Columns[state] * ColumnGap,
                MarginY + (heights[state] - minY));

        Width = MarginX * 2 + lastColumn * ColumnGap;
        Height = MarginY * 2 + (maxY - minY);
    }

    // ── Step 1: depth-first search ─────────────────────────────

    /// <summary>
    /// Marks arrows that point back to a state still being explored (loops).
    /// Returns the states in "left-to-right" (topological) order.
    /// </summary>
    private List<State> FindBackEdges(State start)
    {
        var mark = new Dictionary<State, int>();   // 1 = in progress, 2 = finished
        var finished = new List<State>();

        void Visit(State s)
        {
            mark[s] = 1;
            foreach (var t in s.Transitions)
            {
                mark.TryGetValue(t.Target, out int m);
                if (m == 1) BackEdges.Add(t);          // loops back → draw as an arc
                else if (m == 0) Visit(t.Target);
            }
            mark[s] = 2;
            finished.Add(s);
        }

        Visit(start);
        finished.Reverse();
        return finished;
    }

    // ── Step 2: columns ────────────────────────────────────────

    private void AssignColumns(List<State> order)
    {
        foreach (var s in order) Columns[s] = 0;

        foreach (var u in order)
            foreach (var t in u.Transitions)
                if (!BackEdges.Contains(t))
                    Columns[t.Target] = Math.Max(Columns[t.Target], Columns[u] + 1);
    }

    // ── Step 3: vertical position inside each column ───────────

    private Dictionary<State, float> AssignHeights(List<State> order)
    {
        // Who feeds each state? (loop-back arrows ignored)
        var feeders = order.ToDictionary(s => s, _ => new List<State>());
        foreach (var u in order)
            foreach (var t in u.Transitions)
                if (!BackEdges.Contains(t))
                    feeders[t.Target].Add(u);

        var heights = new Dictionary<State, float>();
        int lastColumn = Columns.Values.Max();

        for (int col = 0; col <= lastColumn; col++)
        {
            var wanted = order
                .Where(s => Columns[s] == col)
                .Select(s => (State: s,
                              Height: col == 0 ? 0f : feeders[s].Average(f => heights[f])))
                .OrderBy(x => x.Height)
                .ThenBy(x => x.State.Id)
                .ToList();

            // Place each state at its wanted height, but never closer than RowGap.
            float previous = float.NegativeInfinity;
            foreach (var (state, height) in wanted)
            {
                float placed = Math.Max(height, previous + RowGap);
                heights[state] = placed;
                previous = placed;
            }
        }
        return heights;
    }
}
