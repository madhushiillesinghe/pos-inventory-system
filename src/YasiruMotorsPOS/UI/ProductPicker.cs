namespace YasiruMotorsPOS.UI;

/// <summary>DataGridView that reports the Enter key instead of moving to the next row.</summary>
public class EnterGrid : DataGridView
{
    public event EventHandler EnterPressed;

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if ((keyData & Keys.KeyCode) == Keys.Enter && !IsCurrentCellInEditMode)
        {
            EnterPressed?.Invoke(this, EventArgs.Empty);
            return true;
        }
        return base.ProcessDialogKey(keyData);
    }

    protected override bool ProcessDataGridViewKey(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && !IsCurrentCellInEditMode)
        {
            EnterPressed?.Invoke(this, EventArgs.Empty);
            return true;
        }
        return base.ProcessDataGridViewKey(e);
    }
}

/// <summary>
/// Product search box + results list. Search by Name / Part Number / SKU, optionally filtered by bike model
/// (only compatible parts are shown). Raises ProductChosen with the Product ID.
/// </summary>
public class ProductPicker : TableLayoutPanel
{
    public event Action<string> ProductChosen;

    public readonly TextBox SearchBox = Ui.Txt();
    public readonly EnterGrid Results;
    private readonly RadioButton _all = Radio("All", true), _name = Radio("Name"), _part = Radio("Part No"), _sku = Radio("SKU");
    private readonly ComboBox _model = Ui.Combo();
    private readonly Timer _timer = new Timer { Interval = 300 };
    private readonly bool _showCost;
    private readonly bool _showModel;
    private bool _ready;

    public ProductPicker(bool showModelFilter, bool showCost)
    {
        _showCost = showCost;
        _showModel = showModelFilter;
        Dock = DockStyle.Fill;
        ColumnCount = 1;
        RowCount = 2;
        Margin = new Padding(0);
        BackColor = Theme.Surface;
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        SearchBox.Font = Theme.F(11f);
        SearchBox.Width = 280;
        SearchBox.Anchor = AnchorStyles.Left;
        _model.Width = 200;
        _model.Anchor = AnchorStyles.Left;
        var bar = Ui.Flow(Ui.Lbl("Search:", Theme.BodyBold), SearchBox, _all, _name, _part, _sku);
        if (showModelFilter) { bar.Controls.Add(Ui.Lbl("Bike Model:", Theme.BodyBold)); bar.Controls.Add(_model); }
        bar.BackColor = Theme.Surface;
        Controls.Add(bar, 0, 0);

        Results = Ui.StyleGrid(new EnterGrid());
        Controls.Add(Results, 0, 1);

        SearchBox.TextChanged += (s, e) => { _timer.Stop(); _timer.Start(); };
        _timer.Tick += (s, e) => { _timer.Stop(); Search(); };
        SearchBox.KeyDown += SearchKeyDown;
        foreach (var r in new[] { _all, _name, _part, _sku }) r.CheckedChanged += (s, e) => { if (((RadioButton)s).Checked) Search(); };
        _model.SelectedIndexChanged += (s, e) => { if (_ready) Search(); };
        Results.EnterPressed += (s, e) => ChooseCurrent();
        Results.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ChooseCurrent(); };
    }

    private static RadioButton Radio(string text, bool check = false) =>
        new RadioButton { Text = text, AutoSize = true, Checked = check, Font = Theme.Body, Margin = new Padding(6, 6, 0, 0) };

    /// <summary>Loads the bike model list and the first results. Call after the form is shown.</summary>
    public void Initialize()
    {
        if (_showModel)
        {
            var models = Repo.Models();
            var r = models.NewRow(); r["ModelId"] = -1; r["ModelName"] = "All Models"; models.Rows.InsertAt(r, 0);
            Ui.Bind(_model, models, "ModelId", "ModelName", -1);
        }
        _ready = true;
        Search();
    }

    public string Mode => _name.Checked ? "Name" : _part.Checked ? "PartNumber" : _sku.Checked ? "SKU" : "All";
    public int? ModelId => _model.SelectedValue is int m && m > 0 ? m : (int?)null;

    public void Search()
    {
        if (!_ready) return;
        Ui.Try(() =>
        {
            var dt = Repo.SearchProducts(SearchBox.Text, Mode, ModelId, null, "All", 150);
            dt.Columns.Remove("Min Stock");
            if (!_showCost) dt.Columns.Remove("Cost Price");
            Results.DataSource = dt;
            if (Results.Columns.Contains("Product ID")) Results.Columns["Product ID"].FillWeight = 60;
            if (Results.Columns.Contains("Product Name")) Results.Columns["Product Name"].FillWeight = 200;
            foreach (DataGridViewRow row in Results.Rows)
                if (Conv.Int(row.Cells["Stock"].Value) <= 0) row.DefaultCellStyle.ForeColor = Theme.Danger;
        });
    }

    private void SearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            _timer.Stop();
            // barcode / exact code first
            var exact = Ui.TryGet(() => Repo.FindExact(SearchBox.Text));
            if (!string.IsNullOrEmpty(exact)) { Raise(exact); SearchBox.SelectAll(); return; }
            Search();
            if (Results.Rows.Count == 1) ChooseCurrent();
            else if (Results.Rows.Count > 1) Results.Focus();
        }
        else if (e.KeyCode == Keys.Down && Results.Rows.Count > 0)
        {
            e.SuppressKeyPress = true;
            Results.Focus();
        }
    }

    private void ChooseCurrent()
    {
        if (Results.CurrentRow == null) return;
        var id = Conv.Str(Results.CurrentRow.Cells["Product ID"].Value);
        if (id.Length > 0) Raise(id);
    }

    private void Raise(string id) => ProductChosen?.Invoke(id);

    public void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
