namespace YasiruMotorsPOS.Forms;

/// <summary>Item or bill discount, as an amount or a percentage.</summary>
public class DiscountDialog : Form
{
    private readonly RadioButton _item = new RadioButton { Text = "Selected item", AutoSize = true };
    private readonly RadioButton _bill = new RadioButton { Text = "Whole bill", AutoSize = true };
    private readonly RadioButton _amount = new RadioButton { Text = "Amount (Rs.)", AutoSize = true, Checked = true };
    private readonly RadioButton _percent = new RadioButton { Text = "Percentage (%)", AutoSize = true };
    private readonly TextBox _value = Ui.MoneyBox();
    private readonly Label _preview = Ui.Lbl("", Theme.BodyBold, Theme.Primary);
    private readonly decimal _itemBase, _billBase;

    public bool IsBillDiscount => _bill.Checked;
    public decimal DiscountAmount { get; private set; }

    /// <param name="itemBase">qty x price of the selected item (0 if nothing selected)</param>
    /// <param name="billBase">subtotal minus item discounts</param>
    public DiscountDialog(string itemName, decimal itemBase, decimal billBase, bool billDefault)
    {
        _itemBase = itemBase; _billBase = billBase;
        Ui.StyleDialog(this, "Apply Discount", 440, 340);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var g1 = new GroupBox { Text = "Apply to", Dock = DockStyle.Fill, Height = 60, Font = Theme.Body };
        g1.Controls.Add(Ui.Flow(_item, _bill));
        var g2 = new GroupBox { Text = "Discount type", Dock = DockStyle.Fill, Height = 60, Font = Theme.Body };
        g2.Controls.Add(Ui.Flow(_amount, _percent));
        root.Controls.Add(g1);
        root.Controls.Add(g2);
        var f = new FieldLayout(1, 90);
        f.Add("Value", _value, true);
        root.Controls.Add(f);
        root.Controls.Add(_preview);
        if (itemBase <= 0) { _item.Enabled = false; billDefault = true; }
        _item.Text = itemBase > 0 ? "Selected item: " + (itemName.Length > 25 ? itemName.Substring(0, 25) + "..." : itemName) : "Selected item";
        (billDefault ? _bill : _item).Checked = true;

        var ok = Ui.Btn("Apply", Theme.Success, (s, e) => Apply(), 100);
        var cancel = Ui.Btn("Cancel", Theme.Neutral, (s, e) => DialogResult = DialogResult.Cancel, 90);
        var bar = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        bar.Controls.Add(cancel); bar.Controls.Add(ok);
        root.Controls.Add(bar);
        Controls.Add(root);
        AcceptButton = ok; CancelButton = cancel;
        foreach (var r in new[] { _item, _bill, _amount, _percent }) r.CheckedChanged += (s, e) => Preview();
        _value.TextChanged += (s, e) => Preview();
        Shown += (s, e) => _value.Focus();
        Preview();
    }

    private decimal Base => _bill.Checked ? _billBase : _itemBase;

    private decimal Compute()
    {
        var v = Validators.Money(_value.Text);
        return Math.Round(_percent.Checked ? Base * v / 100m : v, 2);
    }

    private void Preview() => _preview.Text = $"Discount: Rs. {Ui.Money(Compute())}   (of Rs. {Ui.Money(Base)})";

    private void Apply()
    {
        if (_percent.Checked && Validators.Money(_value.Text) > 100) { Ui.Warn("Percentage cannot be more than 100."); return; }
        var d = Compute();
        if (d > Base) { Ui.Warn("Discount cannot be more than Rs. " + Ui.Money(Base)); return; }
        DiscountAmount = d;
        DialogResult = DialogResult.OK;
    }
}

public sealed class SplitPayment
{
    public decimal Cash, Card, Bank, Credit;
    public string CardRef, BankRef;
    public decimal Total => Cash + Card + Bank + Credit;
}

/// <summary>Pay one bill with several methods (Cash + Card + Bank Transfer + Credit).</summary>
public class SplitPaymentDialog : Form
{
    private readonly TextBox _cash = Ui.MoneyBox(), _card = Ui.MoneyBox(), _bank = Ui.MoneyBox(), _credit = Ui.MoneyBox();
    private readonly TextBox _cardRef = Ui.Txt(false, 60), _bankRef = Ui.Txt(false, 60);
    private readonly Label _status = Ui.Lbl("", Theme.H3);
    private readonly decimal _net;
    private readonly bool _creditAllowed;
    public SplitPayment Result { get; private set; }

