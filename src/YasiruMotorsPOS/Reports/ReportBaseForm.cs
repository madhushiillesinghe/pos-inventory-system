namespace YasiruMotorsPOS.Reports;

/// <summary>
/// Shared report screen: choose report, date filter, option, search, Preview, PDF, Excel, Print.
/// </summary>
public class ReportBaseForm : Form
{
    private readonly ComboBox _module = Ui.Combo();
    private readonly ComboBox _report = Ui.Combo();
    private readonly Label _optionLabel = Ui.Lbl("", Theme.BodyBold);
    private readonly ComboBox _option = Ui.Combo();
    private readonly ComboBox _range = Ui.Combo();
    private readonly DateTimePicker _from = Ui.Date();
    private readonly DateTimePicker _to = Ui.Date();
    private readonly TextBox _search = Ui.Txt();
    private readonly Label _summary = new Label { AutoSize = true, Font = Theme.BodyBold, ForeColor = Theme.Primary, Margin = new Padding(2, 4, 2, 8), MaximumSize = new Size(1400, 0) };
    private readonly DataGridView _grid = Ui.Grid();
    private readonly bool _showModule;
    private DataView _view;
    private ReportResult _result;
    private ReportDef _ranDef;
    private bool _busy;

    private static readonly string[] Ranges =
        { "Today", "Yesterday", "This Week", "This Month", "Last Month", "This Year", "Last 30 Days", "Last 90 Days", "Last 12 Months", "Last 5 Years", "Custom" };

    public ReportBaseForm(string title, string subtitle, params string[] modules)
    {
        _showModule = modules.Length > 1;
        Ui.StyleForm(this, title, 1200, 760);
        var root = Ui.Root(this, SizeType.AutoSize, SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent);
        root.Controls.Add(Ui.Header(title, subtitle), 0, 0);

        _module.Width = 190; _report.Width = 250; _option.Width = 130; _range.Width = 125; _search.Width = 200;
        foreach (var c in new Control[] { _module, _report, _option, _range, _from, _to, _search }) c.Anchor = AnchorStyles.Left;
        _range.Items.AddRange(Ranges);

        var row1 = Ui.Flow();
        if (_showModule) { row1.Controls.Add(Ui.Lbl("Module", Theme.BodyBold)); row1.Controls.Add(_module); }
        row1.Controls.AddRange(new Control[] { Ui.Lbl("Report", Theme.BodyBold), _report, _optionLabel, _option });
        var row2 = Ui.Flow(Ui.Lbl("Date", Theme.BodyBold), _range, Ui.Lbl("From"), _from, Ui.Lbl("To"), _to,
            Ui.Lbl("Search", Theme.BodyBold), _search,
            Ui.Btn("Preview", Theme.Primary, (s, e) => RunReport(), 95, 30),
            Ui.Btn("PDF", Theme.Danger, (s, e) => ExportHelper.Pdf(this, Current(), ReportTitle, Subtitle), 70, 30),
            Ui.Btn("Excel", Theme.Success, (s, e) => ExportHelper.Excel(this, Current(), ReportTitle, Subtitle), 75, 30),
            Ui.Btn("Print", Theme.Neutral, (s, e) => ExportHelper.Print(Current(), ReportTitle, Subtitle), 70, 30));
        var filters = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, BackColor = Theme.Surface };
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row1.BackColor = row2.BackColor = Theme.Surface;
        filters.Controls.Add(row1);
        filters.Controls.Add(row2);
        root.Controls.Add(Ui.Card(filters), 0, 1);
        root.Controls.Add(_summary, 0, 2);
        root.Controls.Add(Ui.Card(_grid, false, 0), 0, 3);

        _module.Items.AddRange(modules);
        _module.SelectedIndexChanged += (s, e) => LoadReports();
        _report.SelectedIndexChanged += (s, e) => ReportChanged();
        _range.SelectedIndexChanged += (s, e) => RangeChanged();
        _option.SelectedIndexChanged += (s, e) => { if (!_busy) RunReport(); };
        _from.ValueChanged += (s, e) => { if (!_busy) _range.SelectedItem = "Custom"; };
        _to.ValueChanged += (s, e) => { if (!_busy) _range.SelectedItem = "Custom"; };
        _search.TextChanged += (s, e) => ApplySearch();

