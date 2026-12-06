using System.Text;

namespace NfaDemo;

// ─────────────────────────────────────────────────────────────
// PART 5 – THE WINDOW
// Pure UI: build the controls, call the NFA, show the results.
// No automata logic lives here.
//
//   Left : text trace of the active states, step by step
//   Right: tab 1 = NFA diagram (with a step slider)
//          tab 2 = every way to group the operations
// ─────────────────────────────────────────────────────────────
public sealed class MainForm : Form
{
    private readonly Nfa _nfa;
    private readonly NfaSimulator _simulator;
    private SimulationResult? _lastResult;

    private readonly TextBox _input = new();
    private readonly Label _verdict = new();
    private readonly TextBox _trace = new();
    private readonly TextBox _orders = new();

    private readonly NfaDiagram _diagram;
    private readonly TrackBar _stepSlider = new();
    private readonly Label _stepLabel = new();

    public MainForm()
    {
        // Build the machine once, reuse it for every keystroke.
        _nfa = new NfaBuilder().BuildArithmeticExpression();
        _simulator = new NfaSimulator(_nfa);
        _diagram = new NfaDiagram(_nfa);

        BuildLayout();

        _input.Text = "3 + 4 * 2 - 6 / 3";   // starter example
        Evaluate();
    }

    // ── Layout ─────────────────────────────────────────────────

    private void BuildLayout()
    {
        Text = "NFA – Arithmetic Expression Recognizer";
        Size = new Size(1400, 800);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);

        // Top bar: label + input box
        var prompt = new Label
        {
            Text = "Expression:",
            AutoSize = true,
            Dock = DockStyle.Left,
            Padding = new Padding(0, 8, 8, 0)
        };
        _input.Dock = DockStyle.Fill;
        _input.Font = new Font("Consolas", 14);
        _input.TextChanged += (_, _) => Evaluate();   // live feedback

