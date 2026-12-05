using System.Drawing.Drawing2D;

namespace YasiruMotorsPOS.UI;

public enum ChartKind { Line, Bar, HorizontalBar, Doughnut }

public sealed class ChartSeries
{
    public string Name;
    public Color Color;
    public List<double> Values = new List<double>();

    public ChartSeries(string name, Color color, IEnumerable<double> values)
    {
        Name = name; Color = color; Values = values.ToList();
    }
}

/// <summary>
/// Lightweight chart control drawn with GDI+ (no external chart library needed).
/// Supports line, vertical bar (grouped), horizontal bar and doughnut charts.
/// </summary>
public class SimpleChart : Control
{
    private ChartKind _kind = ChartKind.Bar;
    private string _title = "";
    private List<string> _labels = new List<string>();
    private List<ChartSeries> _series = new List<ChartSeries>();

    public SimpleChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Theme.Surface;
        Font = Theme.Small;
        MinimumSize = new Size(200, 180);
        Margin = new Padding(6);
    }

    public void SetData(ChartKind kind, string title, IEnumerable<string> labels, params ChartSeries[] series)
    {
        _kind = kind;
        _title = title ?? "";
        _labels = labels.ToList();
        _series = series.ToList();
        Invalidate();
    }

    public static string Compact(double v)
    {
        var a = Math.Abs(v);
        if (a >= 1_000_000) return (v / 1_000_000d).ToString("0.##") + "M";
        if (a >= 1_000) return (v / 1_000d).ToString("0.#") + "K";
        return v.ToString("0.##");
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        using (var tf = Theme.F(10.5f, FontStyle.Bold))
        using (var tb = new SolidBrush(Theme.Text))
            g.DrawString(_title, tf, tb, 12, 10);

        var area = new Rectangle(12, 38, Width - 24, Height - 48);
        if (area.Width < 50 || area.Height < 50) return;

        bool hasData = _series.Count > 0 && _labels.Count > 0 && _series.Any(s => s.Values.Any(v => Math.Abs(v) > 0.0001));
        if (!hasData)
        {
            using var mb = new SolidBrush(Theme.Muted);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("No data for this period", Font, mb, area, sf);
            return;
        }

        if (_series.Count > 1 && _kind != ChartKind.Doughnut)
        {
            DrawLegend(g, ref area);
        }

        switch (_kind)
        {
            case ChartKind.Doughnut: DrawDoughnut(g, area); break;
            case ChartKind.HorizontalBar: DrawHorizontalBars(g, area); break;
            default: DrawAxisChart(g, area); break;
        }
    }

    private void DrawLegend(Graphics g, ref Rectangle area)
    {
        int x = area.Right;
        using var tb = new SolidBrush(Theme.Text);
        for (int i = _series.Count - 1; i >= 0; i--)
        {
            var s = _series[i];
            var w = (int)g.MeasureString(s.Name, Font).Width;
            x -= w + 22;
            using var b = new SolidBrush(s.Color);
            g.FillRectangle(b, x, 14, 10, 10);
            g.DrawString(s.Name, Font, tb, x + 13, 11);
        }
    }

    private static double NiceMax(double max)
    {
        if (max <= 0) return 1;
        var exp = Math.Pow(10, Math.Floor(Math.Log10(max)));
        var f = max / exp;
        double nice = f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10;
        return nice * exp;
    }

    private void DrawAxisChart(Graphics g, Rectangle area)
    {
        double max = _series.SelectMany(s => s.Values).DefaultIfEmpty(0).Max();
        double min = Math.Min(0, _series.SelectMany(s => s.Values).DefaultIfEmpty(0).Min());
        max = NiceMax(max);
        if (min < 0) min = -NiceMax(-min);
        double range = max - min;

        var plot = new Rectangle(area.Left + 48, area.Top + 4, area.Width - 54, area.Height - 30);
        using var gridPen = new Pen(Theme.Border);
        using var textBrush = new SolidBrush(Theme.Muted);
        var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };

        const int ticks = 5;
        for (int i = 0; i <= ticks; i++)
        {
            double v = min + range * i / ticks;
            float y = (float)(plot.Bottom - plot.Height * (v - min) / range);
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            g.DrawString(Compact(v), Font, textBrush, new RectangleF(area.Left, y - 8, 44, 16), right);
        }

        int n = _labels.Count;
        float slot = plot.Width / (float)n;
        float zeroY = (float)(plot.Bottom - plot.Height * (0 - min) / range);

        // x labels (skip some if crowded)
        float maxLabelW = _labels.Max(l => g.MeasureString(l, Font).Width) + 6;
        int step = Math.Max(1, (int)Math.Ceiling(maxLabelW / slot));
        for (int i = 0; i < n; i += step)
        {
            float cx = plot.Left + slot * i + slot / 2;
            g.DrawString(_labels[i], Font, textBrush, new RectangleF(cx - maxLabelW / 2, plot.Bottom + 4, maxLabelW, 16), center);
        }

        if (_kind == ChartKind.Bar)
        {
            int sc = _series.Count;
            float groupW = slot * 0.72f;
            float barW = groupW / sc;
            for (int si = 0; si < sc; si++)
            {
                using var b = new SolidBrush(_series[si].Color);
                for (int i = 0; i < n && i < _series[si].Values.Count; i++)
                {
                    double v = _series[si].Values[i];
                    float x = plot.Left + slot * i + (slot - groupW) / 2 + barW * si;
                    float y = (float)(plot.Bottom - plot.Height * (v - min) / range);
                    float top = Math.Min(y, zeroY), h = Math.Abs(zeroY - y);
                    if (h < 1 && Math.Abs(v) > 0) h = 1;
                    g.FillRectangle(b, x + 1, top, Math.Max(1, barW - 2), h);
                }
            }
        }
        else
        {
            foreach (var s in _series)
            {
                var pts = new List<PointF>();
                for (int i = 0; i < n && i < s.Values.Count; i++)
                {
                    float x = plot.Left + slot * i + slot / 2;
                    float y = (float)(plot.Bottom - plot.Height * (s.Values[i] - min) / range);
                    pts.Add(new PointF(x, y));
                }
                if (pts.Count == 0) continue;
                if (_series.Count == 1 && pts.Count > 1)
                {
                    var fill = new List<PointF>(pts) { new PointF(pts[pts.Count - 1].X, zeroY), new PointF(pts[0].X, zeroY) };
                    using var fb = new SolidBrush(Color.FromArgb(40, s.Color));
                    g.FillPolygon(fb, fill.ToArray());
                }
                using var pen = new Pen(s.Color, 2.2f);
                if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());
                using var dot = new SolidBrush(s.Color);
                if (pts.Count <= 31)
                    foreach (var p in pts) g.FillEllipse(dot, p.X - 3, p.Y - 3, 6, 6);
            }
        }
        using var axis = new Pen(Theme.Muted);
        g.DrawLine(axis, plot.Left, zeroY, plot.Right, zeroY);
    }

    private void DrawHorizontalBars(Graphics g, Rectangle area)
    {
        var s = _series[0];
        int n = Math.Min(_labels.Count, s.Values.Count);
        if (n == 0) return;
        double max = s.Values.Take(n).Max();
        if (max <= 0) max = 1;
        float labelW = Math.Min(area.Width * 0.42f, _labels.Take(n).Max(l => g.MeasureString(l, Font).Width) + 8);
        float rowH = Math.Min(26, area.Height / (float)n);
        float barMax = area.Width - labelW - 50;
        using var tb = new SolidBrush(Theme.Text);
        using var vb = new SolidBrush(Theme.Muted);
        var lf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        for (int i = 0; i < n; i++)
        {
            float y = area.Top + i * rowH;
            g.DrawString(_labels[i], Font, tb, new RectangleF(area.Left, y, labelW - 6, rowH), lf);
            float w = (float)(barMax * s.Values[i] / max);
            using var b = new SolidBrush(Theme.ChartPalette[i % Theme.ChartPalette.Length]);
            g.FillRectangle(b, area.Left + labelW, y + rowH * 0.18f, Math.Max(2, w), rowH * 0.64f);
            g.DrawString(Compact(s.Values[i]), Font, vb, area.Left + labelW + w + 4, y + rowH / 2 - 7);
        }
    }

    private void DrawDoughnut(Graphics g, Rectangle area)
    {
        var s = _series[0];
        int n = Math.Min(_labels.Count, s.Values.Count);
        double total = s.Values.Take(n).Where(v => v > 0).Sum();
        if (total <= 0) return;

        int d = Math.Min(area.Height - 10, (int)(area.Width * 0.5));
        var rect = new Rectangle(area.Left + 6, area.Top + (area.Height - d) / 2, d, d);
        float start = -90;
        for (int i = 0; i < n; i++)
        {
            if (s.Values[i] <= 0) continue;
            float sweep = (float)(360 * s.Values[i] / total);
            using var b = new SolidBrush(Theme.ChartPalette[i % Theme.ChartPalette.Length]);
            g.FillPie(b, rect, start, sweep);
            start += sweep;
        }
        int hole = (int)(d * 0.55);
        using (var bg = new SolidBrush(BackColor))
            g.FillEllipse(bg, rect.Left + (d - hole) / 2, rect.Top + (d - hole) / 2, hole, hole);
        using (var tb = new SolidBrush(Theme.Text))
        using (var bf = Theme.F(9f, FontStyle.Bold))
        {
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(Compact(total), bf, tb, rect, sf);
        }

        // legend
        int lx = rect.Right + 14;
        float rowH = Math.Min(20, area.Height / (float)Math.Max(1, n));
        float ly = area.Top + Math.Max(0, (area.Height - rowH * n) / 2);
        using var lt = new SolidBrush(Theme.Text);
        var lf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center };
        for (int i = 0; i < n; i++)
        {
            using var b = new SolidBrush(Theme.ChartPalette[i % Theme.ChartPalette.Length]);
            g.FillRectangle(b, lx, ly + rowH / 2 - 5, 10, 10);
            var pct = s.Values[i] > 0 ? s.Values[i] * 100 / total : 0;
            g.DrawString($"{_labels[i]}  {pct:0.#}%", Font, lt, new RectangleF(lx + 14, ly, area.Right - lx - 14, rowH), lf);
            ly += rowH;
        }
    }
}

