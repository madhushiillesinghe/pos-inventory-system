namespace YasiruMotorsPOS.Reports;

/// <summary>Save dialogs + export for PDF / Excel / Print, and grid search filtering.</summary>
public static class ExportHelper
{
    public static void Pdf(IWin32Window owner, DataTable t, string title, string subtitle)
    {
        if (!HasRows(t)) return;
        using var d = new SaveFileDialog { Filter = "PDF file (*.pdf)|*.pdf", FileName = ExportFormat.SafeFileName($"{title}_{DateTime.Now:yyyyMMdd_HHmm}.pdf") };
        if (d.ShowDialog(owner) != DialogResult.OK) return;
        if (Ui.Try(() => PdfExporter.Export(t, title, subtitle, d.FileName)) && Ui.Confirm("PDF saved. Open it now?")) Ui.OpenFile(d.FileName);
    }

    public static void Excel(IWin32Window owner, DataTable t, string title, string subtitle)
    {
        if (!HasRows(t)) return;
        using var d = new SaveFileDialog { Filter = "Excel workbook (*.xlsx)|*.xlsx", FileName = ExportFormat.SafeFileName($"{title}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx") };
        if (d.ShowDialog(owner) != DialogResult.OK) return;
        if (Ui.Try(() => ExcelExporter.Export(t, title, subtitle, d.FileName)) && Ui.Confirm("Excel file saved. Open it now?")) Ui.OpenFile(d.FileName);
    }

    public static void Print(DataTable t, string title, string subtitle)
    {
        if (!HasRows(t)) return;
        Ui.Try(() => GridPrinter.Print(t, title, subtitle));
    }

    private static bool HasRows(DataTable t)
    {
        if (t != null && t.Rows.Count > 0) return true;
        Ui.Warn("There is no data to export. Click Preview first or change the filters.");
        return false;
    }

    /// <summary>Builds a DataView RowFilter that searches every column for the text.</summary>
    public static string SearchFilter(DataTable t, string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) return "";
        var sb = new StringBuilder();
        foreach (var ch in text)
        {
            if (ch == '\'') sb.Append("''");
            else if (ch == '*' || ch == '%' || ch == '[' || ch == ']') sb.Append('[').Append(ch).Append(']');
            else sb.Append(ch);
        }
        var v = sb.ToString();
        var parts = t.Columns.Cast<DataColumn>().Select(c =>
            c.DataType == typeof(string)
                ? $"[{c.ColumnName}] LIKE '%{v}%'"
                : $"CONVERT([{c.ColumnName}], 'System.String') LIKE '%{v}%'");
        return string.Join(" OR ", parts);
    }
}

/// <summary>Popup that shows any table with search + PDF / Excel / Print.</summary>
public class GridViewerForm : Form
{
    private readonly DataGridView _grid = Ui.Grid();
    private readonly TextBox _search = Ui.Txt();
    private readonly DataView _view;
    private readonly string _title;

    public GridViewerForm(string title, DataTable table)
    {
        _title = title;
        _view = new DataView(table);
        Ui.StyleForm(this, title, 1100, 650);
        var root = Ui.Root(this, SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent);
        root.Controls.Add(Ui.Header(title, $"{table.Rows.Count} row(s)"), 0, 0);
        _search.Width = 280; _search.Anchor = AnchorStyles.Left;
        root.Controls.Add(Ui.Flow(Ui.Lbl("Search:", Theme.BodyBold), _search,
            Ui.Btn("PDF", Theme.Danger, (s, e) => ExportHelper.Pdf(this, _view.ToTable(), _title, ""), 80, 30),
            Ui.Btn("Excel", Theme.Success, (s, e) => ExportHelper.Excel(this, _view.ToTable(), _title, ""), 80, 30),
            Ui.Btn("Print", Theme.Neutral, (s, e) => ExportHelper.Print(_view.ToTable(), _title, ""), 80, 30)), 0, 1);
        root.Controls.Add(Ui.Card(_grid, false, 0), 0, 2);
        _grid.DataSource = _view;
        _search.TextChanged += (s, e) => Ui.Try(() => _view.RowFilter = ExportHelper.SearchFilter(table, _search.Text));
    }
}
