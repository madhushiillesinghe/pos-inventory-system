namespace YasiruMotorsPOS.Forms;

/// <summary>06 - Goods Received Note: receive stock from a supplier, updates stock and prices.</summary>
public class GRNForm : Form
{
    private readonly TextBox _grnNo = Ui.Txt(true);
    private readonly DateTimePicker _date = Ui.Date(true);
    private readonly ComboBox _supplier = Ui.Combo(true);
    private readonly TextBox _supplierInvoice = Ui.Txt(false, 50);
    private readonly ProductPicker _picker = new ProductPicker(true, true);   // true = show "Bike Model" filter

    // selected product details
    private readonly Label _pName = Ui.Lbl("-", Theme.H3);
    private readonly Label _pInfo = Ui.Lbl("Select a product from the list", Theme.Small, Theme.Muted);
    private readonly TextBox _currentStock = Ui.Txt(true);
    private readonly TextBox _qty = Ui.IntBox();
    private readonly TextBox _cost = Ui.MoneyBox();
    private readonly TextBox _selling = Ui.MoneyBox();
    private readonly TextBox _wholesale = Ui.MoneyBox();
    private readonly Label _lineTotal = Ui.Lbl("Line total: 0.00", Theme.BodyBold, Theme.Primary);
    private readonly Button _addItem;
    private string _selectedProductId;
    private DataRow _selectedProduct;
    private readonly ComboBox _model = Ui.Combo();   // models of the selected product (main + compatible)
    private bool _binding;

    private readonly DataGridView _items = Ui.Grid();
    private readonly DataTable _itemTable = new DataTable();

    private readonly Label _totals = Ui.Lbl("", Theme.BodyBold);
    private readonly Label _grandTotal = Ui.Lbl("Rs. 0.00", Theme.F(18f, FontStyle.Bold), Theme.Accent);
    private readonly TextBox _paid = Ui.MoneyBox();
    private readonly Label _balance = Ui.Lbl("Payable: Rs. 0.00", Theme.BodyBold, Theme.Danger);
    private readonly TextBox _remarks = Ui.Txt(false, 250);

    public GRNForm()
    {
        Ui.StyleForm(this, "GRN - Goods Received", 1250, 780);
        // rows: header | GRN info | product search (42%) | selected product + inputs (fixed) | GRN items (58%) | footer
        var root = Ui.RootP(this, 0, 0, 42, 0, 58, 0);
        root.RowStyles[3] = new RowStyle(SizeType.Absolute, 118);   // fixed: details card can no longer grow and push the grid/footer off screen
        root.Controls.Add(Ui.Header("GRN - Goods Received Note", "Receive parts from a supplier. Stock and prices update automatically when the GRN is saved."), 0, 0);

        // --- header info
        var info = new FieldLayout(4, 105);
        info.Add("GRN Number", _grnNo, true);
        info.Add("Date & Time", _date, true);
        info.Add("Supplier", Ui.WithButton(_supplier, Ui.SmallPlus((s, e) => AddSupplier())), true);
        info.Add("Supplier Inv. No", _supplierInvoice);
        root.Controls.Add(Ui.Card(info), 0, 1);

        // --- product search
        root.Controls.Add(Ui.Card(_picker, false, 8), 0, 2);

        // --- selected product (details auto-fill) + quantity / prices in one row
        _addItem = Ui.Btn("Add to GRN", Theme.Success, (s, e) => AddItem(), 120, 30);
        var clearItem = Ui.Btn("Clear", Theme.Neutral, (s, e) => ClearItemInputs(), 70, 30);
        _model.Width = 150; _model.Anchor = AnchorStyles.Left;
        _currentStock.Width = 70; _qty.Width = 70; _cost.Width = 95; _selling.Width = 95; _wholesale.Width = 95;
        foreach (var c in new Control[] { _currentStock, _qty, _cost, _selling, _wholesale }) c.Anchor = AnchorStyles.Left;
        var inputs = Ui.Flow(
            Ui.Lbl("Current Stock", Theme.BodyBold), _currentStock,
            Ui.Lbl("Model *", Theme.BodyBold), _model,
            Ui.Lbl("Qty *", Theme.BodyBold), _qty,
            Ui.Lbl("Cost *", Theme.BodyBold), _cost,
            Ui.Lbl("Selling *", Theme.BodyBold), _selling,
            Ui.Lbl("Wholesale *", Theme.BodyBold), _wholesale,
            _lineTotal, _addItem, clearItem);
        inputs.WrapContents = false;
        inputs.BackColor = Theme.Surface;
        var product = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = false, ColumnCount = 1, BackColor = Theme.Surface };
        product.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _pInfo.MaximumSize = new Size(1200, 0);
        product.Controls.Add(Ui.Flow(_pName, _pInfo));
        product.Controls.Add(inputs);
        root.Controls.Add(Ui.Card(product, false, 8), 0, 3);

