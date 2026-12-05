namespace YasiruMotorsPOS.Forms;

/// <summary>05 - Supplier management.</summary>
public class SupplierManagementForm : MasterFormBase
{
    private readonly TextBox _id = Ui.Txt(true);
    private readonly TextBox _name = Ui.Txt(false, 150);
    private readonly TextBox _contact = Ui.Txt(false, 100);
    private readonly TextBox _phone = Ui.Txt(false, 20);
    private readonly TextBox _whatsapp = Ui.Txt(false, 20);
    private readonly TextBox _address = Ui.Txt(false, 250);
    private readonly TextBox _email = Ui.Txt(false, 100);
    private readonly CheckBox _sameAsPhone = new CheckBox { Text = "Same as phone", AutoSize = true };

    public SupplierManagementForm() : base("Supplier Management", "Manage spare-part suppliers and their payables", 2, "Search name / phone")
    {
        Fields.Add("Supplier ID", _id, true);
        Fields.Add("Supplier Name", _name, true);
        Fields.Add("Contact Person", _contact);
        Fields.Add("Phone Number", _phone, true);
        Fields.Add("WhatsApp Number", _whatsapp);
        Fields.Add("", _sameAsPhone);
        Fields.Add("Address", _address, false, 2);
        Fields.Add("Email", _email);
        _sameAsPhone.CheckedChanged += (s, e) => { if (_sameAsPhone.Checked) _whatsapp.Text = _phone.Text; };
        _phone.TextChanged += (s, e) => { if (_sameAsPhone.Checked) _whatsapp.Text = _phone.Text; };

        AddButton("Pay Supplier", Theme.Purple, (s, e) => PaySupplier(), 130);
        AddButton("Supplier History", Theme.Teal, (s, e) => ShowHistory(), 140);
    }

    protected override string KeyColumn => "Supplier ID";

