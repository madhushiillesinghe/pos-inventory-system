namespace YasiruMotorsPOS.Forms;

/// <summary>
/// 07 - POS / Sales screen.
/// Shortcuts: F1 New Sale, F2 Hold, F3 Recall, F4 Qty, F5 Discount, F6 Search, F7 Cash, F8 Card,
///            F9 Print, F12 Complete, Del Remove item, Esc Cancel sale.
/// </summary>
public class SalesForm : Form
{
    private sealed class CartItem
    {
        public string ProductId, Sku, PartNo, Name;
        public int Qty, Stock;
        public decimal RetailPrice, WholesalePrice, UnitPrice, CostPrice, Discount;
        public decimal Gross => Qty * UnitPrice;
        public decimal LineTotal => Gross - Discount;
    }

    private readonly List<CartItem> _cart = new List<CartItem>();
    private decimal _billDiscount;
    private SplitPayment _split;
    private string _lastInvoice;
    private bool _loading;

    // top section
    private readonly Label _invoiceNo = Ui.Lbl("", Theme.H3, Theme.Accent);
    private readonly Label _dateTime = Ui.Lbl("", Theme.BodyBold);
    private readonly Label _cashier = Ui.Lbl("", Theme.BodyBold);
    private readonly ComboBox _customer = Ui.Combo(true);
    private readonly Label _customerInfo = Ui.Lbl("", Theme.Small, Theme.Muted);
    private readonly TextBox _bikeNo = Ui.Txt(false, 20);
    private readonly ComboBox _priceType = Ui.Combo();

    // product search + cart
    private readonly ProductPicker _picker = new ProductPicker(true, false);
    private readonly TextBox _addQty = Ui.IntBox();
    private readonly DataGridView _cartGrid = Ui.Grid();

    // totals + payment
    private readonly Label _subTotal = ValueLabel(), _itemDisc = ValueLabel(), _billDisc = ValueLabel();
    private readonly Label _net = new Label { Text = "0.00", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = Theme.F(24f, FontStyle.Bold), ForeColor = Theme.Accent, Height = 46 };
    private readonly ComboBox _payMethod = Ui.Combo();
    private readonly TextBox _payRef = Ui.Txt(false, 60);
    private readonly TextBox _paid = Ui.MoneyBox();
    private readonly Label _balance = new Label { Text = "", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = Theme.F(15f, FontStyle.Bold), Height = 34 };
    private readonly Timer _clock = new Timer { Interval = 1000 };

    public bool HasItems => _cart.Count > 0;

    private static Label ValueLabel() => new Label { Text = "0.00", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = Theme.F(11f, FontStyle.Bold), Height = 26 };

    public SalesForm()
    {
        Ui.StyleForm(this, "POS - Sales", 1350, 820);
        var outer = Ui.Columns(69, 31);
        outer.Padding = new Padding(12, 10, 12, 10);
        outer.BackColor = Theme.Background;
        Controls.Add(outer);

        // ================= LEFT =================
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = new Padding(0, 0, 10, 0) };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
        outer.Controls.Add(left, 0, 0);

        var info = new FieldLayout(3, 100);
        info.Add("Invoice No", _invoiceNo);
        info.Add("Date & Time", _dateTime);
        info.Add("Cashier", _cashier);
        info.Add("Customer", Ui.WithButton(_customer, Ui.SmallPlus((s, e) => NewCustomer())), false, 2);
        info.Add("Price Type", _priceType);
        info.Add("Bike No (opt.)", _bikeNo);
        info.Add("", _customerInfo, false, 2);
        _priceType.Items.AddRange(new object[] { "Retail", "Wholesale" });
        _bikeNo.CharacterCasing = CharacterCasing.Upper;
        left.Controls.Add(Ui.Card(info), 0, 0);

