namespace YasiruMotorsPOS.Forms;

/// <summary>Records a supplier payment (money out) or a customer credit settlement (money in).</summary>
public class PaymentEntryDialog : Form
{
    private readonly TextBox _amount = Ui.MoneyBox();
    private readonly ComboBox _method = Ui.Combo();
    private readonly TextBox _remarks = Ui.Txt(false, 250);
    private readonly decimal _balance;
    private readonly bool _supplier;
    private readonly string _partyId;

    public PaymentEntryDialog(bool supplier, string partyId, string partyName, decimal balance)
    {
        _supplier = supplier; _partyId = partyId; _balance = balance;
        Ui.StyleDialog(this, supplier ? "Pay Supplier" : "Receive Customer Payment", 460, 330);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(Ui.Lbl(partyName, Theme.H2));
        root.Controls.Add(Ui.Lbl((supplier ? "Payable balance: Rs. " : "Outstanding balance: Rs. ") + Ui.Money(balance),
            Theme.BodyBold, balance > 0 ? Theme.Danger : Theme.Success));
        var f = new FieldLayout(1, 110);
        f.Add("Amount (Rs.)", _amount, true);
        f.Add("Method", _method, true);
        f.Add("Remarks", _remarks);
        root.Controls.Add(f);
        _method.Items.AddRange(Constants.PayOutMethods);
        _method.SelectedIndex = 0;
        if (balance > 0) _amount.Text = balance.ToString("0.00", CultureInfo.InvariantCulture);

        var ok = Ui.Btn("Save Payment", Theme.Success, (s, e) => SavePayment(), 130);
        var cancel = Ui.Btn("Cancel", Theme.Neutral, (s, e) => DialogResult = DialogResult.Cancel, 90);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        root.Controls.Add(buttons);
        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void SavePayment()
    {
        var amount = Validators.Money(_amount.Text);
        if (amount <= 0) { Ui.Warn("Enter a valid amount."); _amount.Focus(); return; }
        if (amount > _balance && !Ui.Confirm($"Amount is more than the balance (Rs. {Ui.Money(_balance)}). Continue?")) return;

        var ok = Ui.Try(() =>
        {
            if (_supplier)
            {
                Db.Execute(@"INSERT INTO SupplierPayments (SupplierId, Amount, Method, Remarks, UserId)
                             VALUES (@id, @a, @m, @r, @u)",
                    ("@id", _partyId), ("@a", amount), ("@m", _method.Text), ("@r", Conv.DbNullIfEmpty(_remarks.Text)), ("@u", Session.User.UserId));
            }
            else
            {
                Db.Transaction(tx =>
                {
                    tx.Execute(@"INSERT INTO CustomerPayments (CustomerId, Amount, Method, Remarks, UserId)
                                 VALUES (@id, @a, @m, @r, @u)",
                        ("@id", _partyId), ("@a", amount), ("@m", _method.Text), ("@r", Conv.DbNullIfEmpty(_remarks.Text)), ("@u", Session.User.UserId));
                    tx.Execute("UPDATE Customers SET OutstandingBalance = OutstandingBalance - @a WHERE CustomerId = @id",
                        ("@id", _partyId), ("@a", amount));
                });
            }
        });
        if (ok)
        {
            Ui.Info("Payment saved.");
            DialogResult = DialogResult.OK;
        }
    }
}