    protected override DataTable LoadData(string search) => Db.Query(
        @"SELECT s.SupplierId AS [Supplier ID], s.SupplierName AS [Supplier Name], s.ContactPerson AS [Contact Person],
                 s.PhoneNumber AS Phone, s.WhatsAppNumber AS WhatsApp, s.Email, s.Address,
                 b.TotalPurchases AS [Total Purchases], b.Payable AS [Payable Balance]
          FROM Suppliers s JOIN vw_SupplierBalance b ON b.SupplierId = s.SupplierId
          WHERE s.IsActive = 1 AND (@s = '' OR s.SupplierName LIKE @l OR s.PhoneNumber LIKE @l OR s.SupplierId LIKE @l OR s.ContactPerson LIKE @l)
          ORDER BY s.SupplierName", ("@s", search), ("@l", "%" + Repo.EscapeLike(search) + "%"));

    protected override void ClearFields()
    {
        _id.Text = IdGenerator.Supplier();
        foreach (var t in new[] { _name, _contact, _phone, _whatsapp, _address, _email }) t.Clear();
        _sameAsPhone.Checked = false;
        _name.Focus();
    }

    protected override void LoadRecord(string id)
    {
        var r = Db.Row("SELECT * FROM Suppliers WHERE SupplierId = @id", ("@id", id));
        if (r == null) return;
        _sameAsPhone.Checked = false;
        _id.Text = Conv.Str(r["SupplierId"]);
        _name.Text = Conv.Str(r["SupplierName"]);
        _contact.Text = Conv.Str(r["ContactPerson"]);
        _phone.Text = Conv.Str(r["PhoneNumber"]);
        _whatsapp.Text = Conv.Str(r["WhatsAppNumber"]);
        _address.Text = Conv.Str(r["Address"]);
        _email.Text = Conv.Str(r["Email"]);
    }

    private bool ValidateInput()
    {
        var v = new ValidationList();
        v.Required(_name, "Supplier Name");
        v.Required(_phone, "Phone Number");
        if (_phone.Text.Trim().Length > 0 && !Validators.IsPhone(_phone.Text)) v.Add(_phone, "Phone Number is not valid (9-12 digits).");
        if (_whatsapp.Text.Trim().Length > 0 && !Validators.IsPhone(_whatsapp.Text)) v.Add(_whatsapp, "WhatsApp Number is not valid.");
        if (_email.Text.Trim().Length > 0 && !Validators.IsEmail(_email.Text)) v.Add(_email, "Email is not valid.");
        return v.Ok;
    }

    private (string, object)[] Params(string id) => new (string, object)[]
    {
        ("@id", id), ("@n", _name.Text.Trim()), ("@c", Conv.DbNullIfEmpty(_contact.Text)),
        ("@p", Validators.CleanPhone(_phone.Text)), ("@w", Conv.DbNullIfEmpty(Validators.CleanPhone(_whatsapp.Text))),
        ("@a", Conv.DbNullIfEmpty(_address.Text)), ("@e", Conv.DbNullIfEmpty(_email.Text))
    };

    protected override bool Insert()
    {
        if (!ValidateInput()) return false;
        Db.Transaction(tx =>
        {
            var id = IdGenerator.Supplier(tx);
            tx.Execute(@"INSERT INTO Suppliers (SupplierId, SupplierName, ContactPerson, PhoneNumber, WhatsAppNumber, Address, Email)
                         VALUES (@id, @n, @c, @p, @w, @a, @e)", Params(id));
        });
        return true;
    }

    protected override bool UpdateRecord()
    {
        if (!ValidateInput()) return false;
        Db.Execute(@"UPDATE Suppliers SET SupplierName = @n, ContactPerson = @c, PhoneNumber = @p, WhatsAppNumber = @w,
                     Address = @a, Email = @e WHERE SupplierId = @id", Params(EditingId));
        return true;
    }

    protected override bool DeleteRecord()
    {
        var used = Db.Int("SELECT (SELECT COUNT(*) FROM GRN WHERE SupplierId = @id) + (SELECT COUNT(*) FROM SupplierPayments WHERE SupplierId = @id) + (SELECT COUNT(*) FROM PurchaseReturns WHERE SupplierId = @id)", ("@id", EditingId));
        if (used > 0)
        {
            Db.Execute("UPDATE Suppliers SET IsActive = 0 WHERE SupplierId = @id", ("@id", EditingId));
            Ui.Info("This supplier has GRN/payment history, so it was hidden (deactivated) instead of deleted.");
        }
        else
        {
            Db.Execute("DELETE FROM Suppliers WHERE SupplierId = @id", ("@id", EditingId));
            Ui.Info("Supplier deleted.");
        }
        return true;
    }

    private void PaySupplier()
    {
        if (!IsEditing) { Ui.Warn("Select a supplier from the list first."); return; }
        var payable = Db.Dec("SELECT Payable FROM vw_SupplierBalance WHERE SupplierId = @id", ("@id", EditingId));
        using var d = new PaymentEntryDialog(true, EditingId, _name.Text, payable);
        if (d.ShowDialog(this) == DialogResult.OK) RefreshGrid();
    }

    private void ShowHistory()
    {
        if (!IsEditing) { Ui.Warn("Select a supplier from the list first."); return; }
        var dt = Db.Query(@"
            SELECT * FROM (
              SELECT GRNDate AS [Date], 'GRN' AS [Type], GRNNumber AS [Reference], TotalAmount AS [Debit (Purchase)], PaidAmount AS [Credit (Paid / Return)]
              FROM GRN WHERE SupplierId = @id
              UNION ALL
              SELECT PaymentDate, 'Payment - ' + Method, ISNULL(Remarks, ''), 0, Amount FROM SupplierPayments WHERE SupplierId = @id
              UNION ALL
              SELECT ReturnDate, 'Purchase Return', ReturnNumber, 0, TotalAmount FROM PurchaseReturns WHERE SupplierId = @id
            ) x ORDER BY [Date] DESC", ("@id", EditingId));
        using var f = new GridViewerForm("Supplier History - " + _name.Text, dt);
        f.ShowDialog(this);
    }
}
