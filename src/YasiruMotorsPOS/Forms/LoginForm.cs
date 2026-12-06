namespace YasiruMotorsPOS.Forms;

/// <summary>01 - Login. Admin and Cashier log in separately (role must match the account).</summary>
public class LoginForm : Form
{
    private readonly TextBox _username = Ui.Txt(false, 50);
    private readonly TextBox _password = Ui.Txt(false, 100);
    private readonly Button _adminTab, _cashierTab;
    private readonly Label _roleTitle = Ui.Lbl("", Theme.H2, Theme.Text);
    private string _role = Roles.Cashier;
    private int _attempts;

    public LoginForm()
    {
        Text = $"{AppConfig.Settings.ShopName} POS - Login";
        Size = new Size(880, 520);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Theme.Surface;
        Font = Theme.Body;

        var split = Ui.Columns(45, 55);
        Controls.Add(split);

        // left brand panel
        var brand = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar, Margin = new Padding(0) };
        brand.Paint += PaintBrand;
        split.Controls.Add(brand, 0, 0);

        // right login panel
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(48, 40, 48, 20), ColumnCount = 1, BackColor = Theme.Surface };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.Controls.Add(right, 1, 0);

        right.Controls.Add(Ui.Lbl("Welcome back", Theme.H1));
        right.Controls.Add(Ui.Lbl("Select your login type and sign in", Theme.Body, Theme.Muted));

        _cashierTab = Ui.Btn("Cashier Login", Theme.Accent, (s, e) => SetRole(Roles.Cashier), 170, 40);
        _adminTab = Ui.Btn("Admin Login", Theme.Neutral, (s, e) => SetRole(Roles.Admin), 170, 40);
        var tabs = Ui.Flow(_cashierTab, _adminTab);
        tabs.Margin = new Padding(0, 18, 0, 8);
        right.Controls.Add(tabs);
        right.Controls.Add(_roleTitle);

        _username.Font = Theme.F(12f);
        _password.Font = Theme.F(12f);
        _password.UseSystemPasswordChar = true;
        _username.Dock = _password.Dock = DockStyle.Fill;
        right.Controls.Add(Ui.Lbl("Username *", Theme.BodyBold));
        right.Controls.Add(_username);
        right.Controls.Add(Ui.Lbl("Password *", Theme.BodyBold));
        right.Controls.Add(_password);
        var show = new CheckBox { Text = "Show password", AutoSize = true, Font = Theme.Small };
        show.CheckedChanged += (s, e) => _password.UseSystemPasswordChar = !show.Checked;
        right.Controls.Add(show);

        var login = Ui.Btn("LOGIN", Theme.Primary, (s, e) => DoLogin(), 352, 44);
        login.Font = Theme.F(11f, FontStyle.Bold);
        login.Margin = new Padding(3, 14, 3, 6);
        right.Controls.Add(login);

        var links = Ui.Flow(
            Ui.Btn("Exit", Theme.Neutral, (s, e) => DialogResult = DialogResult.Cancel, 100, 32),
            Ui.Btn("Database Settings", Theme.Neutral, (s, e) => OpenDbSettings(), 160, 32));
        right.Controls.Add(links);

        AcceptButton = login;
        SetRole(Roles.Cashier);
        Shown += (s, e) => _username.Focus();
    }

    private void PaintBrand(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = (Panel)sender;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var red = new SolidBrush(Theme.Accent);
        using var white = new SolidBrush(Color.White);
        using var muted = new SolidBrush(Theme.SidebarText);
        // simple wheel logo
        var cx = p.Width / 2; var cy = p.Height / 2 - 60;
        using (var pen = new Pen(Theme.Accent, 8)) g.DrawEllipse(pen, cx - 55, cy - 55, 110, 110);
        using (var pen = new Pen(Color.White, 3))
            for (int i = 0; i < 6; i++)
            {
                var a = Math.PI * i / 3;
                g.DrawLine(pen, cx, cy, cx + (float)(44 * Math.Cos(a)), cy + (float)(44 * Math.Sin(a)));
            }
        g.FillEllipse(red, cx - 12, cy - 12, 24, 24);
        var sf = new StringFormat { Alignment = StringAlignment.Center };
        using var f1 = Theme.F(24f, FontStyle.Bold);
        using var f2 = Theme.F(11f);
        g.DrawString(AppConfig.Settings.ShopName, f1, white, new RectangleF(0, cy + 80, p.Width, 44), sf);
        g.DrawString("Motorbike Spare Parts  •  Point of Sale", f2, muted, new RectangleF(0, cy + 126, p.Width, 24), sf);
        g.DrawString("v1.0", Theme.Small, muted, new RectangleF(0, p.Height - 30, p.Width, 20), sf);
    }

    private void SetRole(string role)
    {
        _role = role;
        _adminTab.BackColor = role == Roles.Admin ? Theme.Accent : Theme.Neutral;
        _cashierTab.BackColor = role == Roles.Cashier ? Theme.Accent : Theme.Neutral;
        _roleTitle.Text = role + " Login";
        _username.Focus();
    }

    private void DoLogin()
    {
        var username = _username.Text.Trim();
        if (username.Length == 0) { Ui.Warn("Username is required."); _username.Focus(); return; }
        if (_password.Text.Length == 0) { Ui.Warn("Password is required."); _password.Focus(); return; }

        Ui.Try(() =>
        {
            var r = Db.Row("SELECT UserId, FullName, Username, PasswordHash, Role, IsActive FROM Users WHERE Username = @u", ("@u", username));
            if (r == null || !PasswordHasher.Verify(_password.Text, Conv.Str(r["PasswordHash"])))
            {
                _attempts++;
                _password.Clear();
                if (_attempts >= 5) { Ui.Error("Too many failed attempts. The application will close."); DialogResult = DialogResult.Cancel; return; }
                throw new BusinessException($"Invalid username or password. ({5 - _attempts} attempt(s) left)");
            }
            if (!Convert.ToBoolean(r["IsActive"])) throw new BusinessException("This account is disabled. Please contact the Admin.");
            var role = Conv.Str(r["Role"]);
            if (!string.Equals(role, _role, StringComparison.OrdinalIgnoreCase))
                throw new BusinessException($"This is a {role} account. Please use the \"{role} Login\" tab.");

            Db.Execute("UPDATE Users SET LastLogin = GETDATE() WHERE UserId = @id", ("@id", r["UserId"]));
            Session.User = new CurrentUser
            {
                UserId = Conv.Str(r["UserId"]),
                FullName = Conv.Str(r["FullName"]),
                Username = Conv.Str(r["Username"]),
                Role = role
            };
            DialogResult = DialogResult.OK;
        });
    }

    private void OpenDbSettings()
    {
        using var f = new DatabaseSettingsForm();
        if (f.ShowDialog(this) == DialogResult.OK)
            Ui.Try(() => { DatabaseInitializer.Initialize(); Ui.Info("Database connected."); });
    }
}