        Load += (s, e) => { _module.SelectedIndex = 0; };
    }

    private ReportDef Def => _report.SelectedItem as ReportDef;

    private void LoadReports()
    {
        _report.Items.Clear();
        foreach (var r in ReportCatalog.For(_module.SelectedItem as string)) _report.Items.Add(r);
        if (_report.Items.Count > 0) _report.SelectedIndex = 0;
    }

    private void ReportChanged()
    {
        var d = Def;
        if (d == null) return;
        _busy = true;
        try
        {
            var hasOption = d.Options != null && d.Options.Length > 0;
            _optionLabel.Visible = _option.Visible = hasOption;
            _option.Items.Clear();
            if (hasOption)
            {
                _optionLabel.Text = d.OptionLabel;
                _option.Items.AddRange(d.Options);
                _option.SelectedIndex = 0;
            }
            _range.Enabled = _from.Enabled = _to.Enabled = d.UsesDates;
            var (from, to) = ReportCatalog.RangeFor(d.Preset);
            _from.Value = from; _to.Value = to;
            _range.SelectedItem = d.Preset switch
            {
                DatePreset.Today => "Today", DatePreset.ThisWeek => "This Week", DatePreset.ThisMonth => "This Month",
                DatePreset.ThisYear => "This Year", DatePreset.Last30Days => "Last 30 Days", DatePreset.Last90Days => "Last 90 Days",
                DatePreset.Last12Months => "Last 12 Months", DatePreset.Last5Years => "Last 5 Years", _ => "Custom"
            };
        }
        finally { _busy = false; }
        RunReport();
    }

    private void RangeChanged()
    {
        if (_busy) return;
        var t = DateTime.Today;
        DateTime from, to = t;
        switch (_range.SelectedItem as string)
        {
            case "Today": from = t; break;
            case "Yesterday": from = to = t.AddDays(-1); break;
            case "This Week": from = t.AddDays(-(((int)t.DayOfWeek + 6) % 7)); break;
            case "This Month": from = new DateTime(t.Year, t.Month, 1); break;
            case "Last Month": from = new DateTime(t.Year, t.Month, 1).AddMonths(-1); to = new DateTime(t.Year, t.Month, 1).AddDays(-1); break;
            case "This Year": from = new DateTime(t.Year, 1, 1); break;
            case "Last 30 Days": from = t.AddDays(-29); break;
            case "Last 90 Days": from = t.AddDays(-89); break;
            case "Last 12 Months": from = new DateTime(t.Year, t.Month, 1).AddMonths(-11); break;
            case "Last 5 Years": from = new DateTime(t.Year - 4, 1, 1); break;
            default: return; // Custom - keep the pickers
        }
        _busy = true;
        try { _from.Value = from; _to.Value = to; }
        finally { _busy = false; }
        RunReport();
    }

    private void RunReport()
    {
        var d = Def;
        if (d == null || _busy) return;
        if (_from.Value.Date > _to.Value.Date) { Ui.Warn("'From' date must be before 'To' date."); return; }
        Ui.Try(() =>
        {
            _result = d.Run(new ReportArgs { From = _from.Value.Date, To = _to.Value.Date, Option = _option.SelectedItem as string });
            _ranDef = d;
            _view = new DataView(_result.Table);
            _grid.DataSource = _view;
            ApplySearch();
        });
    }

    private void ApplySearch()
    {
        if (_view == null) return;
        Ui.Try(() => _view.RowFilter = ExportHelper.SearchFilter(_result.Table, _search.Text));
        var filtered = _search.Text.Trim().Length > 0 ? $"   •   Showing {_view.Count} of {_result.Table.Rows.Count} rows (search: \"{_search.Text.Trim()}\")" : $"   •   {_view.Count} row(s)";
        _summary.Text = (_result.Summary ?? "") + filtered;
    }

    private DataTable Current() => _view?.ToTable();

    private string ReportTitle => _ranDef?.Name ?? "Report";

    private string Subtitle
    {
        get
        {
            var d = _ranDef;
            if (d == null) return "";
            var s = d.UsesDates ? $"Period: {_from.Value:dd/MM/yyyy} to {_to.Value:dd/MM/yyyy}" : "As at " + DateTime.Now.ToString("dd/MM/yyyy");
            if (d.Options != null && _option.SelectedItem != null) s += $"   |   {d.OptionLabel}: {_option.SelectedItem}";
            if (_search.Text.Trim().Length > 0) s += $"   |   Search: {_search.Text.Trim()}";
            if (!string.IsNullOrEmpty(_result?.Summary)) s += "\n" + _result.Summary.Replace("•", "|");
            return s;
        }
    }
}

// ---- the report screens named in the requirement ----

public class SalesReportForm : ReportBaseForm
{
    public SalesReportForm() : base("Sales Reports", "Daily, weekly, monthly, yearly, date range and payment method-wise sales", ReportCatalog.Sales) { }
}

public class PurchaseReportForm : ReportBaseForm
{
    public PurchaseReportForm() : base("Purchase Reports", "Daily / monthly purchases, supplier-wise, product-wise and purchase returns", ReportCatalog.Purchases) { }
}

public class ProfitReportForm : ReportBaseForm
{
    public ProfitReportForm() : base("Profit Reports", "Daily, monthly, product-wise, category-wise, gross and net profit", ReportCatalog.Profit) { }
}

public class BestSellingProductsForm : ReportBaseForm
{
    public BestSellingProductsForm() : base("Best Selling Products", "Top 10 / Top 20 by quantity sold, revenue or gross profit", ReportCatalog.BestSelling) { }
}

public class SlowMovingProductsForm : ReportBaseForm
{
    public SlowMovingProductsForm() : base("Slow Moving Products", "Parts that are not selling - money locked in stock", ReportCatalog.SlowMoving) { }
}

public class ReportExportForm : ReportBaseForm
{
    public ReportExportForm() : base("Report Export Center", "Pick any report, filter by date, search, preview and export to PDF / Excel or print", ReportCatalog.Modules) { }
}