        var pickerWrap = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Surface };
        pickerWrap.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pickerWrap.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pickerWrap.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pickerWrap.Controls.Add(_picker, 0, 0);
        _addQty.Width = 70; _addQty.Anchor = AnchorStyles.Left; _addQty.Text = "1";
        var addBar = Ui.Flow(Ui.Lbl("Qty:", Theme.BodyBold), _addQty,
            Ui.Btn("Add to Bill", Theme.Success, (s, e) => AddSelected(), 120, 30),
            Ui.Lbl("Type / scan SKU or part no and press Enter.  ↓ to move to the list.", Theme.Small, Theme.Muted));
        addBar.BackColor = Theme.Surface;
        pickerWrap.Controls.Add(addBar, 0, 1);
        left.Controls.Add(Ui.Card(pickerWrap, false, 8), 0, 1);

        left.Controls.Add(Ui.Lbl("Current Bill", Theme.H3), 0, 2);
        BuildCartGrid();
        left.Controls.Add(Ui.Card(_cartGrid, false, 0), 0, 3);

        // ================= RIGHT =================
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.Controls.Add(right, 1, 0);

        var totals = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, BackColor = Theme.Surface };
        totals.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        totals.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        void Row(string caption, Control value, Font f = null)
        {
            totals.Controls.Add(new Label { Text = caption, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = f ?? Theme.Body, ForeColor = Theme.Muted, Height = value.Height });
            totals.Controls.Add(value);
        }
        Row("Subtotal", _subTotal);
        Row("Item Discount", _itemDisc);
        Row("Bill Discount", _billDisc);
        Row("NET TOTAL", _net, Theme.H2);
        right.Controls.Add(Ui.Card(totals), 0, 0);

        var pay = new FieldLayout(1, 105);
        _payMethod.Items.AddRange(Constants.PaymentMethods);
        _paid.Font = Theme.F(15f, FontStyle.Bold);
        pay.Add("Payment Method", _payMethod, true);
        pay.Add("Reference", _payRef);
        pay.Add("Paid Amount", _paid, true);
        var payWrap = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, BackColor = Theme.Surface };
        payWrap.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        payWrap.Controls.Add(pay);
        payWrap.Controls.Add(_balance);
        right.Controls.Add(Ui.Card(payWrap), 0, 1);

        var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, BackColor = Theme.Background };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 5; i++) buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 15));
        buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        Button B(string t, Color c, Action a)
        {
            var b = Ui.Btn(t, c, (s, e) => a(), 100, 40);
            b.Dock = DockStyle.Fill;
            return b;
        }
        buttons.Controls.Add(B("New Sale (F1)", Theme.Primary, () => NewSale(true)), 0, 0);
        buttons.Controls.Add(B("Hold Bill (F2)", Theme.Warning, HoldBill), 1, 0);
        buttons.Controls.Add(B("Recall Bill (F3)", Theme.Warning, RecallBill), 0, 1);
        buttons.Controls.Add(B("Remove Item (Del)", Theme.Danger, RemoveItem), 1, 1);
        buttons.Controls.Add(B("Quantity Change (F4)", Theme.Neutral, ChangeQuantity), 0, 2);
        buttons.Controls.Add(B("Apply Discount (F5)", Theme.Purple, ApplyDiscount), 1, 2);
        buttons.Controls.Add(B("Cash Payment (F7)", Theme.Teal, CashPayment), 0, 3);
        buttons.Controls.Add(B("Card Payment (F8)", Theme.Teal, CardPayment), 1, 3);
        buttons.Controls.Add(B("Print Invoice (F9)", Theme.Neutral, PrintInvoice), 0, 4);
        buttons.Controls.Add(B("Cancel Sale (Esc)", Theme.Danger, CancelSale), 1, 4);
        var complete = B("COMPLETE SALE  (F12)", Theme.Success, CompleteSale);
        complete.Font = Theme.F(14f, FontStyle.Bold);
        buttons.Controls.Add(complete, 0, 5);
        buttons.SetColumnSpan(complete, 2);
        right.Controls.Add(buttons, 0, 2);

        // events
        _picker.ProductChosen += id => AddProduct(id, Math.Max(1, Conv.Int(_addQty.Text)));
        _customer.SelectedIndexChanged += (s, e) => { if (!_loading) ShowCustomerInfo(); };
        _customer.Leave += (s, e) => { if (_customer.SelectedValue == null) _customer.SelectedValue = Constants.WalkInCustomerId; };
        _priceType.SelectedIndexChanged += (s, e) => { if (!_loading) Reprice(); };
        _payMethod.SelectedIndexChanged += (s, e) =>
        {
            if (_loading) return;
            if (Method == "Split Payment" && HasItems) OpenSplit();
            PaymentMethodChanged();
        };
        _paid.TextChanged += (s, e) => ShowBalance();
        _paid.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CompleteSale(); } };
        _addQty.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddSelected(); } };
        _cartGrid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ChangeQuantity(); };
        _clock.Tick += (s, e) => _dateTime.Text = DateTime.Now.ToString("dd/MM/yyyy hh:mm:ss tt");

        Load += (s, e) =>
        {
            _cashier.Text = Session.User.FullName;
            _dateTime.Text = DateTime.Now.ToString("dd/MM/yyyy hh:mm:ss tt");
            _clock.Start();
            Ui.Try(() =>
            {
                LoadCustomers(Constants.WalkInCustomerId);
                _picker.Initialize();
                NewSale(false);
            });
        };
        VisibleChanged += (s, e) => { if (Visible) _picker.FocusSearch(); };
    }

    private void BuildCartGrid()
    {
        _cartGrid.AutoGenerateColumns = false;
        void Col(string name, string header, float weight, bool right = false, string format = null)
        {
            var c = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
            if (right) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            if (format != null) c.DefaultCellStyle.Format = format;
            _cartGrid.Columns.Add(c);
        }
        Col("No", "#", 30, true);
        Col("ProductId", "Product ID", 60);
        Col("Sku", "SKU", 70);
        Col("Name", "Product", 200);
        Col("Qty", "Qty", 45, true);
        Col("Price", "Unit Price", 75, true, "N2");
        Col("Discount", "Discount", 70, true, "N2");
        Col("Total", "Line Total", 85, true, "N2");
        _cartGrid.Columns["ProductId"].Visible = false;
        _cartGrid.Columns["Total"].DefaultCellStyle.Font = Theme.BodyBold;
    }

    private void LoadCustomers(string select)
    {
        _loading = true;
        try { Ui.Bind(_customer, Repo.Customers(), "CustomerId", "Display", select); }
        finally { _loading = false; }
        ShowCustomerInfo();
    }

    private string CustomerId => _customer.SelectedValue as string ?? Constants.WalkInCustomerId;
    private bool IsWalkIn => CustomerId == Constants.WalkInCustomerId;

    private void ShowCustomerInfo()
    {
        if (IsWalkIn) { _customerInfo.Text = "Walk-in customer - select a registered customer for credit sales."; return; }
        var r = Ui.TryGet(() => Db.Row("SELECT CreditLimit, OutstandingBalance, PhoneNumber FROM Customers WHERE CustomerId = @id", ("@id", CustomerId)));
        if (r == null) return;
        var limit = Conv.Dec(r["CreditLimit"]); var due = Conv.Dec(r["OutstandingBalance"]);
        _customerInfo.Text = $"Credit limit Rs. {Ui.Money(limit)}  |  Owes Rs. {Ui.Money(due)}  |  Available Rs. {Ui.Money(Math.Max(0, limit - due))}";
    }

    private void NewCustomer()
    {
        using var f = new CustomerManagementForm { StartPosition = FormStartPosition.CenterParent };
        f.ShowDialog(this);
        Ui.Try(() => LoadCustomers(f.LastSavedId ?? CustomerId));
    }

    // ================= sale lifecycle =================

    private void NewSale(bool confirm)
    {
        if (confirm && HasItems && !Ui.Confirm("Start a new sale? The current bill items will be cleared.\n(Use Hold Bill to keep them.)")) return;
        _loading = true;
        try
        {
            _cart.Clear();
            _billDiscount = 0;
            _split = null;
            _bikeNo.Clear();
            _payRef.Clear();
            _paid.Text = "";
            _addQty.Text = "1";
            _priceType.SelectedIndex = 0;
            _payMethod.SelectedIndex = 0;
            if (_customer.DataSource != null) _customer.SelectedValue = Constants.WalkInCustomerId;
        }
        finally { _loading = false; }
        ShowCustomerInfo();
        Ui.Try(() => _invoiceNo.Text = IdGenerator.Invoice());
        _dateTime.Text = DateTime.Now.ToString("dd/MM/yyyy hh:mm:ss tt");
        RefreshCart();
        _picker.FocusSearch();
    }

    private void CancelSale()
    {
        if (!HasItems) { NewSale(false); return; }
        if (!Ui.Confirm("Cancel this sale? All items will be removed.")) return;
        NewSale(false);
    }

    private void AddSelected()
    {
        var id = _picker.Results.CurrentRow == null ? null : Conv.Str(_picker.Results.CurrentRow.Cells["Product ID"].Value);
        if (string.IsNullOrEmpty(id)) { Ui.Warn("Search and select a product first."); _picker.FocusSearch(); return; }
        AddProduct(id, Math.Max(1, Conv.Int(_addQty.Text)));
    }

    private void AddProduct(string productId, int qty)
    {
        Ui.Try(() =>
        {
            var r = Repo.Product(productId) ?? throw new BusinessException("Product not found.");
            if (!Convert.ToBoolean(r["IsActive"])) throw new BusinessException("This product is inactive.");
            var stock = Conv.Int(r["CurrentStock"]);
            var item = _cart.FirstOrDefault(c => c.ProductId == productId);
            var newQty = (item?.Qty ?? 0) + qty;
            if (stock <= 0) throw new BusinessException($"{r["ProductName"]} is OUT OF STOCK.");
            if (newQty > stock)
                throw new BusinessException($"Not enough stock for {r["ProductName"]}.\nAvailable: {stock}" +
                                            (item != null ? $"   (already {item.Qty} in this bill)" : ""));
            if (item == null)
            {
                item = new CartItem
                {
                    ProductId = productId,
                    Sku = Conv.Str(r["SKU"]),
                    PartNo = Conv.Str(r["PartNumber"]),
                    Name = Conv.Str(r["ProductName"]),
                    RetailPrice = Conv.Dec(r["SellingPrice"]),
                    WholesalePrice = Conv.Dec(r["WholesalePrice"]),
                    CostPrice = Conv.Dec(r["CostPrice"])
                };
                item.UnitPrice = IsWholesale ? item.WholesalePrice : item.RetailPrice;
                _cart.Add(item);
            }
            item.Qty = newQty;
            item.Stock = stock;
            RefreshCart(item);
            _addQty.Text = "1";
            _picker.FocusSearch();
        });
    }

    private bool IsWholesale => _priceType.SelectedIndex == 1;

    private void Reprice()
    {
        foreach (var c in _cart)
        {
            c.UnitPrice = IsWholesale ? c.WholesalePrice : c.RetailPrice;
            if (c.Discount > c.Gross) c.Discount = c.Gross;
        }
        RefreshCart();
    }

    private CartItem SelectedItem
    {
        get
        {
            if (_cartGrid.CurrentRow == null) return null;
            var id = Conv.Str(_cartGrid.CurrentRow.Cells["ProductId"].Value);
            return _cart.FirstOrDefault(c => c.ProductId == id);
        }
    }

    private void RemoveItem()
    {
        var item = SelectedItem;
        if (item == null) { Ui.Warn("Select an item in the bill first."); return; }
        if (!Ui.Confirm($"Remove {item.Name} from the bill?")) return;
        _cart.Remove(item);
        RefreshCart();
    }

    private void ChangeQuantity()
    {
        var item = SelectedItem;
        if (item == null) { Ui.Warn("Select an item in the bill first."); return; }
        var q = InputDialog.AskInt(this, "Quantity Change", $"New quantity for {item.Name}:", item.Qty);
        if (q == null) return;
        if (q.Value <= 0) { Ui.Warn("Quantity must be at least 1. Use Remove Item to delete the line."); return; }
        var stock = Ui.TryGet(() => Repo.Stock(item.ProductId));
        if (q.Value > stock) { Ui.Warn($"Not enough stock. Available: {stock}"); return; }
        item.Qty = q.Value;
        item.Stock = stock;
        if (item.Discount > item.Gross) item.Discount = item.Gross;
        RefreshCart(item);
    }

    private void ApplyDiscount()
    {
        if (!HasItems) { Ui.Warn("Add items to the bill first."); return; }
        var item = SelectedItem;
        var billBase = _cart.Sum(c => c.LineTotal);
        using var d = new DiscountDialog(item?.Name ?? "", item?.Gross ?? 0, billBase, item == null);
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (d.IsBillDiscount) _billDiscount = d.DiscountAmount;
        else if (item != null) item.Discount = d.DiscountAmount;
        RefreshCart(item);
    }

    // ================= totals / payment =================

    private decimal SubTotal => _cart.Sum(c => c.Gross);
    private decimal ItemDiscount => _cart.Sum(c => c.Discount);
    private decimal NetTotal => Math.Max(0, SubTotal - ItemDiscount - _billDiscount);

    private void RefreshCart(CartItem select = null)
    {
        if (_billDiscount > SubTotal - ItemDiscount) _billDiscount = Math.Max(0, SubTotal - ItemDiscount);
        _cartGrid.Rows.Clear();
        int n = 1;
        foreach (var c in _cart)
        {
            var idx = _cartGrid.Rows.Add(n++, c.ProductId, c.Sku, c.Name, c.Qty, c.UnitPrice, c.Discount, c.LineTotal);
            if (c == select) { _cartGrid.CurrentCell = _cartGrid.Rows[idx].Cells["Name"]; }
        }
        _subTotal.Text = Ui.Money(SubTotal);
        _itemDisc.Text = Ui.Money(ItemDiscount);
        _billDisc.Text = Ui.Money(_billDiscount);
        _net.Text = Ui.Money(NetTotal);
        _split = null;   // amounts changed - split must be entered again
        PaymentMethodChanged();
    }

    private string Method => _payMethod.SelectedItem as string ?? "Cash";

    private void PaymentMethodChanged()
    {
        var m = Method;
        _paid.ReadOnly = m == "Card" || m == "Bank Transfer" || m == "Split Payment";
        _payRef.Enabled = m == "Card" || m == "Bank Transfer";
        if (m == "Card" || m == "Bank Transfer") _paid.Text = NetTotal.ToString("0.00", CultureInfo.InvariantCulture);
        else if (m == "Split Payment") _paid.Text = (_split?.Total ?? 0).ToString("0.00", CultureInfo.InvariantCulture);
        ShowBalance();
    }

    private void ShowBalance()
    {
        var net = NetTotal;
        var paid = Validators.Money(_paid.Text);
        if (Method == "Credit")
        {
            var credit = Math.Max(0, net - paid);
            _balance.Text = "Credit: Rs. " + Ui.Money(credit);
            _balance.ForeColor = Theme.Warning;
            return;
        }
        var diff = paid - net;
        if (net == 0) { _balance.Text = ""; return; }
        _balance.Text = diff >= 0 ? "Change: Rs. " + Ui.Money(diff) : "Balance Due: Rs. " + Ui.Money(-diff);
        _balance.ForeColor = diff >= 0 ? Theme.Success : Theme.Danger;
    }

    private void OpenSplit()
    {
        using var d = new SplitPaymentDialog(NetTotal, !IsWalkIn, _split);
        if (d.ShowDialog(this) == DialogResult.OK) _split = d.Result;
    }

    private void CashPayment()
    {
        _payMethod.SelectedItem = "Cash";
        _paid.ReadOnly = false;
        _paid.Focus();
        _paid.SelectAll();
    }

    private void CardPayment()
    {
        _payMethod.SelectedItem = "Card";
        _payRef.Focus();
    }

    // ================= hold / recall =================

    private void HoldBill()
    {
        if (!HasItems) { Ui.Warn("There are no items to hold."); return; }
        var note = InputDialog.AskText(this, "Hold Bill", "Note for this bill (optional, e.g. customer name):", _bikeNo.Text);
        if (note == null) return;
        var ok = Ui.Try(() => Db.Transaction(tx =>
        {
            var id = Conv.Int(tx.Scalar(@"INSERT INTO HeldBills (UserId, CustomerId, BikeNumber, PriceType, BillDiscount, Note)
                                         OUTPUT INSERTED.HoldId VALUES (@u, @c, @b, @p, @d, @n)",
                ("@u", Session.User.UserId), ("@c", CustomerId), ("@b", Conv.DbNullIfEmpty(_bikeNo.Text)),
                ("@p", IsWholesale ? "Wholesale" : "Retail"), ("@d", _billDiscount), ("@n", Conv.DbNullIfEmpty(note))));
            foreach (var c in _cart)
                tx.Execute("INSERT INTO HeldBillItems (HoldId, ProductId, Quantity, UnitPrice, DiscountAmount) VALUES (@h, @p, @q, @u, @d)",
                    ("@h", id), ("@p", c.ProductId), ("@q", c.Qty), ("@u", c.UnitPrice), ("@d", c.Discount));
        }));
        if (!ok) return;
        Ui.Info("Bill held. Use Recall Bill (F3) to continue it later.");
        NewSale(false);
    }

    private void RecallBill()
    {
        if (HasItems && !Ui.Confirm("The current bill will be replaced. Continue? (Hold it first if you need it.)")) return;
        int? holdId;
        using (var f = new RecallBillForm())
        {
            if (f.ShowDialog(this) != DialogResult.OK) return;
            holdId = f.SelectedHoldId;
        }
        if (holdId == null) return;
        Ui.Try(() =>
        {
            var h = Db.Row("SELECT * FROM HeldBills WHERE HoldId = @id", ("@id", holdId.Value)) ?? throw new BusinessException("Held bill not found.");
            var items = Db.Query(@"SELECT i.ProductId, i.Quantity, i.UnitPrice, i.DiscountAmount, p.SKU, p.PartNumber, p.ProductName,
                                          p.SellingPrice, p.WholesalePrice, p.CostPrice, p.CurrentStock
                                   FROM HeldBillItems i JOIN Products p ON p.ProductId = i.ProductId WHERE i.HoldId = @id", ("@id", holdId.Value));
            NewSale(false);
            _loading = true;
            try
            {
                _customer.SelectedValue = Conv.Str(h["CustomerId"]);
                if (_customer.SelectedValue == null) _customer.SelectedValue = Constants.WalkInCustomerId;
                _bikeNo.Text = Conv.Str(h["BikeNumber"]);
                _priceType.SelectedItem = Conv.Str(h["PriceType"]);
            }
            finally { _loading = false; }
            var warnings = new List<string>();
            foreach (DataRow r in items.Rows)
            {
                var c = new CartItem
                {
                    ProductId = Conv.Str(r["ProductId"]),
                    Sku = Conv.Str(r["SKU"]),
                    PartNo = Conv.Str(r["PartNumber"]),
                    Name = Conv.Str(r["ProductName"]),
                    Qty = Conv.Int(r["Quantity"]),
                    UnitPrice = Conv.Dec(r["UnitPrice"]),
                    Discount = Conv.Dec(r["DiscountAmount"]),
                    RetailPrice = Conv.Dec(r["SellingPrice"]),
                    WholesalePrice = Conv.Dec(r["WholesalePrice"]),
                    CostPrice = Conv.Dec(r["CostPrice"]),
                    Stock = Conv.Int(r["CurrentStock"])
                };
                if (c.Qty > c.Stock) warnings.Add($"{c.Name}: held {c.Qty}, stock now {c.Stock}");
                _cart.Add(c);
            }
            _billDiscount = Conv.Dec(h["BillDiscount"]);
            Db.Execute("DELETE FROM HeldBills WHERE HoldId = @id", ("@id", holdId.Value));
            ShowCustomerInfo();
            RefreshCart();
            if (warnings.Count > 0) Ui.Warn("Stock has changed for some items. Please change the quantity:\n\n" + string.Join("\n", warnings));
        });
    }

    // ================= complete sale =================

    private void CompleteSale()
    {
        if (!HasItems) { Ui.Warn("Add at least one item to the bill."); _picker.FocusSearch(); return; }
        var net = NetTotal;
        var method = Method;
        var paid = Validators.Money(_paid.Text);
        var payments = new List<(string Method, decimal Amount, string Ref)>();
        decimal tendered, change = 0, credit = 0;

        switch (method)
        {
            case "Cash":
                if (paid == 0) paid = net; // exact cash
                if (paid < net) { Ui.Warn("Paid amount is less than the Net Total.\nUse 'Credit' or 'Split Payment' for part payments."); _paid.Focus(); return; }
                tendered = paid; change = paid - net;
                payments.Add(("Cash", net, null));
                break;
            case "Card":
            case "Bank Transfer":
                tendered = net;
                payments.Add((method, net, _payRef.Text.Trim()));
                break;
            case "Credit":
                if (paid > net) { Ui.Warn("Paid amount is more than the bill. Use Cash instead."); return; }
                tendered = paid; credit = net - paid;
                if (paid > 0) payments.Add(("Cash", paid, "Advance"));
                if (credit > 0) payments.Add(("Credit", credit, null));
                break;
            default: // Split
                if (_split == null || _split.Total < net)
                {
                    using var d = new SplitPaymentDialog(net, !IsWalkIn, _split);
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    _split = d.Result;
                    _paid.Text = _split.Total.ToString("0.00", CultureInfo.InvariantCulture);
                }
                tendered = _split.Total;
                change = _split.Total - net;
                credit = _split.Credit;
                var cashApplied = _split.Cash - change;
                if (cashApplied > 0) payments.Add(("Cash", cashApplied, null));
                if (_split.Card > 0) payments.Add(("Card", _split.Card, _split.CardRef));
                if (_split.Bank > 0) payments.Add(("Bank Transfer", _split.Bank, _split.BankRef));
                if (_split.Credit > 0) payments.Add(("Credit", _split.Credit, null));
                break;
        }

        // ---- credit rules
        string approvedBy = null;
        if (credit > 0)
        {
            if (IsWalkIn) { Ui.Warn("Credit sales need a registered customer. Select the customer (or add one with +)."); _customer.Focus(); return; }
            var c = Ui.TryGet(() => Db.Row("SELECT CustomerName, CreditLimit, OutstandingBalance FROM Customers WHERE CustomerId = @id", ("@id", CustomerId)));
            if (c == null) return;
            var limit = Conv.Dec(c["CreditLimit"]); var due = Conv.Dec(c["OutstandingBalance"]);
            var overLimit = due + credit > limit;
            var needApproval = overLimit || (AppConfig.Settings.CreditRequiresAdminApproval && !Session.IsAdmin);
            if (needApproval)
            {
                var reason = overLimit
                    ? $"Credit limit exceeded for {c["CustomerName"]}.\nLimit: Rs. {Ui.Money(limit)}   Outstanding: Rs. {Ui.Money(due)}   This bill: Rs. {Ui.Money(credit)}"
                    : $"Credit sale of Rs. {Ui.Money(credit)} for {c["CustomerName"]} needs Admin approval.";
                if (Session.IsAdmin)
                {
                    if (!Ui.Confirm(reason + "\n\nApprove this credit sale as Admin?")) return;
                    approvedBy = Session.User.Username;
                }
                else
                {
                    approvedBy = AdminApprovalDialog.Ask(this, reason);
                    if (approvedBy == null) return;
                }
            }
            else approvedBy = "Within limit";
        }

        var payRef = string.Join(", ", payments.Where(p => !string.IsNullOrEmpty(p.Ref) && p.Ref != "Advance").Select(p => p.Ref));
        var paymentLabel = method == "Split Payment" ? "Split" : method;

        string invoice = null;
        var ok = Ui.Try(() =>
        {
            invoice = Db.Transaction(tx =>
            {
                var inv = IdGenerator.Invoice(tx);
                tx.Execute(@"INSERT INTO Sales (InvoiceNumber, SaleDate, UserId, CustomerId, BikeNumber, PriceType, SubTotal, ItemDiscount,
                               BillDiscount, NetTotal, TenderedAmount, ChangeAmount, CreditAmount, PaymentMethod, PaymentReference, CreditApprovedBy, Status)
                             VALUES (@i, GETDATE(), @u, @c, @b, @pt, @st, @id, @bd, @n, @t, @ch, @cr, @pm, @pr, @ap, 'Completed')",
                    ("@i", inv), ("@u", Session.User.UserId), ("@c", CustomerId), ("@b", Conv.DbNullIfEmpty(_bikeNo.Text)),
                    ("@pt", IsWholesale ? "Wholesale" : "Retail"), ("@st", SubTotal), ("@id", ItemDiscount), ("@bd", _billDiscount),
                    ("@n", net), ("@t", tendered), ("@ch", change), ("@cr", credit), ("@pm", paymentLabel),
                    ("@pr", Conv.DbNullIfEmpty(payRef)), ("@ap", approvedBy));

                foreach (var item in _cart)
                {
                    // prevents selling more than stock even if another counter sold it meanwhile
                    var updated = tx.Execute(@"UPDATE Products SET CurrentStock = CurrentStock - @q, UpdatedAt = GETDATE()
                                               WHERE ProductId = @p AND CurrentStock >= @q", ("@p", item.ProductId), ("@q", item.Qty));
                    if (updated == 0)
                    {
                        var now = tx.Int("SELECT CurrentStock FROM Products WHERE ProductId = @p", ("@p", item.ProductId));
                        throw new BusinessException($"Not enough stock for {item.Name}. Available now: {now}. The sale was NOT saved.");
                    }
                    var cost = tx.Dec("SELECT CostPrice FROM Products WHERE ProductId = @p", ("@p", item.ProductId));
                    tx.Execute(@"INSERT INTO SaleItems (InvoiceNumber, ProductId, Quantity, UnitPrice, CostPrice, DiscountAmount, LineTotal)
                                 VALUES (@i, @p, @q, @u, @c, @d, @l)",
                        ("@i", inv), ("@p", item.ProductId), ("@q", item.Qty), ("@u", item.UnitPrice), ("@c", cost),
                        ("@d", item.Discount), ("@l", item.LineTotal));
                    Repo.LogStock(tx, item.ProductId, "SALE", -item.Qty, inv);
                }
                foreach (var p in payments)
                    tx.Execute("INSERT INTO SalePayments (InvoiceNumber, Method, Amount, Reference) VALUES (@i, @m, @a, @r)",
                        ("@i", inv), ("@m", p.Method), ("@a", p.Amount), ("@r", Conv.DbNullIfEmpty(p.Ref)));
                if (credit > 0)
                    tx.Execute("UPDATE Customers SET OutstandingBalance = OutstandingBalance + @a WHERE CustomerId = @c",
                        ("@a", credit), ("@c", CustomerId));
                return inv;
            });
        });
        if (!ok) return;

        _lastInvoice = invoice;
        var msg = $"Sale completed.\n\nInvoice: {invoice}\nNet Total: Rs. {Ui.Money(net)}";
        if (change > 0) msg += $"\nCHANGE: Rs. {Ui.Money(change)}";
        if (credit > 0) msg += $"\nCredit added to customer: Rs. {Ui.Money(credit)}";
        if (AppConfig.Settings.AutoPrintInvoice)
        {
            Ui.Info(msg);
            Ui.Try(() => InvoicePrinter.Print(invoice, false));
        }
        else if (MessageBox.Show(msg + "\n\nPrint invoice?", "Sale Completed", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            Ui.Try(() => InvoicePrinter.Print(invoice, false, true));   // manual print: let the user choose the printer
        }
        NewSale(false);
        _picker.Search();
    }

    private void PrintInvoice()
    {
        if (HasItems) { Ui.Warn("Complete the sale first (F12), then print the invoice."); return; }
        string inv = null;
        if (_lastInvoice != null && Ui.Confirm($"Print the last invoice {_lastInvoice}?\n\n(Choose No to reprint another invoice.)"))
            inv = _lastInvoice;
        else
            inv = InputDialog.AskText(this, "Reprint Invoice", "Invoice number (e.g. INV-000012):", _lastInvoice ?? "INV-");
        if (string.IsNullOrWhiteSpace(inv)) return;
        Ui.Try(() => InvoicePrinter.Print(inv.Trim().ToUpperInvariant(), true, true));
    }

    // ================= keyboard =================

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.F1: NewSale(true); return true;
            case Keys.F2: HoldBill(); return true;
            case Keys.F3: RecallBill(); return true;
            case Keys.F4: ChangeQuantity(); return true;
            case Keys.F5: ApplyDiscount(); return true;
            case Keys.F6: _picker.FocusSearch(); return true;
            case Keys.F7: CashPayment(); return true;
            case Keys.F8: CardPayment(); return true;
            case Keys.F9: PrintInvoice(); return true;
            case Keys.F12: CompleteSale(); return true;
            case Keys.Escape:
                if (_customer.DroppedDown || _payMethod.DroppedDown || _priceType.DroppedDown) break;
                CancelSale(); return true;
            case Keys.Delete:
                if (_cartGrid.Focused) { RemoveItem(); return true; }
                break;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _clock.Dispose();
        base.Dispose(disposing);
    }
}