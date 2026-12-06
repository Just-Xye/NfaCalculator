using System.Drawing.Drawing2D;

namespace NfaDemo;

// ─────────────────────────────────────────────────────────────
// DIAGRAM STEP 2 – PAINTING THE NFA
//
// How to read the picture:
//   ● circle            = a state        (double circle = accept)
//   ● solid blue arrow  = consumes a character (label says which)
//   ● dashed grey arrow = ε, a free move
//   ● gold circle       = state is ACTIVE right now
//   ● arcs above        = loops back,  arcs below = long skips forward
//
// The panel scrolls, and Ctrl + mouse wheel zooms.
// ─────────────────────────────────────────────────────────────
public sealed class NfaDiagram : Panel
{
    private static readonly Font NodeFont = new("Segoe UI", 8.5f, FontStyle.Bold);
    private static readonly Font LabelFont = new("Segoe UI", 8f);

    private static readonly Color ConsumeColor = Color.RoyalBlue;
    private static readonly Color EpsilonColor = Color.Gray;

    private readonly Nfa _nfa;
    private readonly DiagramLayout _layout;
    private HashSet<State> _active = new();
    private float _zoom = 1f;

    public NfaDiagram(Nfa nfa)
    {
        _nfa = nfa;
        _layout = new DiagramLayout(nfa);

        AutoScroll = true;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.White;

        UpdateScrollSize();
        MouseEnter += (_, _) => Focus();   // so the mouse wheel works
    }

    /// <summary>Light up these states in gold.</summary>
    public void ShowActive(IEnumerable<State> active)
    {
        _active = new HashSet<State>(active);
        Invalidate();
    }

    // ── Zoom & scroll ──────────────────────────────────────────

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if ((ModifierKeys & Keys.Control) != 0)
        {
            _zoom *= e.Delta > 0 ? 1.1f : 1 / 1.1f;
            _zoom = Math.Clamp(_zoom, 0.3f, 2.5f);
            UpdateScrollSize();
            Invalidate();
        }
        else
        {
            base.OnMouseWheel(e);
        }
    }

    private void UpdateScrollSize() =>
        AutoScrollMinSize = new Size(
            (int)(_layout.Width * _zoom),
            (int)(_layout.Height * _zoom));

    // ── Painting ───────────────────────────────────────────────

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
        g.ScaleTransform(_zoom, _zoom);

        // Arrows first, circles on top so the arrow tips tuck underneath.
        foreach (var state in _nfa.States)
            foreach (var t in state.Transitions)
                DrawArrow(g, state, t);

        foreach (var state in _nfa.States)
            DrawState(g, state);
    }

    // ── States ─────────────────────────────────────────────────

    private void DrawState(Graphics g, State state)
    {
        if (!_layout.Positions.TryGetValue(state, out var p)) return;
        float r = DiagramLayout.Radius;

        var circle = new RectangleF(p.X - r, p.Y - r, 2 * r, 2 * r);
        bool active = _active.Contains(state);

        g.FillEllipse(active ? Brushes.Gold : Brushes.White, circle);
        g.DrawEllipse(Pens.Black, circle);

        if (state.IsAccepting)   // double circle
            g.DrawEllipse(Pens.Black, p.X - r + 4, p.Y - r + 4, 2 * r - 8, 2 * r - 8);

        using var centered = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(state.Name, NodeFont, Brushes.Black, circle, centered);

        if (state == _nfa.Start)
        {
            using var pen = new Pen(Color.Black, 1.8f);
            var from = new PointF(p.X - r - 32, p.Y);
            var to = new PointF(p.X - r, p.Y);
            g.DrawLine(pen, from, to);
            DrawArrowHead(g, Color.Black, from, to);
            g.DrawString("start", LabelFont, Brushes.Black, p.X - r - 38, p.Y - 22);
        }
    }

    // ── Arrows ─────────────────────────────────────────────────

    private void DrawArrow(Graphics g, State from, Transition t)
    {
        if (!_layout.Positions.TryGetValue(from, out var a)) return;
        if (!_layout.Positions.TryGetValue(t.Target, out var b)) return;

        float r = DiagramLayout.Radius;
        bool isBack = _layout.BackEdges.Contains(t);
        int span = Math.Abs(_layout.Columns[t.Target] - _layout.Columns[from]);

        // Four points describe a Bézier curve: start, 2 "pull" points, end.
        PointF p0, c1, c2, p3;

        if (isBack)
        {
            // Loop back: arc OVER the top.
            float top = Math.Min(a.Y, b.Y) - r;
            float h = ArcHeight(span);
            p0 = new PointF(a.X, a.Y - r);
            p3 = new PointF(b.X, b.Y - r);
            c1 = new PointF(a.X, top - h);
            c2 = new PointF(b.X, top - h);
        }
        else if (span > 1)
        {
            // Long skip forward: arc UNDER the bottom, so it avoids the states in between.
            float bottom = Math.Max(a.Y, b.Y) + r;
            float h = ArcHeight(span);
            p0 = new PointF(a.X, a.Y + r);
            p3 = new PointF(b.X, b.Y + r);
            c1 = new PointF(a.X, bottom + h);
            c2 = new PointF(b.X, bottom + h);
        }
        else
        {
            // Neighbouring columns: gentle S-curve from right edge to left edge.
            p0 = new PointF(a.X + r, a.Y);
            p3 = new PointF(b.X - r, b.Y);
            float dx = (p3.X - p0.X) / 2;
            c1 = new PointF(p0.X + dx, p0.Y);
            c2 = new PointF(p3.X - dx, p3.Y);
        }

        var color = t.IsEpsilon ? EpsilonColor : ConsumeColor;
        using var pen = new Pen(color, t.IsEpsilon ? 1.2f : 2.2f);
        if (t.IsEpsilon) pen.DashStyle = DashStyle.Dash;

        g.DrawBezier(pen, p0, c1, c2, p3);
        DrawArrowHead(g, color, c2, p3);

        // Only label arrows that consume a character – ε is shown by the dashes.
        if (!t.IsEpsilon)
        {
            var mid = new PointF(
                (p0.X + 3 * c1.X + 3 * c2.X + p3.X) / 8,
                (p0.Y + 3 * c1.Y + 3 * c2.Y + p3.Y) / 8);
            DrawLabel(g, t.Label, mid);
        }
    }

    // Longer jumps get taller arcs so they nest instead of overlapping.
    private static float ArcHeight(int span) => 22f + 6f * Math.Min(span, 14);

    private static void DrawArrowHead(Graphics g, Color color, PointF from, PointF tip)
    {
        float dx = tip.X - from.X, dy = tip.Y - from.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f) return;
        dx /= len; dy /= len;

        var back = new PointF(tip.X - dx * 9, tip.Y - dy * 9);
        var left = new PointF(back.X - dy * 4.5f, back.Y + dx * 4.5f);
        var right = new PointF(back.X + dy * 4.5f, back.Y - dx * 4.5f);

        using var brush = new SolidBrush(color);
        g.FillPolygon(brush, new[] { tip, left, right });
    }

    private static void DrawLabel(Graphics g, string text, PointF center)
    {
        var size = g.MeasureString(text, LabelFont);
        var box = new RectangleF(center.X - size.Width / 2, center.Y - size.Height / 2,
                                 size.Width, size.Height);
        g.FillRectangle(Brushes.White, box);           // keeps text readable over lines
        g.DrawString(text, LabelFont, Brushes.Navy, box.Location);
    }
}
