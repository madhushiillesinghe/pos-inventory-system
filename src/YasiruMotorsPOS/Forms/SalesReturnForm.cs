namespace YasiruMotorsPOS.Forms;

/// <summary>
/// Customer brings a sold item back (e.g. a bulb that does not work).
/// Shows today's / previous invoices with the items sold, search by invoice no, then a pop-up to return an item.
/// Stock is added back, and the customer's credit is reduced or cash is refunded.
/// </summary>
public class SalesReturnForm : Form
{
    private readonly TextBox _search = Ui.Txt(false, 60);
    private readonly ComboBox _period = Ui.Combo();
    private readonly DataGridView _invoices = Ui.Grid();
    private readonly DataGridView _items = Ui.Grid();
    private readonly Label _itemsTitle = Ui.Lbl("Items in the selected invoice", Theme.H3);
    private readonly Label _hint = Ui.Lbl("", Theme.Small, Theme.Muted);
    private readonly Label _summary = Ui.Lbl("", Theme.BodyBold);
    private bool _loading;

    public SalesReturnForm()
    {
        Ui.StyleForm(this, "Sales Returns", 1200, 760);
        var root = Ui.RootP(this, 0, 0, 50, 0, 50, 0);
        root.Controls.Add(Ui.Header("Sales Returns",
            "Find the customer's invoice, select the item and click Return Item. Stock is added back automatically."), 0, 0);

        _period.Items.AddRange(new object[] { "Today", "Yesterday", "Last 7 Days", "This Month", "All Invoices" });
        _period.SelectedIndex = 0;
        _period.Width = 140; _period.Anchor = AnchorStyles.Left;
        _search.Width = 320; _search.Anchor = AnchorStyles.Left;
        var filter = Ui.Flow(
            Ui.Lbl("Search:", Theme.BodyBold), _search,
            Ui.Lbl("Show:", Theme.BodyBold), _period,
            Ui.Btn("Search", Theme.Primary, (s, e) => LoadInvoices(null), 100, 30),
            Ui.Btn("Reset", Theme.Neutral, (s, e) => { _search.Clear(); _period.SelectedIndex = 0; LoadInvoices(null); }, 80, 30),
            Ui.Btn("Return History", Theme.Teal, (s, e) => ShowHistory(), 130, 30),
            _hint);
        filter.BackColor = Theme.Surface;
        root.Controls.Add(Ui.Card(filter, true, 8), 0, 1);

        root.Controls.Add(Ui.Card(_invoices, false, 0), 0, 2);
        _itemsTitle.Margin = new Padding(4, 8, 0, 4);
        root.Controls.Add(_itemsTitle, 0, 3);
        root.Controls.Add(Ui.Card(_items, false, 0), 0, 4);

        var footer = Ui.Flow(
            Ui.Btn("Return Item", Theme.Danger, (s, e) => ReturnSelected(), 170, 40),
            _summary);
        footer.BackColor = Theme.Surface;
        root.Controls.Add(Ui.Card(footer, true, 8), 0, 5);

        _items.DataBindingComplete += (s, e) =>
        {
            if (_items.Columns.Contains("Line Id")) _items.Columns["Line Id"].Visible = false;
            foreach (DataGridViewRow r in _items.Rows)
                if (Conv.Int(r.Cells["Can Return"].Value) <= 0) r.DefaultCellStyle.ForeColor = Color.Gray;
        };
        _invoices.SelectionChanged += (s, e) => { if (!_loading) LoadItems(); };
        _items.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ReturnSelected(); };
        _search.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadInvoices(null); } };
        _period.SelectedIndexChanged += (s, e) => { if (!_loading && IsHandleCreated) LoadInvoices(null); };
        Load += (s, e) => { LoadInvoices(null); _search.Focus(); };
    }

    // ------------------------------------------------------------ invoices list
    private void LoadInvoices(string keepInvoice)
    {
        Ui.Try(() =>
        {
            var text = _search.Text.Trim();
            var today = DateTime.Today;
            DateTime? from = null, to = null;
            if (text.Length == 0)
            {
                switch (_period.SelectedIndex)
                {
                    case 0: from = today; to = today.AddDays(1); break;
                    case 1: from = today.AddDays(-1); to = today; break;
                    case 2: from = today.AddDays(-6); to = today.AddDays(1); break;
                    case 3: from = new DateTime(today.Year, today.Month, 1); to = today.AddDays(1); break;
                }
                _hint.Text = "";
            }
            else _hint.Text = "Searching all dates";

            // "5" or "000005" -> INV-000005
            object inv = DBNull.Value;
            if (text.Length > 0 && text.Length <= 6 && text.All(char.IsDigit)) inv = "INV-" + text.PadLeft(6, '0');

            var where = new StringBuilder("s.Status = 'Completed'");
            var ps = new List<(string, object)>();
            if (text.Length > 0)
            {
                where.Append(@" AND (s.InvoiceNumber = @inv OR s.InvoiceNumber LIKE @q OR c.CustomerName LIKE @q OR c.PhoneNumber LIKE @q
                                  OR s.BikeNumber LIKE @q OR EXISTS (SELECT 1 FROM SaleItems x JOIN Products px ON px.ProductId = x.ProductId
                                       WHERE x.InvoiceNumber = s.InvoiceNumber AND (px.ProductName LIKE @q OR px.SKU LIKE @q OR px.PartNumber LIKE @q)))");
                ps.Add(("@q", "%" + Repo.EscapeLike(text) + "%"));
            }
            else if (from != null) { where.Append(" AND s.SaleDate >= @from AND s.SaleDate < @to"); ps.Add(("@from", from.Value)); ps.Add(("@to", to.Value)); }
            ps.Add(("@inv", inv));

            var dt = Db.Query($@"SELECT TOP 500 s.InvoiceNumber AS [Invoice No], s.SaleDate AS [Date], c.CustomerName AS [Customer],
                    STUFF((SELECT ', ' + p.ProductName + ' x' + CAST(si.Quantity AS VARCHAR(10))
                           FROM SaleItems si JOIN Products p ON p.ProductId = si.ProductId
                           WHERE si.InvoiceNumber = s.InvoiceNumber ORDER BY si.Id
                           FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS [Items Sold],
                    s.NetTotal AS [Net Total], ISNULL(r.Amt, 0) AS [Returned], s.PaymentMethod AS [Payment], u.FullName AS [Cashier]
                FROM Sales s
                JOIN Customers c ON c.CustomerId = s.CustomerId
                JOIN Users u ON u.UserId = s.UserId
                OUTER APPLY (SELECT SUM(TotalAmount) AS Amt FROM SalesReturns WHERE InvoiceNumber = s.InvoiceNumber) r
                WHERE {where}
                ORDER BY s.SaleDate DESC", ps.ToArray());

            _loading = true;
            try
            {
                _invoices.DataSource = dt;
                if (_invoices.Columns.Contains("Items Sold")) _invoices.Columns["Items Sold"].FillWeight = 260;
                if (!string.IsNullOrEmpty(keepInvoice))
                    foreach (DataGridViewRow r in _invoices.Rows)
                        if (Conv.Str(r.Cells["Invoice No"].Value) == keepInvoice) { _invoices.CurrentCell = r.Cells["Invoice No"]; break; }
            }
            finally { _loading = false; }
            LoadItems();
        });
    }

    // ------------------------------------------------------------ items of the selected invoice
    private void LoadItems()
    {
        if (_invoices.CurrentRow == null || _invoices.CurrentRow.Index < 0)
        {
            _items.DataSource = null;
            _itemsTitle.Text = "Items in the selected invoice";
            _summary.Text = _invoices.Rows.Count == 0 ? "No invoices found." : "";
            return;
        }
        var inv = Conv.Str(_invoices.CurrentRow.Cells["Invoice No"].Value);
        Ui.Try(() =>
        {
            _items.DataSource = Db.Query(@"SELECT si.Id AS [Line Id], p.ProductId AS [Product ID], p.SKU, p.ProductName AS [Product Name],
                        si.Quantity AS [Sold Qty], ISNULL(r.Qty, 0) AS [Returned Qty], si.Quantity - ISNULL(r.Qty, 0) AS [Can Return],
                        si.UnitPrice AS [Unit Price], si.DiscountAmount AS [Discount], si.LineTotal AS [Line Total]
                    FROM SaleItems si JOIN Products p ON p.ProductId = si.ProductId
                    OUTER APPLY (SELECT SUM(Quantity) AS Qty FROM SalesReturnItems WHERE SaleItemId = si.Id) r
                    WHERE si.InvoiceNumber = @i ORDER BY si.Id", ("@i", inv));
            _itemsTitle.Text = $"Items in invoice {inv}  -  double-click an item (or click Return Item) to return it";
            var row = _invoices.CurrentRow;
            _summary.Text = $"{inv}   |   Customer: {Conv.Str(row.Cells["Customer"].Value)}   |   Net total: Rs. {Ui.Money(Conv.Dec(row.Cells["Net Total"].Value))}" +
                            $"   |   Payment: {Conv.Str(row.Cells["Payment"].Value)}";
        });
    }

    // ------------------------------------------------------------ return flow
    private void ReturnSelected()
    {
        if (_invoices.CurrentRow == null) { Ui.Warn("Select an invoice first."); return; }
        if (_items.CurrentRow == null || _items.CurrentRow.Index < 0) { Ui.Warn("Select the item to return."); return; }
        var inv = Conv.Str(_invoices.CurrentRow.Cells["Invoice No"].Value);
        var lineId = Conv.Int(_items.CurrentRow.Cells["Line Id"].Value);
        if (Conv.Int(_items.CurrentRow.Cells["Can Return"].Value) <= 0) { Ui.Warn("This item has already been fully returned."); return; }

        var saleDate = Convert.ToDateTime(_invoices.CurrentRow.Cells["Date"].Value);
        if ((DateTime.Today - saleDate.Date).TotalDays > 7 &&
            !Ui.Confirm($"Invoice {inv} is older than 7 days. Continue with the return?")) return;

        var info = Ui.TryGet(() => ReturnInfo.Load(null, lineId));
        if (info == null) return;

        using var dlg = new ReturnItemDialog(inv, info);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        string message = null;
        var ok = Ui.Try(() =>
        {
            Db.Transaction(tx =>
            {
                // read again inside the transaction so two cashiers cannot return the same item twice
                var cur = ReturnInfo.Load(tx, lineId);
                if (dlg.Qty <= 0 || dlg.Qty > cur.CanReturn)
                    throw new BusinessException($"Only {cur.CanReturn} can be returned now (already returned {cur.AlreadyQty}).");
                var refund = cur.RefundFor(dlg.Qty);
                var creditPart = Math.Min(refund, cur.CreditRoom);
                var cash = refund - creditPart;
                var rn = IdGenerator.SalesReturn(tx);

                tx.Execute(@"INSERT INTO SalesReturns (ReturnNumber, ReturnDate, InvoiceNumber, CustomerId, TotalAmount, CreditReduced, CashRefund, Reason, UserId)
                             VALUES (@n, GETDATE(), @i, @c, @t, @cr, @ca, @r, @u)",
                    ("@n", rn), ("@i", cur.InvoiceNumber), ("@c", cur.CustomerId), ("@t", refund), ("@cr", creditPart), ("@ca", cash),
                    ("@r", Conv.DbNullIfEmpty(dlg.Reason)), ("@u", Session.User.UserId));
                tx.Execute(@"INSERT INTO SalesReturnItems (ReturnNumber, SaleItemId, ProductId, Quantity, UnitPrice, CostPrice, LineTotal)
                             VALUES (@n, @s, @p, @q, @up, @cp, @lt)",
                    ("@n", rn), ("@s", lineId), ("@p", cur.ProductId), ("@q", dlg.Qty),
                    ("@up", Math.Round(refund / dlg.Qty, 2)), ("@cp", cur.CostPrice), ("@lt", refund));
                tx.Execute("UPDATE Products SET CurrentStock = CurrentStock + @q, UpdatedAt = GETDATE() WHERE ProductId = @p",
                    ("@p", cur.ProductId), ("@q", dlg.Qty));
                Repo.LogStock(tx, cur.ProductId, "SALE_RETURN", dlg.Qty, rn);
                if (creditPart > 0)
                    tx.Execute("UPDATE Customers SET OutstandingBalance = OutstandingBalance - @a WHERE CustomerId = @c",
                        ("@a", creditPart), ("@c", cur.CustomerId));

                message = $"Return {rn} saved.\n\n{cur.ProductName} x {dlg.Qty} added back to stock.\n" +
                          $"Return value: Rs. {Ui.Money(refund)}\n" +
                          (cash > 0 ? $"Refund to customer (cash): Rs. {Ui.Money(cash)}\n" : "") +
                          (creditPart > 0 ? $"Deducted from customer's credit balance: Rs. {Ui.Money(creditPart)}\n" : "");
            });
        });
        if (!ok) return;
        Ui.Info(message, "Return saved");
        LoadInvoices(inv);
    }

    private void ShowHistory()
    {
        Ui.Try(() =>
        {
            var dt = Db.Query(@"SELECT TOP 500 sr.ReturnNumber AS [Return No], sr.ReturnDate AS [Date], sr.InvoiceNumber AS [Invoice No],
                        c.CustomerName AS [Customer], p.ProductName AS [Product], ri.Quantity AS [Qty], ri.LineTotal AS [Return Value],
                        sr.CashRefund AS [Cash Refund], sr.CreditReduced AS [Credit Reduced], sr.Reason AS [Reason], u.FullName AS [Done By]
                    FROM SalesReturns sr
                    JOIN SalesReturnItems ri ON ri.ReturnNumber = sr.ReturnNumber
                    JOIN Products p ON p.ProductId = ri.ProductId
                    JOIN Customers c ON c.CustomerId = sr.CustomerId
                    JOIN Users u ON u.UserId = sr.UserId
                    ORDER BY sr.ReturnDate DESC, sr.ReturnNumber DESC");
            using var f = new Form();
            Ui.StyleForm(f, "Sales Return History", 1250, 560);
            var grid = Ui.Grid();
            grid.DataSource = dt;
            var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12), BackColor = Theme.Background };
            pad.Controls.Add(grid);
            f.Controls.Add(pad);
            f.ShowDialog(this);
        });
    }

    // ------------------------------------------------------------ refund calculation
    /// <summary>Everything needed to work out how much can be returned and how much is refunded for one sale line.</summary>
    internal sealed class ReturnInfo
    {
        public string InvoiceNumber, CustomerId, ProductId, ProductName;
        public int Sold, AlreadyQty;
        public decimal AlreadyAmount, LineNet, CostPrice, CreditRoom;
        public int CanReturn => Sold - AlreadyQty;

        /// <summary>Refund value for qty units = share of the line after item and bill discounts.</summary>
        public decimal RefundFor(int qty)
        {
            if (qty <= 0 || qty > CanReturn) return 0m;
            if (qty == CanReturn) return LineNet - AlreadyAmount;          // last units: no rounding left-overs
            return Math.Round(LineNet * qty / Sold, 2);
        }

        public static ReturnInfo Load(DbTx tx, int lineId)
        {
            var hint = tx != null ? " WITH (UPDLOCK, HOLDLOCK)" : "";
            var sql = $@"SELECT si.InvoiceNumber, si.ProductId, p.ProductName, si.Quantity, si.CostPrice, si.LineTotal,
                                s.CustomerId, s.SubTotal, s.ItemDiscount, s.NetTotal, s.CreditAmount, s.Status,
                                ISNULL(r.Qty, 0) AS RQty, ISNULL(r.Amt, 0) AS RAmt
                         FROM SaleItems si
                         JOIN Sales s ON s.InvoiceNumber = si.InvoiceNumber
                         JOIN Products p ON p.ProductId = si.ProductId
                         OUTER APPLY (SELECT SUM(Quantity) AS Qty, SUM(LineTotal) AS Amt FROM SalesReturnItems{hint} WHERE SaleItemId = si.Id) r
                         WHERE si.Id = @id";
            var dt = tx != null ? tx.Query(sql, ("@id", lineId)) : Db.Query(sql, ("@id", lineId));
            if (dt.Rows.Count == 0) throw new BusinessException("Sale item not found.");
            var r = dt.Rows[0];
            if (Conv.Str(r["Status"]) != "Completed") throw new BusinessException("Only completed invoices can be returned.");

            var baseAmt = Conv.Dec(r["SubTotal"]) - Conv.Dec(r["ItemDiscount"]);
            var factor = baseAmt > 0 ? Conv.Dec(r["NetTotal"]) / baseAmt : 1m;
            var info = new ReturnInfo
            {
                InvoiceNumber = Conv.Str(r["InvoiceNumber"]),
                CustomerId = Conv.Str(r["CustomerId"]),
                ProductId = Conv.Str(r["ProductId"]),
                ProductName = Conv.Str(r["ProductName"]),
                Sold = Conv.Int(r["Quantity"]),
                AlreadyQty = Conv.Int(r["RQty"]),
                AlreadyAmount = Conv.Dec(r["RAmt"]),
                CostPrice = Conv.Dec(r["CostPrice"]),
                LineNet = Math.Round(Conv.Dec(r["LineTotal"]) * factor, 2)
            };

            // part of the refund that cancels credit the customer still owes for this invoice
            var csql = "SELECT ISNULL((SELECT SUM(CreditReduced) FROM SalesReturns WHERE InvoiceNumber = @i), 0) AS Reduced, " +
                       "ISNULL((SELECT OutstandingBalance FROM Customers WHERE CustomerId = @c), 0) AS Outstanding";
            var cp = new (string, object)[] { ("@i", info.InvoiceNumber), ("@c", info.CustomerId) };
            var cdt = tx != null ? tx.Query(csql, cp) : Db.Query(csql, cp);
            var reduced = Conv.Dec(cdt.Rows[0]["Reduced"]);
            var outstanding = Conv.Dec(cdt.Rows[0]["Outstanding"]);
            info.CreditRoom = Math.Max(0m, Math.Min(outstanding, Conv.Dec(r["CreditAmount"]) - reduced));
            return info;
        }
    }

    // ------------------------------------------------------------ pop-up
    private sealed class ReturnItemDialog : Form
    {
        private readonly ReturnInfo _info;
        private readonly TextBox _qty = Ui.IntBox();
        private readonly ComboBox _reason = Ui.Combo(true);
        private readonly TextBox _note = Ui.Txt(false, 150);
        private readonly Label _refund = Ui.Lbl("", Theme.F(13f, FontStyle.Bold), Theme.Accent);
        private readonly Label _split = Ui.Lbl("", Theme.Small, Theme.Muted);

        public int Qty { get; private set; }
        public string Reason { get; private set; }

        public ReturnItemDialog(string invoice, ReturnInfo info)
        {
            _info = info;
            Ui.StyleDialog(this, "Return Item", 500, 460);

            var t = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2 };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var row = 0;
            void Add(string label, Control c)
            {
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                t.Controls.Add(Ui.Lbl(label, Theme.BodyBold), 0, row);
                t.Controls.Add(c, 1, row);
                row++;
            }
            Add("Invoice", Ui.Lbl(invoice, Theme.Body));
            Add("Product", Ui.Lbl(info.ProductName, Theme.BodyBold));
            Add("Sold / Returned", Ui.Lbl($"{info.Sold} sold,  {info.AlreadyQty} already returned", Theme.Body));
            Add("Can return", Ui.Lbl(info.CanReturn.ToString(), Theme.BodyBold, Theme.Success));
            _qty.Width = 90; _qty.Anchor = AnchorStyles.Left; _qty.Text = "1";
            Add("Return Qty *", _qty);
            _reason.Items.AddRange(new object[]
            {
                "Not working / defective", "Wrong item given", "Wrong model - does not fit", "Customer changed mind", "Damaged", "Other"
            });
            _reason.SelectedIndex = 0;
            Add("Reason *", _reason);
            Add("Note", _note);
            Add("Return value", _refund);
            Add("", _split);

            var ok = Ui.Btn("Confirm Return", Theme.Danger, (s, e) => Confirm(), 150, 38);
            var cancel = Ui.Btn("Cancel", Theme.Neutral, (s, e) => DialogResult = DialogResult.Cancel, 100, 38);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Height = 50 };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(buttons, 0, row);
            t.SetColumnSpan(buttons, 2);

            Controls.Add(t);
            AcceptButton = ok;
            CancelButton = cancel;
            _qty.TextChanged += (s, e) => Recalc();
            Shown += (s, e) => { _qty.Focus(); _qty.SelectAll(); Recalc(); };
        }

        private void Recalc()
        {
            var q = Conv.Int(_qty.Text);
            var total = _info.RefundFor(q);
            _refund.Text = "Rs. " + Ui.Money(total);
            var credit = Math.Min(total, _info.CreditRoom);
            _split.Text = total <= 0 ? "" :
                $"Cash refund: Rs. {Ui.Money(total - credit)}" + (credit > 0 ? $"     Deducted from customer's credit: Rs. {Ui.Money(credit)}" : "");
        }

        private void Confirm()
        {
            var q = Conv.Int(_qty.Text);
            if (q <= 0 || q > _info.CanReturn) { Ui.Warn($"Enter a quantity between 1 and {_info.CanReturn}."); _qty.Focus(); return; }
            if (string.IsNullOrWhiteSpace(_reason.Text)) { Ui.Warn("Please select or type the reason."); _reason.Focus(); return; }
            var total = _info.RefundFor(q);
            if (!Ui.Confirm($"Return {q} x {_info.ProductName}?\n\nReturn value: Rs. {Ui.Money(total)}\nThe item will be added back to stock.")) return;
            Qty = q;
            Reason = _reason.Text.Trim() + (string.IsNullOrWhiteSpace(_note.Text) ? "" : " - " + _note.Text.Trim());
            DialogResult = DialogResult.OK;
        }
    }
}