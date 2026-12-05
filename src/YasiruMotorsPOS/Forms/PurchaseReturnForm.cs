namespace YasiruMotorsPOS.Forms;

/// <summary>Return damaged / wrong parts to a supplier. Reduces stock and the supplier payable.</summary>
public class PurchaseReturnForm : Form
{
    private readonly TextBox _returnNo = Ui.Txt(true);
    private readonly DateTimePicker _date = Ui.Date(true);
    private readonly ComboBox _supplier = Ui.Combo(true);
    private readonly ComboBox _grn = Ui.Combo();
    private readonly TextBox _reason = Ui.Txt(false, 250);
    private readonly ProductPicker _picker = new ProductPicker(false, true);
    private readonly Label _pName = Ui.Lbl("-", Theme.H3);
    private readonly TextBox _stock = Ui.Txt(true);
    private readonly TextBox _qty = Ui.IntBox();
    private readonly TextBox _cost = Ui.MoneyBox();
    private readonly DataGridView _items = Ui.Grid();
    private readonly DataTable _table = new DataTable();
    private readonly Label _total = Ui.Lbl("Rs. 0.00", Theme.F(18f, FontStyle.Bold), Theme.Accent);
    private string _productId;

    public PurchaseReturnForm()
    {
        Ui.StyleForm(this, "Purchase Returns", 1200, 760);
        var root = Ui.RootP(this, 0, 0, 45, 0, 55, 0);
        root.Controls.Add(Ui.Header("Purchase Returns", "Send parts back to the supplier. Stock is reduced and the amount is deducted from the supplier payable."), 0, 0);

        var info = new FieldLayout(3, 100);
        info.Add("Return No", _returnNo, true);
        info.Add("Date", _date, true);
        info.Add("Supplier", _supplier, true);
        info.Add("GRN Ref", _grn);
        info.Add("Reason", _reason, false, 2);
        root.Controls.Add(Ui.Card(info), 0, 1);
        root.Controls.Add(Ui.Card(_picker, false, 8), 0, 2);

        _stock.Width = 70; _qty.Width = 70; _cost.Width = 100;
        foreach (var c in new Control[] { _stock, _qty, _cost }) c.Anchor = AnchorStyles.Left;
        var inputs = Ui.Flow(_pName, Ui.Lbl("Current Stock", Theme.BodyBold), _stock, Ui.Lbl("Return Qty *", Theme.BodyBold), _qty,
            Ui.Lbl("Cost Price *", Theme.BodyBold), _cost, Ui.Btn("Add Item", Theme.Success, (s, e) => AddItem(), 110, 30));
        inputs.BackColor = Theme.Surface;
        root.Controls.Add(Ui.Card(inputs, true, 8), 0, 3);

        _table.Columns.Add("Product ID", typeof(string));
        _table.Columns.Add("SKU", typeof(string));
        _table.Columns.Add("Product Name", typeof(string));
        _table.Columns.Add("Qty", typeof(int));
        _table.Columns.Add("Cost Price", typeof(decimal));
        _table.Columns.Add("Line Total", typeof(decimal));
        _items.DataSource = _table;
        root.Controls.Add(Ui.Card(_items, false, 0), 0, 4);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, BackColor = Theme.Surface };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var t = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Surface };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.Controls.Add(Ui.Lbl("Return Total", Theme.Body, Theme.Muted));
        t.Controls.Add(_total);
        footer.Controls.Add(t, 0, 0);
        footer.Controls.Add(Ui.Flow(
            Ui.Btn("Remove Item", Theme.Danger, (s, e) => RemoveItem(), 120),
            Ui.Btn("New Return", Theme.Neutral, (s, e) => NewReturn(true), 120),
            Ui.Btn("Save Return", Theme.Primary, (s, e) => SaveReturn(), 140, 44)), 1, 0);
        root.Controls.Add(Ui.Card(footer), 0, 5);

        _picker.ProductChosen += SelectProduct;
        _supplier.SelectedIndexChanged += (s, e) => LoadGrns();
        _qty.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddItem(); } };
        Load += (s, e) => Ui.Try(() =>
        {
            Ui.Bind(_supplier, Repo.Suppliers(), "SupplierId", "Display");
            _picker.Initialize();
            NewReturn(false);
        });
    }

    private void LoadGrns()
    {
        if (_supplier.SelectedValue is not string sid) { _grn.DataSource = null; return; }
        Ui.Try(() =>
        {
            var dt = Db.Query(@"SELECT GRNNumber, GRNNumber + '  (' + CONVERT(varchar(10), GRNDate, 103) + ')' AS Display
                                FROM GRN WHERE SupplierId = @s ORDER BY GRNDate DESC", ("@s", sid));
            var none = dt.NewRow(); none["GRNNumber"] = ""; none["Display"] = "(none)"; dt.Rows.InsertAt(none, 0);
            Ui.Bind(_grn, dt, "GRNNumber", "Display", "");
        });
    }

    private void NewReturn(bool confirm)
    {
        if (confirm && _table.Rows.Count > 0 && !Ui.Confirm("Discard the current return?")) return;
        Ui.Try(() => _returnNo.Text = IdGenerator.PurchaseReturn());
        _date.Value = DateTime.Now;
        _reason.Clear();
        _table.Rows.Clear();
        _productId = null; _pName.Text = "-"; _stock.Clear(); _qty.Clear(); _cost.Clear();
        UpdateTotal();
    }

    private void SelectProduct(string id)
    {
        Ui.Try(() =>
        {
            var r = Repo.Product(id);
            _productId = id;
            _pName.Text = Conv.Str(r["ProductName"]);
            _stock.Text = Conv.Int(r["CurrentStock"]).ToString();
            // default cost = last GRN cost from this supplier, else product cost
            var last = Db.Scalar(@"SELECT TOP 1 gi.CostPrice FROM GRNItems gi JOIN GRN g ON g.GRNNumber = gi.GRNNumber
                                   WHERE gi.ProductId = @p AND g.SupplierId = @s ORDER BY g.GRNDate DESC",
                ("@p", id), ("@s", _supplier.SelectedValue));
            var cost = last != null ? Conv.Dec(last) : Conv.Dec(r["CostPrice"]);
            _cost.Text = cost.ToString("0.00", CultureInfo.InvariantCulture);
            _qty.Text = "1";
            _qty.Focus(); _qty.SelectAll();
        });
    }

    private void AddItem()
    {
        if (_productId == null) { Ui.Warn("Select a product first."); return; }
        var qty = Conv.Int(_qty.Text);
        var stock = Repo.Stock(_productId);
        var already = _table.Rows.Cast<DataRow>().Where(x => Conv.Str(x["Product ID"]) == _productId).Sum(x => Conv.Int(x["Qty"]));
        if (qty <= 0) { Ui.Warn("Enter a quantity."); return; }
        if (qty > stock) { Ui.Warn($"Cannot return {qty}. Only {stock} in stock."); return; }
        var cost = Validators.Money(_cost.Text);
        var r = Repo.Product(_productId);
        var row = _table.Rows.Cast<DataRow>().FirstOrDefault(x => Conv.Str(x["Product ID"]) == _productId);
        if (row == null) { row = _table.NewRow(); _table.Rows.Add(row); }
        else if (already > 0 && !Ui.Confirm("This product is already in the list. Replace the quantity?")) return;
        row["Product ID"] = _productId;
        row["SKU"] = Conv.Str(r["SKU"]);
        row["Product Name"] = Conv.Str(r["ProductName"]);
        row["Qty"] = qty;
        row["Cost Price"] = cost;
        row["Line Total"] = qty * cost;
        _productId = null; _pName.Text = "-"; _stock.Clear(); _qty.Clear(); _cost.Clear();
        UpdateTotal();
        _picker.FocusSearch();
    }

    private void RemoveItem()
    {
        if (_items.CurrentRow == null) return;
        var id = Conv.Str(_items.CurrentRow.Cells["Product ID"].Value);
        var row = _table.Rows.Cast<DataRow>().FirstOrDefault(x => Conv.Str(x["Product ID"]) == id);
        if (row != null) _table.Rows.Remove(row);
        UpdateTotal();
    }

    private decimal Total => _table.Rows.Cast<DataRow>().Sum(r => Conv.Dec(r["Line Total"]));
    private void UpdateTotal() => _total.Text = "Rs. " + Ui.Money(Total);

    private void SaveReturn()
    {
        var v = new ValidationList();
        v.RequiredSelection(_supplier, "Supplier");
        if (_table.Rows.Count == 0) v.Add(_picker.SearchBox, "Add at least one product.");
        if (!v.Ok) return;
        if (!Ui.Confirm($"Save purchase return for Rs. {Ui.Money(Total)}? Stock will be reduced.")) return;
        string no = null;
        var ok = Ui.Try(() =>
        {
            no = Db.Transaction(tx =>
            {
                var rn = IdGenerator.PurchaseReturn(tx);
                tx.Execute(@"INSERT INTO PurchaseReturns (ReturnNumber, ReturnDate, SupplierId, GRNNumber, TotalAmount, Reason, UserId)
                             VALUES (@n, @d, @s, @g, @t, @r, @u)",
                    ("@n", rn), ("@d", _date.Value), ("@s", _supplier.SelectedValue), ("@g", Conv.DbNullIfEmpty(Conv.Str(_grn.SelectedValue))),
                    ("@t", Total), ("@r", Conv.DbNullIfEmpty(_reason.Text)), ("@u", Session.User.UserId));
                foreach (DataRow r in _table.Rows)
                {
                    var pid = Conv.Str(r["Product ID"]);
                    var qty = Conv.Int(r["Qty"]);
                    var changed = tx.Execute("UPDATE Products SET CurrentStock = CurrentStock - @q, UpdatedAt = GETDATE() WHERE ProductId = @p AND CurrentStock >= @q",
                        ("@p", pid), ("@q", qty));
                    if (changed == 0) throw new BusinessException($"Not enough stock to return {r["Product Name"]}.");
                    tx.Execute(@"INSERT INTO PurchaseReturnItems (ReturnNumber, ProductId, Quantity, CostPrice, LineTotal)
                                 VALUES (@n, @p, @q, @c, @lt)",
                        ("@n", rn), ("@p", pid), ("@q", qty), ("@c", Conv.Dec(r["Cost Price"])), ("@lt", Conv.Dec(r["Line Total"])));
                    Repo.LogStock(tx, pid, "PURCHASE_RETURN", -qty, rn);
                }
                return rn;
            });
        });
        if (!ok) return;
        Ui.Info($"Purchase return {no} saved.");
        NewReturn(false);
        _picker.Search();
    }
}
