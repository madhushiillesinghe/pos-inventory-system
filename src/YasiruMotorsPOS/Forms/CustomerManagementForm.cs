namespace YasiruMotorsPOS.Forms;

/// <summary>08 - Customer management (with credit limit and outstanding balance).</summary>
public class CustomerManagementForm : MasterFormBase
{
    private readonly TextBox _id = Ui.Txt(true);
    private readonly TextBox _name = Ui.Txt(false, 150);
    private readonly TextBox _phone = Ui.Txt(false, 20);
    private readonly TextBox _whatsapp = Ui.Txt(false, 20);
    private readonly TextBox _address = Ui.Txt(false, 250);
    private readonly TextBox _creditLimit = Ui.MoneyBox();
    private readonly TextBox _outstanding = Ui.Txt(true);
    private readonly CheckBox _sameAsPhone = new CheckBox { Text = "WhatsApp same as phone", AutoSize = true };

    /// <summary>ID of the customer last saved (used when opened from the POS screen).</summary>
    public string LastSavedId { get; private set; }

    public CustomerManagementForm() : base("Customer Management", "Customers, credit limits and outstanding balances", 2, "Search name / phone")
    {
        Fields.Add("Customer ID", _id, true);
        Fields.Add("Customer Name", _name, true);
        Fields.Add("Phone Number", _phone, true);
        Fields.Add("WhatsApp Number", _whatsapp);
        Fields.Add("Address", _address, false, 2);
        Fields.Add("Credit Limit (Rs.)", _creditLimit);
        Fields.Add("Outstanding (Rs.)", _outstanding);
        Fields.Add("", _sameAsPhone);
        _outstanding.TextAlign = HorizontalAlignment.Right;
        _sameAsPhone.CheckedChanged += (s, e) => { if (_sameAsPhone.Checked) _whatsapp.Text = _phone.Text; };
        _phone.TextChanged += (s, e) => { if (_sameAsPhone.Checked) _whatsapp.Text = _phone.Text; };

        AddButton("Receive Payment", Theme.Purple, (s, e) => ReceivePayment(), 140);
        AddButton("Customer History", Theme.Teal, (s, e) => ShowHistory(), 140);
        // credit limits are an Admin decision
        _creditLimit.ReadOnly = !Session.IsAdmin;
    }

    protected override string KeyColumn => "Customer ID";

