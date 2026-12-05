namespace YasiruMotorsPOS.Forms;

/// <summary>Quick stock lookup: name / part number / SKU, bike model, category, low / out of stock.</summary>
public class StockSearchForm : Form
{
    private readonly TextBox _search = Ui.Txt();
    private readonly ComboBox _mode = Ui.Combo();
    private readonly ComboBox _model = Ui.Combo();
    private readonly ComboBox _category = Ui.Combo();
    private readonly ComboBox _stock = Ui.Combo();
    private readonly DataGridView _grid = Ui.Grid();
    private readonly Label _summary = Ui.Lbl("", Theme.BodyBold, Theme.Muted);
    private readonly Timer _timer = new Timer { Interval = 350 };

    public StockSearchForm(string stockFilter = "All")
    {
        Ui.StyleForm(this, "Stock Search", 1150, 720);
        var root = Ui.Root(this, SizeType.AutoSize, SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent);
        root.Controls.Add(Ui.Header("Stock Search", "Find parts by name, part number, SKU or bike model. Red = out of stock, yellow = low stock."), 0, 0);

        _mode.Items.AddRange(new object[] { "All", "Name", "PartNumber", "SKU" });
        _mode.SelectedIndex = 0;
        _stock.Items.AddRange(new object[] { "All", "Low", "Out" });
        _stock.SelectedItem = stockFilter;
        _search.Width = 300; _search.Anchor = AnchorStyles.Left;
        _mode.Width = 110; _model.Width = 200; _category.Width = 170; _stock.Width = 80;
        foreach (var c in new Control[] { _mode, _model, _category, _stock }) c.Anchor = AnchorStyles.Left;

        var bar = Ui.Flow(Ui.Lbl("Search:", Theme.BodyBold), _search, Ui.Lbl("By"), _mode, Ui.Lbl("Bike Model"), _model,
            Ui.Lbl("Category"), _category, Ui.Lbl("Stock"), _stock,
            Ui.Btn("Search", Theme.Primary, (s, e) => Search(), 90, 30),
            Ui.Btn("Details", Theme.Teal, (s, e) => Details(), 90, 30));
        root.Controls.Add(Ui.Card(bar), 0, 1);
        root.Controls.Add(_summary, 0, 2);
        root.Controls.Add(Ui.Card(_grid, false, 0), 0, 3);

        _search.TextChanged += (s, e) => { _timer.Stop(); _timer.Start(); };
        _timer.Tick += (s, e) => { _timer.Stop(); Search(); };
        _search.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(); } };
        _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Details(); };
        Load += (s, e) => Ui.Try(() =>
        {
            var models = Repo.Models();
            var r = models.NewRow(); r["ModelId"] = -1; r["ModelName"] = "All Models"; models.Rows.InsertAt(r, 0);
            Ui.Bind(_model, models, "ModelId", "ModelName", -1);
            var cats = Repo.Categories();
            var c = cats.NewRow(); c["CategoryId"] = -1; c["CategoryName"] = "All Categories"; cats.Rows.InsertAt(c, 0);
            Ui.Bind(_category, cats, "CategoryId", "CategoryName", -1);
            _mode.SelectedIndexChanged += (s2, e2) => Search();
            _model.SelectedIndexChanged += (s2, e2) => Search();
            _category.SelectedIndexChanged += (s2, e2) => Search();
            _stock.SelectedIndexChanged += (s2, e2) => Search();
            Search();
        });
    }

    private void Search()
    {
        Ui.Try(() =>
        {
            int? model = _model.SelectedValue is int m && m > 0 ? m : (int?)null;
            int? cat = _category.SelectedValue is int c && c > 0 ? c : (int?)null;
            var dt = Repo.SearchProducts(_search.Text, _mode.Text, model, cat, _stock.Text, 3000);
            if (!Session.IsAdmin) dt.Columns.Remove("Cost Price");
            _grid.DataSource = dt;
            foreach (DataGridViewRow row in _grid.Rows)
            {
                var stock = Conv.Int(row.Cells["Stock"].Value);
                var min = Conv.Int(row.Cells["Min Stock"].Value);
                if (stock <= 0) row.DefaultCellStyle.BackColor = Theme.OutStockBack;
                else if (stock <= min) row.DefaultCellStyle.BackColor = Theme.LowStockBack;
            }
            var qty = dt.Rows.Cast<DataRow>().Sum(r => Conv.Int(r["Stock"]));
            var text = $"{dt.Rows.Count} item(s)   •   Total quantity: {qty:N0}";
            if (Session.IsAdmin)
                text += $"   •   Stock value (cost): Rs. {Ui.Money(dt.Rows.Cast<DataRow>().Sum(r => Conv.Int(r["Stock"]) * Conv.Dec(r["Cost Price"])))}";
            _summary.Text = text;
        });
    }

    private void Details()
    {
        var id = Ui.SelectedValue(_grid, "Product ID");
        if (string.IsNullOrEmpty(id)) return;
        using var f = new ProductDetailsForm(id);
        f.ShowDialog(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