        // --- items
        _itemTable.Columns.Add("Product ID", typeof(string));
        _itemTable.Columns.Add("SKU", typeof(string));
        _itemTable.Columns.Add("Product Name", typeof(string));
        _itemTable.Columns.Add("Model", typeof(string));
        _itemTable.Columns.Add("Model Id", typeof(int));
        _itemTable.Columns.Add("Current Stock", typeof(int));
        _itemTable.Columns.Add("Qty", typeof(int));
        _itemTable.Columns.Add("Cost Price", typeof(decimal));
        _itemTable.Columns.Add("Selling Price", typeof(decimal));
        _itemTable.Columns.Add("Wholesale Price", typeof(decimal));
        _itemTable.Columns.Add("Line Total", typeof(decimal));
        _items.DataSource = _itemTable;
        _items.DataBindingComplete += (s, e) =>
        {
            if (_items.Columns.Contains("Model Id")) _items.Columns["Model Id"].Visible = false;
        };
        root.Controls.Add(Ui.Card(_items, false, 0), 0, 4);

        // --- footer (one row)
        _paid.Width = 110; _paid.Anchor = AnchorStyles.Left;
        _remarks.Width = 220; _remarks.Anchor = AnchorStyles.Left;
        _grandTotal.Font = Theme.F(15f, FontStyle.Bold);
        _grandTotal.Margin = new Padding(12, 2, 6, 0);
        var summary = Ui.Flow(
            Ui.Lbl("Paid Now", Theme.BodyBold), _paid, Ui.Lbl("Remarks", Theme.BodyBold), _remarks,
            Ui.Lbl("GRN Total:", Theme.BodyBold), _grandTotal, _totals, _balance);
        summary.WrapContents = false;
        summary.BackColor = Theme.Surface;
        var actionsLeft = Ui.Flow(
            Ui.Btn("Remove Item", Theme.Danger, (s, e) => RemoveItem(), 115),
            Ui.Btn("New GRN", Theme.Neutral, (s, e) => NewGrn(true), 95),
            Ui.Btn("GRN History", Theme.Teal, (s, e) => History(), 110));
        actionsLeft.WrapContents = false;
        actionsLeft.BackColor = Theme.Surface;
        var saveBtn = Ui.Btn("Save GRN", Theme.Primary, (s, e) => SaveGrn(), 150, 36);
        saveBtn.Anchor = AnchorStyles.Right;
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 2, BackColor = Theme.Surface };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(summary, 0, 0);
        footer.SetColumnSpan(summary, 2);
        footer.Controls.Add(actionsLeft, 0, 1);
        footer.Controls.Add(saveBtn, 1, 1);
        root.Controls.Add(Ui.Card(footer, true, 8), 0, 5);

        _picker.ProductChosen += id => SelectProduct(id, _picker.ModelId);
        _model.SelectedIndexChanged += (s, e) => { if (!_binding && _selectedProduct != null) FillLine(); };
        _items.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) EditItem(e.RowIndex); };
        foreach (var t in new[] { _qty, _cost }) t.TextChanged += (s, e) => ShowLineTotal();
        _paid.TextChanged += (s, e) => UpdateTotals();
        foreach (var t in new[] { _qty, _cost, _selling, _wholesale })
            t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddItem(); } };

        Load += (s, e) => Ui.Try(() =>
        {
            Ui.Bind(_supplier, Repo.Suppliers(), "SupplierId", "Display");
            _picker.Initialize();
            NewGrn(false);
        });
    }

    private void AddSupplier()
    {
        using var f = new SupplierManagementForm { StartPosition = FormStartPosition.CenterParent };
        f.ShowDialog(this);
        var current = _supplier.SelectedValue;
        Ui.Try(() => Ui.Bind(_supplier, Repo.Suppliers(), "SupplierId", "Display", current));
    }

    private void NewGrn(bool confirm)
    {
        if (confirm && _itemTable.Rows.Count > 0 && !Ui.Confirm("Discard the current GRN items?")) return;
        Ui.Try(() => _grnNo.Text = IdGenerator.Grn());
        _date.Value = DateTime.Now;
        _supplierInvoice.Clear();
        _remarks.Clear();
        _paid.Text = "0";
        _itemTable.Rows.Clear();
        ClearItemInputs();
        UpdateTotals();
        _picker.FocusSearch();
    }

    private void SelectProduct(string productId, int? preferredModelId = null)
    {
        Ui.Try(() =>
        {
            var r = Repo.Product(productId) ?? throw new BusinessException("Product not found.");
            _selectedProductId = productId;
            _selectedProduct = r;
            _pName.Text = Conv.Str(r["ProductName"]);
            _pInfo.Text = $"SKU: {r["SKU"]}  |  Part No: {r["PartNumber"]}  |  Brand: {r["BrandName"]}  |  Model: {r["ModelName"]}  |  " +
                          $"Category: {r["CategoryName"]}  |  Rack: {r["RackNumber"]}  |  " +
                          $"Current prices - Cost {Ui.Money(Conv.Dec(r["CostPrice"]))} / Sell {Ui.Money(Conv.Dec(r["SellingPrice"]))} / Wholesale {Ui.Money(Conv.Dec(r["WholesalePrice"]))}";
            _currentStock.Text = Conv.Int(r["CurrentStock"]).ToString();

            // models this part fits: its main model + every compatible model
            var models = Db.Query(@"SELECT m.ModelId, m.ModelName FROM BikeModels m
                                    WHERE m.ModelId = @m OR m.ModelId IN (SELECT ModelId FROM ProductCompatibleModels WHERE ProductId = @p)
                                    ORDER BY m.ModelName", ("@m", r["ModelId"]), ("@p", productId));
            _binding = true;
            try
            {
                Ui.Bind(_model, models, "ModelId", "ModelName");
                var pick = preferredModelId ?? Conv.Int(r["ModelId"]);
                if (models.Rows.Cast<DataRow>().Any(x => Conv.Int(x["ModelId"]) == pick)) _model.SelectedValue = pick;
                else if (models.Rows.Count > 0) _model.SelectedIndex = 0;
            }
            finally { _binding = false; }
            FillLine();
        });
    }

    /// <summary>Fills qty / prices for the selected product + selected model (existing GRN line or product defaults).</summary>
    private void FillLine()
    {
        var r = _selectedProduct;
        if (r == null) return;
        var modelId = _model.SelectedValue == null ? 0 : Conv.Int(_model.SelectedValue);
        var existing = FindRow(_selectedProductId, modelId);
        if (existing != null)
        {
            _qty.Text = Conv.Int(existing["Qty"]).ToString();
            _cost.Text = Conv.Dec(existing["Cost Price"]).ToString("0.00", CultureInfo.InvariantCulture);
            _selling.Text = Conv.Dec(existing["Selling Price"]).ToString("0.00", CultureInfo.InvariantCulture);
            _wholesale.Text = Conv.Dec(existing["Wholesale Price"]).ToString("0.00", CultureInfo.InvariantCulture);
            _addItem.Text = "Update Item";
        }
        else
        {
            _qty.Text = "1";
            _cost.Text = Conv.Dec(r["CostPrice"]).ToString("0.00", CultureInfo.InvariantCulture);
            _selling.Text = Conv.Dec(r["SellingPrice"]).ToString("0.00", CultureInfo.InvariantCulture);
            _wholesale.Text = Conv.Dec(r["WholesalePrice"]).ToString("0.00", CultureInfo.InvariantCulture);
            _addItem.Text = "Add to GRN";
        }
        _qty.Focus();
        _qty.SelectAll();
    }

    private DataRow FindRow(string productId, int modelId) =>
        _itemTable.Rows.Cast<DataRow>().FirstOrDefault(x => Conv.Str(x["Product ID"]) == productId && Conv.Int(x["Model Id"]) == modelId);

    private void EditItem(int rowIndex)
    {
        var id = Conv.Str(_items.Rows[rowIndex].Cells["Product ID"].Value);
        var mid = Conv.Int(_items.Rows[rowIndex].Cells["Model Id"].Value);
        if (id.Length > 0) SelectProduct(id, mid);
    }

    private void ShowLineTotal() =>
        _lineTotal.Text = "Line total: " + Ui.Money(Conv.Int(_qty.Text) * Validators.Money(_cost.Text));

    private void ClearItemInputs()
    {
        _selectedProductId = null;
        _selectedProduct = null;
        _binding = true; _model.DataSource = null; _binding = false;
        _pName.Text = "-";
        _pInfo.Text = "Select a product from the list above (type to search, Enter to select). Details fill automatically.";
        _currentStock.Clear();
        _qty.Clear(); _cost.Clear(); _selling.Clear(); _wholesale.Clear();
        _addItem.Text = "Add to GRN";
        ShowLineTotal();
    }

    private void AddItem()
    {
        var v = new ValidationList();
        if (_selectedProductId == null) v.Add(_picker.SearchBox, "Select a product first.");
        var qty = Conv.Int(_qty.Text);
        if (qty <= 0) v.Add(_qty, "Quantity must be greater than zero.");
        if (_model.SelectedValue == null) v.Add(_model, "Please select the bike model for this item.");
        v.Required(_cost, "Cost Price");
        v.Required(_selling, "Selling Price");
        v.Required(_wholesale, "Wholesale Price");
        if (!v.Ok) return;
        var cost = Validators.Money(_cost.Text);
        var sell = Validators.Money(_selling.Text);
        var whole = Validators.Money(_wholesale.Text);
        if (sell < cost && !Ui.Confirm("Selling price is lower than cost price. Continue?")) return;

        var modelId = Conv.Int(_model.SelectedValue);
        var modelName = _model.Text;
        var row = FindRow(_selectedProductId, modelId);
        if (row == null)
        {
            row = _itemTable.NewRow();
            _itemTable.Rows.Add(row);
        }
        var p = Repo.Product(_selectedProductId);
        row["Product ID"] = _selectedProductId;
        row["SKU"] = Conv.Str(p["SKU"]);
        row["Product Name"] = Conv.Str(p["ProductName"]);
        row["Model"] = modelName;
        row["Model Id"] = modelId;
        row["Current Stock"] = Conv.Int(p["CurrentStock"]);
        row["Qty"] = qty;
        row["Cost Price"] = cost;
        row["Selling Price"] = sell;
        row["Wholesale Price"] = whole;
        row["Line Total"] = qty * cost;
        ClearItemInputs();
        UpdateTotals();
        _picker.FocusSearch();
    }

    private void RemoveItem()
    {
        if (_items.CurrentRow == null) { Ui.Warn("Select an item to remove."); return; }
        var id = Conv.Str(_items.CurrentRow.Cells["Product ID"].Value);
        var row = FindRow(id, Conv.Int(_items.CurrentRow.Cells["Model Id"].Value));
        if (row != null) _itemTable.Rows.Remove(row);
        UpdateTotals();
    }

    private decimal Total => _itemTable.Rows.Cast<DataRow>().Sum(r => Conv.Dec(r["Line Total"]));

    private void UpdateTotals()
    {
        var total = Total;
        var qty = _itemTable.Rows.Cast<DataRow>().Sum(r => Conv.Int(r["Qty"]));
        _grandTotal.Text = "Rs. " + Ui.Money(total);
        _totals.Text = $"{_itemTable.Rows.Count} item(s), {qty} unit(s)";
        var payable = total - Validators.Money(_paid.Text);
        _balance.Text = "Payable to supplier: Rs. " + Ui.Money(payable);
        _balance.ForeColor = payable > 0 ? Theme.Danger : Theme.Success;
    }

    private void SaveGrn()
    {
        var v = new ValidationList();
        v.RequiredSelection(_supplier, "Supplier");
        if (_itemTable.Rows.Count == 0) v.Add(_picker.SearchBox, "Add at least one product.");
        var total = Total;
        var paid = Validators.Money(_paid.Text);
        if (paid > total) v.Add(_paid, "Paid amount cannot be more than the GRN total.");
        if (!v.Ok) return;
        if (!Ui.Confirm($"Save GRN for Rs. {Ui.Money(total)}?\nStock and product prices will be updated.")) return;

        string grnNo = null;
        var ok = Ui.Try(() =>
        {
            grnNo = Db.Transaction(tx =>
            {
                var no = IdGenerator.Grn(tx);
                tx.Execute(@"INSERT INTO GRN (GRNNumber, GRNDate, SupplierId, SupplierInvoiceNo, TotalAmount, PaidAmount, Remarks, UserId)
                             VALUES (@g, @d, @s, @si, @t, @p, @r, @u)",
                    ("@g", no), ("@d", _date.Value), ("@s", _supplier.SelectedValue), ("@si", Conv.DbNullIfEmpty(_supplierInvoice.Text)),
                    ("@t", total), ("@p", paid), ("@r", Conv.DbNullIfEmpty(_remarks.Text)), ("@u", Session.User.UserId));
                foreach (DataRow r in _itemTable.Rows)
                {
                    var pid = Conv.Str(r["Product ID"]);
                    var qty = Conv.Int(r["Qty"]);
                    var before = tx.Int("SELECT CurrentStock FROM Products WITH (UPDLOCK) WHERE ProductId = @p", ("@p", pid));
                    tx.Execute(@"INSERT INTO GRNItems (GRNNumber, ProductId, ModelId, StockBefore, Quantity, CostPrice, SellingPrice, WholesalePrice, LineTotal)
                                 VALUES (@g, @p, @m, @b, @q, @c, @s, @w, @lt)",
                        ("@g", no), ("@p", pid), ("@m", Conv.Int(r["Model Id"])), ("@b", before), ("@q", qty), ("@c", Conv.Dec(r["Cost Price"])),
                        ("@s", Conv.Dec(r["Selling Price"])), ("@w", Conv.Dec(r["Wholesale Price"])), ("@lt", Conv.Dec(r["Line Total"])));
                    tx.Execute(@"UPDATE Products SET CurrentStock = CurrentStock + @q, CostPrice = @c, SellingPrice = @s,
                                 WholesalePrice = @w, UpdatedAt = GETDATE() WHERE ProductId = @p",
                        ("@p", pid), ("@q", qty), ("@c", Conv.Dec(r["Cost Price"])), ("@s", Conv.Dec(r["Selling Price"])), ("@w", Conv.Dec(r["Wholesale Price"])));
                    Repo.LogStock(tx, pid, "GRN", qty, no);
                }
                return no;
            });
        });
        if (!ok) return;
        Ui.Info($"GRN {grnNo} saved successfully.");
        NewGrn(false);
        _picker.Search();
    }

    private void History()
    {
        var dt = Ui.TryGet(() => Db.Query(@"
            SELECT TOP 1000 g.GRNDate AS [Date], g.GRNNumber AS [GRN No], s.SupplierName AS Supplier, g.SupplierInvoiceNo AS [Supplier Inv],
                   p.SKU, p.ProductName AS Product, bm.ModelName AS Model, gi.StockBefore AS [Stock Before], gi.Quantity AS Qty, gi.CostPrice AS Cost,
                   gi.LineTotal AS [Line Total], g.TotalAmount AS [GRN Total], g.PaidAmount AS [Paid]
            FROM GRN g JOIN Suppliers s ON s.SupplierId = g.SupplierId
            JOIN GRNItems gi ON gi.GRNNumber = g.GRNNumber JOIN Products p ON p.ProductId = gi.ProductId
            LEFT JOIN BikeModels bm ON bm.ModelId = gi.ModelId
            ORDER BY g.GRNDate DESC, g.GRNNumber DESC"));
        if (dt == null) return;
        using var f = new GridViewerForm("GRN History", dt);
        f.ShowDialog(this);
    }
}