    protected override DataTable LoadData(string search) => Db.Query(
        @"SELECT CustomerId AS [Customer ID], CustomerName AS [Customer Name], PhoneNumber AS Phone, WhatsAppNumber AS WhatsApp,
                 Address, CreditLimit AS [Credit Limit], OutstandingBalance AS [Outstanding]
          FROM Customers
          WHERE IsActive = 1 AND CustomerId <> 'C0000'
            AND (@s = '' OR CustomerName LIKE @l OR PhoneNumber LIKE @l OR CustomerId LIKE @l)
          ORDER BY CustomerName", ("@s", search), ("@l", "%" + Repo.EscapeLike(search) + "%"));

    protected override void ClearFields()
    {
        _id.Text = IdGenerator.Customer();
        foreach (var t in new[] { _name, _phone, _whatsapp, _address }) t.Clear();
        _creditLimit.Text = "0.00";
        _outstanding.Text = "0.00";
        _sameAsPhone.Checked = false;
        _name.Focus();
    }

    protected override void LoadRecord(string id)
    {
        var r = Db.Row("SELECT * FROM Customers WHERE CustomerId = @id", ("@id", id));
        if (r == null) return;
        _sameAsPhone.Checked = false;
        _id.Text = Conv.Str(r["CustomerId"]);
        _name.Text = Conv.Str(r["CustomerName"]);
        _phone.Text = Conv.Str(r["PhoneNumber"]);
        _whatsapp.Text = Conv.Str(r["WhatsAppNumber"]);
        _address.Text = Conv.Str(r["Address"]);
        _creditLimit.Text = Conv.Dec(r["CreditLimit"]).ToString("0.00", CultureInfo.InvariantCulture);
        _outstanding.Text = Ui.Money(Conv.Dec(r["OutstandingBalance"]));
    }

    private bool ValidateInput()
    {
        var v = new ValidationList();
        v.Required(_name, "Customer Name");
        v.Required(_phone, "Phone Number");
        if (_phone.Text.Trim().Length > 0 && !Validators.IsPhone(_phone.Text)) v.Add(_phone, "Phone Number is not valid (9-12 digits).");
        if (_whatsapp.Text.Trim().Length > 0 && !Validators.IsPhone(_whatsapp.Text)) v.Add(_whatsapp, "WhatsApp Number is not valid.");
        if (!Validators.TryMoney(_creditLimit.Text, out _)) v.Add(_creditLimit, "Credit Limit is not valid.");
        var dup = Db.Int("SELECT COUNT(*) FROM Customers WHERE PhoneNumber = @p AND CustomerId <> @id AND IsActive = 1",
            ("@p", Validators.CleanPhone(_phone.Text)), ("@id", _id.Text));
        if (dup > 0) v.Add(_phone, "Another customer already uses this phone number.");
        return v.Ok;
    }

    protected override bool Insert()
    {
        if (!ValidateInput()) return false;
        LastSavedId = Db.Transaction(tx =>
        {
            var id = IdGenerator.Customer(tx);
            tx.Execute(@"INSERT INTO Customers (CustomerId, CustomerName, PhoneNumber, WhatsAppNumber, Address, CreditLimit)
                         VALUES (@id, @n, @p, @w, @a, @c)",
                ("@id", id), ("@n", _name.Text.Trim()), ("@p", Validators.CleanPhone(_phone.Text)),
                ("@w", Conv.DbNullIfEmpty(Validators.CleanPhone(_whatsapp.Text))), ("@a", Conv.DbNullIfEmpty(_address.Text)),
                ("@c", Validators.Money(_creditLimit.Text)));
            return id;
        });
        return true;
    }

    protected override bool UpdateRecord()
    {
        if (!ValidateInput()) return false;
        Db.Execute(@"UPDATE Customers SET CustomerName = @n, PhoneNumber = @p, WhatsAppNumber = @w, Address = @a, CreditLimit = @c
                     WHERE CustomerId = @id",
            ("@id", EditingId), ("@n", _name.Text.Trim()), ("@p", Validators.CleanPhone(_phone.Text)),
            ("@w", Conv.DbNullIfEmpty(Validators.CleanPhone(_whatsapp.Text))), ("@a", Conv.DbNullIfEmpty(_address.Text)),
            ("@c", Validators.Money(_creditLimit.Text)));
        LastSavedId = EditingId;
        return true;
    }

    protected override bool DeleteRecord()
    {
        var outstanding = Db.Dec("SELECT OutstandingBalance FROM Customers WHERE CustomerId = @id", ("@id", EditingId));
        if (outstanding > 0) throw new BusinessException($"This customer still owes Rs. {Ui.Money(outstanding)}. Settle the balance before deleting.");
        var used = Db.Int("SELECT (SELECT COUNT(*) FROM Sales WHERE CustomerId = @id) + (SELECT COUNT(*) FROM CustomerPayments WHERE CustomerId = @id) + (SELECT COUNT(*) FROM HeldBills WHERE CustomerId = @id)", ("@id", EditingId));
        if (used > 0)
        {
            Db.Execute("UPDATE Customers SET IsActive = 0 WHERE CustomerId = @id", ("@id", EditingId));
            Ui.Info("This customer has sales history, so it was hidden (deactivated) instead of deleted.");
        }
        else
        {
            Db.Execute("DELETE FROM Customers WHERE CustomerId = @id", ("@id", EditingId));
            Ui.Info("Customer deleted.");
        }
        return true;
    }

    private void ReceivePayment()
    {
        if (!IsEditing) { Ui.Warn("Select a customer from the list first."); return; }
        var bal = Db.Dec("SELECT OutstandingBalance FROM Customers WHERE CustomerId = @id", ("@id", EditingId));
        using var d = new PaymentEntryDialog(false, EditingId, _name.Text, bal);
        if (d.ShowDialog(this) == DialogResult.OK) { RefreshGrid(); Ui.Try(() => LoadRecord(EditingId)); }
    }

    private void ShowHistory()
    {
        if (!IsEditing) { Ui.Warn("Select a customer from the list first."); return; }
        var dt = Db.Query(@"
            SELECT * FROM (
              SELECT SaleDate AS [Date], 'Sale' AS [Type], InvoiceNumber AS [Reference], BikeNumber AS [Bike No],
                     NetTotal AS [Bill Total], CreditAmount AS [Credit Added], CAST(0 AS DECIMAL(18,2)) AS [Paid Back]
              FROM Sales WHERE CustomerId = @id AND Status = 'Completed'
              UNION ALL
              SELECT PaymentDate, 'Payment - ' + Method, ISNULL(Remarks, ''), '', 0, 0, Amount FROM CustomerPayments WHERE CustomerId = @id
            ) x ORDER BY [Date] DESC", ("@id", EditingId));
        using var f = new GridViewerForm("Customer History - " + _name.Text, dt);
        f.ShowDialog(this);
    }
}
