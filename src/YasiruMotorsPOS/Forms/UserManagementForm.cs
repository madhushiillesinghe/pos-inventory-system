namespace YasiruMotorsPOS.Forms;

/// <summary>02 - User management (Admin only).</summary>
public class UserManagementForm : MasterFormBase
{
    private readonly TextBox _id = Ui.Txt(true);
    private readonly TextBox _fullName = Ui.Txt(false, 100);
    private readonly TextBox _username = Ui.Txt(false, 50);
    private readonly TextBox _password = Ui.Txt(false, 100);
    private readonly ComboBox _role = Ui.Combo();
    private readonly TextBox _phone = Ui.Txt(false, 20);
    private readonly CheckBox _active = new CheckBox { Text = "Active", Checked = true, AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    private readonly Label _pwdHint = Ui.Lbl("", Theme.Small, Theme.Muted);

    public UserManagementForm() : base("User Management", "Create Admin and Cashier accounts", 2, "Search name / username")
    {
        _password.UseSystemPasswordChar = true;
        _role.Items.AddRange(new object[] { Roles.Admin, Roles.Cashier });
        Fields.Add("User ID", _id, true);
        Fields.Add("Full Name", _fullName, true);
        Fields.Add("Username", _username, true);
        Fields.Add("Password", _password, true);
        Fields.Add("Role", _role, true);
        Fields.Add("Phone", _phone);
        Fields.Add("Status", _active);
        Fields.Add("", _pwdHint);
        BtnNew.Text = "Add New";
    }

    protected override string KeyColumn => "User ID";

    protected override DataTable LoadData(string search) => Db.Query(
        @"SELECT UserId AS [User ID], FullName AS [Full Name], Username, Role, Phone,
                 CASE WHEN IsActive = 1 THEN 'Active' ELSE 'Disabled' END AS Status, LastLogin AS [Last Login]
          FROM Users
          WHERE @s = '' OR FullName LIKE @l OR Username LIKE @l OR UserId LIKE @l
          ORDER BY UserId", ("@s", search), ("@l", "%" + Repo.EscapeLike(search) + "%"));

    protected override void ClearFields()
    {
        _id.Text = IdGenerator.User();
        _fullName.Clear(); _username.Clear(); _password.Clear(); _phone.Clear();
        _role.SelectedItem = Roles.Cashier;
        _active.Checked = true;
        _pwdHint.Text = "Minimum 4 characters";
        _fullName.Focus();
    }

    protected override void LoadRecord(string id)
    {
        var r = Db.Row("SELECT * FROM Users WHERE UserId = @id", ("@id", id));
        if (r == null) return;
        _id.Text = Conv.Str(r["UserId"]);
        _fullName.Text = Conv.Str(r["FullName"]);
        _username.Text = Conv.Str(r["Username"]);
        _password.Clear();
        _role.SelectedItem = Conv.Str(r["Role"]);
        _phone.Text = Conv.Str(r["Phone"]);
        _active.Checked = Convert.ToBoolean(r["IsActive"]);
        _pwdHint.Text = "Leave password empty to keep the current password";
    }

    private bool ValidateInput(bool isNew)
    {
        var v = new ValidationList();
        v.Required(_fullName, "Full Name");
        v.Required(_username, "Username");
        if (isNew || _password.Text.Length > 0)
        {
            if (_password.Text.Length < 4) v.Add(_password, "Password must be at least 4 characters.");
        }
        if (_role.SelectedIndex < 0) v.Add(_role, "Please select a Role.");
        if (_phone.Text.Trim().Length > 0 && !Validators.IsPhone(_phone.Text)) v.Add(_phone, "Phone number is not valid.");
        if (_username.Text.Trim().Length > 0)
        {
            var exists = Db.Int("SELECT COUNT(*) FROM Users WHERE Username = @u AND UserId <> @id",
                ("@u", _username.Text.Trim()), ("@id", _id.Text));
            if (exists > 0) v.Add(_username, "This username is already taken.");
        }
        return v.Ok;
    }

    protected override bool Insert()
    {
        if (!ValidateInput(true)) return false;
        Db.Transaction(tx =>
        {
            var id = IdGenerator.User(tx);
            tx.Execute(@"INSERT INTO Users (UserId, FullName, Username, PasswordHash, Role, Phone, IsActive)
                         VALUES (@id, @n, @u, @p, @r, @ph, @a)",
                ("@id", id), ("@n", _fullName.Text.Trim()), ("@u", _username.Text.Trim()),
                ("@p", PasswordHasher.Hash(_password.Text)), ("@r", _role.SelectedItem.ToString()),
                ("@ph", Conv.DbNullIfEmpty(Validators.CleanPhone(_phone.Text))), ("@a", _active.Checked));
        });
        return true;
    }

    protected override bool UpdateRecord()
    {
        if (!ValidateInput(false)) return false;
        if (EditingId == Session.User.UserId && (_role.SelectedItem.ToString() != Roles.Admin || !_active.Checked))
            throw new BusinessException("You cannot remove Admin rights from, or disable, your own account.");
        CheckLastAdmin(_role.SelectedItem.ToString() != Roles.Admin || !_active.Checked);

        Db.Execute(@"UPDATE Users SET FullName = @n, Username = @u, Role = @r, Phone = @ph, IsActive = @a,
                     PasswordHash = CASE WHEN @p IS NULL THEN PasswordHash ELSE @p END
                     WHERE UserId = @id",
            ("@id", EditingId), ("@n", _fullName.Text.Trim()), ("@u", _username.Text.Trim()),
            ("@r", _role.SelectedItem.ToString()), ("@ph", Conv.DbNullIfEmpty(Validators.CleanPhone(_phone.Text))),
            ("@a", _active.Checked), ("@p", _password.Text.Length > 0 ? PasswordHasher.Hash(_password.Text) : null));
        return true;
    }

    protected override bool DeleteRecord()
    {
        if (EditingId == Session.User.UserId) throw new BusinessException("You cannot delete your own account.");
        CheckLastAdmin(true);
        var used = Db.Int(@"SELECT (SELECT COUNT(*) FROM Sales WHERE UserId = @id) + (SELECT COUNT(*) FROM GRN WHERE UserId = @id)
                                 + (SELECT COUNT(*) FROM PurchaseReturns WHERE UserId = @id) + (SELECT COUNT(*) FROM Expenses WHERE UserId = @id)
                                 + (SELECT COUNT(*) FROM SupplierPayments WHERE UserId = @id) + (SELECT COUNT(*) FROM CustomerPayments WHERE UserId = @id)",
            ("@id", EditingId));
        if (used > 0)
        {
            // keep history: disable instead of delete
            Db.Execute("UPDATE Users SET IsActive = 0 WHERE UserId = @id", ("@id", EditingId));
            Ui.Info("This user has sales/GRN history, so the account was disabled instead of deleted.");
            return true;
        }
        Db.Execute("DELETE FROM HeldBills WHERE UserId = @id", ("@id", EditingId));
        Db.Execute("DELETE FROM Users WHERE UserId = @id", ("@id", EditingId));
        Ui.Info("User deleted.");
        return true;
    }

    private void CheckLastAdmin(bool removingAdmin)
    {
        if (!removingAdmin) return;
        var isAdmin = Db.Int("SELECT COUNT(*) FROM Users WHERE UserId = @id AND Role = 'Admin' AND IsActive = 1", ("@id", EditingId)) > 0;
        if (!isAdmin) return;
        var admins = Db.Int("SELECT COUNT(*) FROM Users WHERE Role = 'Admin' AND IsActive = 1");
        if (admins <= 1) throw new BusinessException("At least one active Admin account must remain.");
    }
}