    public SplitPaymentDialog(decimal net, bool creditAllowed, SplitPayment previous)
    {
        _net = net; _creditAllowed = creditAllowed;
        Ui.StyleDialog(this, "Split Payment", 480, 440);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(Ui.Lbl("Net Total: Rs. " + Ui.Money(net), Theme.H2, Theme.Accent));
        var f = new FieldLayout(1, 130);
        f.Add("Cash", _cash);
        f.Add("Card", _card);
        f.Add("Card Ref / Last 4", _cardRef);
        f.Add("Bank Transfer", _bank);
        f.Add("Bank Ref", _bankRef);
        f.Add("Credit (on account)", _credit);
        root.Controls.Add(f);
        root.Controls.Add(_status);
        if (!creditAllowed)
        {
            _credit.Enabled = false;
            root.Controls.Add(Ui.Lbl("Credit needs a registered customer (not Walk-in).", Theme.Small, Theme.Muted));
        }
        var ok = Ui.Btn("OK", Theme.Success, (s, e) => Accept(), 100);
        var cancel = Ui.Btn("Cancel", Theme.Neutral, (s, e) => DialogResult = DialogResult.Cancel, 90);
        var bar = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        bar.Controls.Add(cancel); bar.Controls.Add(ok);
        root.Controls.Add(bar);
        Controls.Add(root);
        AcceptButton = ok; CancelButton = cancel;
        if (previous != null)
        {
            _cash.Text = previous.Cash.ToString("0.00", CultureInfo.InvariantCulture);
            _card.Text = previous.Card.ToString("0.00", CultureInfo.InvariantCulture);
            _bank.Text = previous.Bank.ToString("0.00", CultureInfo.InvariantCulture);
            _credit.Text = previous.Credit.ToString("0.00", CultureInfo.InvariantCulture);
            _cardRef.Text = previous.CardRef; _bankRef.Text = previous.BankRef;
        }
        foreach (var t in new[] { _cash, _card, _bank, _credit }) t.TextChanged += (s, e) => ShowStatus();
        ShowStatus();
    }

    private SplitPayment Read() => new SplitPayment
    {
        Cash = Validators.Money(_cash.Text), Card = Validators.Money(_card.Text), Bank = Validators.Money(_bank.Text),
        Credit = _creditAllowed ? Validators.Money(_credit.Text) : 0, CardRef = _cardRef.Text.Trim(), BankRef = _bankRef.Text.Trim()
    };

    private void ShowStatus()
    {
        var p = Read();
        var diff = p.Total - _net;
        if (diff < 0) { _status.Text = "Remaining: Rs. " + Ui.Money(-diff); _status.ForeColor = Theme.Danger; }
        else { _status.Text = "Change (cash): Rs. " + Ui.Money(diff); _status.ForeColor = Theme.Success; }
    }

    private void Accept()
    {
        var p = Read();
        var nonCash = p.Card + p.Bank + p.Credit;
        if (p.Total < _net) { Ui.Warn("Total paid is less than the net total."); return; }
        if (nonCash > _net) { Ui.Warn("Card + Bank + Credit cannot be more than the net total (change is given only from cash)."); return; }
        if ((p.Card > 0 ? 1 : 0) + (p.Bank > 0 ? 1 : 0) + (p.Credit > 0 ? 1 : 0) + (p.Cash > 0 ? 1 : 0) < 2 &&
            !Ui.Confirm("Only one payment method is used. Continue?")) return;
        Result = p;
        DialogResult = DialogResult.OK;
    }
}

/// <summary>List of held bills to recall or delete.</summary>
public class RecallBillForm : Form
{
    private readonly DataGridView _grid = Ui.Grid();
    public int? SelectedHoldId { get; private set; }

    public RecallBillForm()
    {
        Ui.StyleDialog(this, "Recall Held Bill", 820, 480);
        var root = Ui.Root(this, SizeType.AutoSize, SizeType.Percent, SizeType.AutoSize);
        root.Controls.Add(Ui.Header("Held Bills", "Double-click a bill to recall it"), 0, 0);
        root.Controls.Add(Ui.Card(_grid, false, 0), 0, 1);
        var bar = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        bar.Controls.Add(Ui.Btn("Close", Theme.Neutral, (s, e) => DialogResult = DialogResult.Cancel, 90));
        bar.Controls.Add(Ui.Btn("Delete", Theme.Danger, (s, e) => DeleteHeld(), 90));
        bar.Controls.Add(Ui.Btn("Recall", Theme.Success, (s, e) => Pick(), 100));
        root.Controls.Add(bar, 0, 2);
        _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Pick(); };
        Load += (s, e) => LoadGrid();
    }

    private void LoadGrid() => Ui.Try(() => _grid.DataSource = Db.Query(@"
        SELECT h.HoldId AS [Hold No], h.HoldDate AS [Time], c.CustomerName AS Customer, h.BikeNumber AS [Bike No], h.Note,
               u.FullName AS Cashier, COUNT(i.Id) AS Items,
               ISNULL(SUM(i.Quantity * i.UnitPrice - i.DiscountAmount), 0) - h.BillDiscount AS [Total]
        FROM HeldBills h JOIN Customers c ON c.CustomerId = h.CustomerId JOIN Users u ON u.UserId = h.UserId
        LEFT JOIN HeldBillItems i ON i.HoldId = h.HoldId
        GROUP BY h.HoldId, h.HoldDate, c.CustomerName, h.BikeNumber, h.Note, u.FullName, h.BillDiscount
        ORDER BY h.HoldDate DESC"));

    private void Pick()
    {
        if (_grid.CurrentRow == null) return;
        SelectedHoldId = Conv.Int(_grid.CurrentRow.Cells["Hold No"].Value);
        DialogResult = DialogResult.OK;
    }

    private void DeleteHeld()
    {
        if (_grid.CurrentRow == null) return;
        if (!Ui.Confirm("Delete this held bill?")) return;
        var id = Conv.Int(_grid.CurrentRow.Cells["Hold No"].Value);
        if (Ui.Try(() => Db.Execute("DELETE FROM HeldBills WHERE HoldId = @id", ("@id", id)))) LoadGrid();
    }
}