        var inputRow = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(10, 6, 10, 0) };
        inputRow.Controls.Add(_input);
        inputRow.Controls.Add(prompt);

        // Verdict banner
        _verdict.Dock = DockStyle.Top;
        _verdict.Height = 44;
        _verdict.Font = new Font("Segoe UI", 14, FontStyle.Bold);
        _verdict.TextAlign = ContentAlignment.MiddleCenter;

        // Left: step-by-step trace
        StyleOutput(_trace);
        var traceGroup = new GroupBox { Text = "Step-by-step: which states are active?", Dock = DockStyle.Fill };
        traceGroup.Controls.Add(_trace);

        // Right: tabs
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildDiagramTab());
        tabs.TabPages.Add(BuildOrdersTab());

        var split = new SplitContainer { Dock = DockStyle.Fill };
        split.Panel1.Controls.Add(traceGroup);
        split.Panel2.Controls.Add(tabs);
        Load += (_, _) => split.SplitterDistance = 440;   // needs the real window size first

        // Order matters for docking: Fill first, then Top controls.
        Controls.Add(split);
        Controls.Add(_verdict);
        Controls.Add(inputRow);
    }

    private TabPage BuildDiagramTab()
    {
        _diagram.Dock = DockStyle.Fill;

        // Step slider: scrub through the input one character at a time.
        _stepSlider.Dock = DockStyle.Top;
        _stepSlider.Height = 40;
        _stepSlider.TickStyle = TickStyle.BottomRight;
        _stepSlider.ValueChanged += (_, _) => ShowStep();

        _stepLabel.Dock = DockStyle.Top;
        _stepLabel.Height = 28;
        _stepLabel.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _stepLabel.TextAlign = ContentAlignment.MiddleLeft;

        var legend = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9),
            ForeColor = Color.DimGray,
            Text = "Gold = active state  |  Solid blue arrow = consumes the labelled character  |  " +
                   "Dashed grey arrow = ε (free move)  |  Double circle = accept  |  " +
                   "Ctrl + mouse wheel = zoom"
        };

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 110 };
        bottom.Controls.Add(legend);        // Fill first...
        bottom.Controls.Add(_stepSlider);   // ...then the Top controls
        bottom.Controls.Add(_stepLabel);

        var page = new TabPage("NFA diagram");
        page.Controls.Add(_diagram);        // Fill first
        page.Controls.Add(bottom);
        return page;
    }

    private TabPage BuildOrdersTab()
    {
        StyleOutput(_orders);
        var page = new TabPage("Orders of operations");
        page.Controls.Add(_orders);
        return page;
    }

    private static void StyleOutput(TextBox box)
    {
        box.Multiline = true;
        box.ReadOnly = true;
        box.ScrollBars = ScrollBars.Both;
        box.WordWrap = false;
        box.Dock = DockStyle.Fill;
        box.Font = new Font("Consolas", 10);
        box.BackColor = Color.White;
    }

    // ── Reacting to the input ──────────────────────────────────

    private void Evaluate()
    {
        var result = _simulator.Run(_input.Text);
        _lastResult = result;

        ShowVerdict(result);
        _trace.Text = DescribeTrace(result);
        _orders.Text = result.Accepted
            ? DescribeOrders(_input.Text)
            : "Enter a valid expression to see how its operations can be grouped.";

        // Slider: one notch per step, parked on the last one.
        _stepSlider.Maximum = result.Steps.Count - 1;
        _stepSlider.Value = _stepSlider.Maximum;
        ShowStep();
    }

    /// <summary>Light up the states that were active at the chosen step.</summary>
    private void ShowStep()
    {
        if (_lastResult is null) return;

        int i = Math.Clamp(_stepSlider.Value, 0, _lastResult.Steps.Count - 1);
        var step = _lastResult.Steps[i];

        _diagram.ShowActive(step.Active);
        _stepLabel.Text =
            $"Step {i} of {_lastResult.Steps.Count - 1}: {step.Description}   →   {step.Active.Count} active state(s)";
    }

    private void ShowVerdict(SimulationResult result)
    {
        if (result.Accepted)
        {
            _verdict.Text = "✔ ACCEPTED – valid arithmetic expression";
            _verdict.BackColor = Color.FromArgb(200, 240, 200);
            _verdict.ForeColor = Color.DarkGreen;
        }
        else if (result.FailedAtIndex >= 0)
        {
            _verdict.Text = $"✘ REJECTED – every path died at character {result.FailedAtIndex + 1}";
            _verdict.BackColor = Color.FromArgb(250, 210, 210);
            _verdict.ForeColor = Color.DarkRed;
        }
        else
        {
            _verdict.Text = "✘ REJECTED – input ended too early (accept state not reached)";
            _verdict.BackColor = Color.FromArgb(250, 235, 200);
            _verdict.ForeColor = Color.SaddleBrown;
        }
    }

    // ── Text builders ──────────────────────────────────────────

    private static string DescribeTrace(SimulationResult result)
    {
        var sb = new StringBuilder();
        int n = 0;
        foreach (var step in result.Steps)
        {
            string states = step.Active.Count == 0
                ? "∅  (no path left)"
                : "{ " + string.Join(", ", step.Active) + " }";

            sb.AppendLine($"{n++,2}. {step.Description}");
            sb.AppendLine($"    {step.Active.Count} state(s) active: {states}");
        }
        return sb.ToString();
    }

    private static string DescribeOrders(string input)
    {
        var (nums, ops) = OrderOfOperations.Tokenize(input);
        var sb = new StringBuilder();

        double standard = OrderOfOperations.WithPrecedence(nums, ops);
        sb.AppendLine($"Normal precedence (* and / first):  {OrderOfOperations.Format(standard)}");
        sb.AppendLine();

        if (ops.Count > OrderOfOperations.MaxOperators)
        {
            sb.AppendLine($"{ops.Count} operators – too many to list every grouping");
            sb.AppendLine($"(limit is {OrderOfOperations.MaxOperators}).");
            return sb.ToString();
        }

        var groupings = OrderOfOperations.AllGroupings(nums, ops);
        int distinct = groupings.Select(g => g.Value).Distinct().Count();

        sb.AppendLine($"The NFA accepts this one string, but it can be read");
        sb.AppendLine($"{groupings.Count} different ways → {distinct} different answer(s):");
        sb.AppendLine();
        foreach (var g in groupings)
            sb.AppendLine($"  {g.Text,-35} = {OrderOfOperations.Format(g.Value)}");

        return sb.ToString();
    }
}
