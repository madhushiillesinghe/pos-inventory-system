namespace YasiruMotorsPOS.UI;

/// <summary>Simple one-value input dialog (text / number / money).</summary>
public class InputDialog : Form
{
    private readonly TextBox _box;
    public string Value => _box.Text.Trim();

    private InputDialog(string title, string prompt, string initial, int mode)
    {
        Ui.StyleDialog(this, title, 420, 190);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 3 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(Ui.Lbl(prompt, Theme.BodyBold));
        _box = mode == 1 ? Ui.IntBox() : mode == 2 ? Ui.MoneyBox() : Ui.Txt();
        _box.Text = initial ?? "";
        _box.Dock = DockStyle.Fill;
        _box.Font = Theme.F(11f);
        root.Controls.Add(_box);
        var ok = Ui.Btn("OK", Theme.Primary, (s, e) => { DialogResult = DialogResult.OK; }, 90);
        var cancel = Ui.Btn("Cancel", Theme.Neutral, (s, e) => { DialogResult = DialogResult.Cancel; }, 90);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        root.Controls.Add(buttons);
        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (s, e) => { _box.Focus(); _box.SelectAll(); };
    }

    public static string AskText(IWin32Window owner, string title, string prompt, string initial = "")
    {
        using var d = new InputDialog(title, prompt, initial, 0);
        return d.ShowDialog(owner) == DialogResult.OK ? d.Value : null;
    }

    public static int? AskInt(IWin32Window owner, string title, string prompt, int initial)
    {
        using var d = new InputDialog(title, prompt, initial.ToString(), 1);
        if (d.ShowDialog(owner) != DialogResult.OK) return null;
        return int.TryParse(d.Value, out var v) ? v : (int?)null;
    }

    public static decimal? AskMoney(IWin32Window owner, string title, string prompt, decimal initial)
    {
        using var d = new InputDialog(title, prompt, initial.ToString("0.00", CultureInfo.InvariantCulture), 2);
        if (d.ShowDialog(owner) != DialogResult.OK) return null;
        return Validators.TryMoney(d.Value, out var v) ? v : (decimal?)null;
    }
}

/// <summary>Asks an Admin to enter username + password to approve an action.</summary>
public class AdminApprovalDialog : Form
{
    private readonly TextBox _user = Ui.Txt();
    private readonly TextBox _pass = Ui.Txt();
    public string ApprovedBy { get; private set; }

    public AdminApprovalDialog(string reason)
    {
        Ui.StyleDialog(this, "Admin Approval Required", 440, 290);
        _pass.UseSystemPasswordChar = true;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(new Label { Text = reason, AutoSize = true, MaximumSize = new Size(390, 0), Font = Theme.Body, ForeColor = Theme.Danger, Margin = new Padding(0, 0, 0, 10) });
        var f = new FieldLayout(1, 140);
        f.Add("Admin Username", _user, true);
        f.Add("Password", _pass, true);
        root.Controls.Add(f);
        var ok = Ui.Btn("Approve", Theme.Success, (s, e) => Approve(), 100);
        var cancel = Ui.Btn("Cancel", Theme.Neutral, (s, e) => DialogResult = DialogResult.Cancel, 90);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        root.Controls.Add(buttons);
        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void Approve()
    {
        Ui.Try(() =>
        {
            var row = Db.Row("SELECT Username, PasswordHash FROM Users WHERE Username = @u AND Role = 'Admin' AND IsActive = 1",
                ("@u", _user.Text.Trim()));
            if (row == null || !PasswordHasher.Verify(_pass.Text, Conv.Str(row["PasswordHash"])))
                throw new BusinessException("Invalid admin username or password.");
            ApprovedBy = Conv.Str(row["Username"]);
            DialogResult = DialogResult.OK;
        });
    }

    /// <summary>Returns the approving admin's username, or null if cancelled.</summary>
    public static string Ask(IWin32Window owner, string reason)
    {
        using var d = new AdminApprovalDialog(reason);
        return d.ShowDialog(owner) == DialogResult.OK ? d.ApprovedBy : null;
    }
}
