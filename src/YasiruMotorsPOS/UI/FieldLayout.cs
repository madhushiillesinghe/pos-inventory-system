namespace YasiruMotorsPOS.UI;

/// <summary>
/// Grid of "Label | Control" pairs. columns = number of pairs per row.
/// Required fields get a red asterisk.
/// </summary>
public class FieldLayout : TableLayoutPanel
{
    private readonly int _pairs;
    private int _slot;

    public FieldLayout(int pairs = 2, int labelWidth = 130)
    {
        _pairs = pairs;
        ColumnCount = pairs * 2;
        Dock = DockStyle.Fill;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Theme.Surface;
        for (int i = 0; i < pairs; i++)
        {
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, labelWidth));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / pairs));
        }
    }

    public T Add<T>(string label, T control, bool required = false, int span = 1) where T : Control
    {
        span = Math.Max(1, Math.Min(span, _pairs));
        if ((_slot % _pairs) + span > _pairs) _slot += _pairs - (_slot % _pairs); // wrap to next row
        int row = _slot / _pairs, col = (_slot % _pairs) * 2;
        if (RowCount <= row) RowCount = row + 1;

        var lbl = new Label
        {
            Text = label + (required ? " *" : ""),
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Theme.Body,
            ForeColor = required ? Color.FromArgb(153, 27, 27) : Theme.Text,
            Margin = new Padding(3, 3, 3, 3),
            Height = 28,
            UseMnemonic = false
        };
        Controls.Add(lbl, col, row);
        if (control.Dock == DockStyle.None) control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(control, col + 1, row);
        if (span > 1) SetColumnSpan(control, span * 2 - 1);
        _slot += span;
        return control;
    }

    /// <summary>Skips to the start of the next row.</summary>
    public void NewRow()
    {
        if (_slot % _pairs != 0) _slot += _pairs - (_slot % _pairs);
    }
}