/// <summary>Dashboard summary card.</summary>
public class StatCard : TableLayoutPanel
{
    private readonly Label _value;
    private readonly Label _caption;

    public StatCard(string caption, Color accent)
    {
        BackColor = Theme.Surface;
        Dock = DockStyle.Fill;
        Margin = new Padding(6);
        Padding = new Padding(14, 10, 10, 10);
        ColumnCount = 2;
        RowCount = 2;
        Cursor = Cursors.Hand;
        ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 6));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        RowStyles.Add(new RowStyle(SizeType.Percent, 60));

        var strip = new Panel { BackColor = accent, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 8, 2) };
        Controls.Add(strip, 0, 0);
        SetRowSpan(strip, 2);
        _caption = new Label { Text = caption, Dock = DockStyle.Fill, Font = Theme.Body, ForeColor = Theme.Muted, TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(6, 0, 0, 0) };
        _value = new Label { Text = "-", Dock = DockStyle.Fill, Font = Theme.F(17f, FontStyle.Bold), ForeColor = accent, TextAlign = ContentAlignment.TopLeft, Margin = new Padding(3, 0, 0, 0), AutoEllipsis = true };
        Controls.Add(_caption, 1, 0);
        Controls.Add(_value, 1, 1);
    }

    public void SetValue(string value) => _value.Text = value;

    /// <summary>Wires a click handler on the card and all its children.</summary>
    public void WhenClicked(EventHandler handler)
    {
        Click += handler;
        foreach (Control c in Controls) c.Click += handler;
    }
}
