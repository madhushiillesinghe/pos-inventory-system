namespace YasiruMotorsPOS.Forms;

/// <summary>SQL Server connection settings (saved to appsettings.json).</summary>
public class DatabaseSettingsForm : Form
{
    private readonly TextBox _server = Ui.Txt();
    private readonly TextBox _database = Ui.Txt();
    private readonly ComboBox _auth = Ui.Combo();
    private readonly TextBox _user = Ui.Txt();
    private readonly TextBox _password = Ui.Txt();

    public DatabaseSettingsForm()
    {
        Ui.StyleDialog(this, "Database Settings", 560, 400);
        StartPosition = FormStartPosition.CenterScreen;
        var root = Ui.Root(this, SizeType.AutoSize, SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent);
        root.Controls.Add(Ui.Header("SQL Server Connection", "Example servers: .\\SQLEXPRESS   (localdb)\\MSSQLLocalDB   localhost"), 0, 0);
        _password.UseSystemPasswordChar = true;
        _auth.Items.AddRange(new object[] { "Windows Authentication", "SQL Server Authentication" });
        var f = new FieldLayout(1, 120);
        f.Add("Server", _server, true);
        f.Add("Database", _database, true);
        f.Add("Authentication", _auth, true);
        f.Add("Username", _user);
        f.Add("Password", _password);
        root.Controls.Add(Ui.Card(f), 0, 1);
        root.Controls.Add(Ui.Flow(
            Ui.Btn("Use LocalDB", Theme.Neutral, (s, e) => { _server.Text = @"(localdb)\MSSQLLocalDB"; _auth.SelectedIndex = 0; }, 110),
            Ui.Btn("Use SQLEXPRESS", Theme.Neutral, (s, e) => { _server.Text = @".\SQLEXPRESS"; _auth.SelectedIndex = 0; }, 130),
            Ui.Btn("Test", Theme.Primary, (s, e) => Test(), 80),
            Ui.Btn("Save", Theme.Success, (s, e) => SaveSettings(), 90)), 0, 2);

        _auth.SelectedIndexChanged += (s, e) => { _user.Enabled = _password.Enabled = _auth.SelectedIndex == 1; };
        var cs = Db.ParseConnectionString(AppConfig.ConnectionString);
        _server.Text = cs.Server;
        _database.Text = string.IsNullOrEmpty(cs.Database) ? "YasiruMotorsPOS" : cs.Database;
        _auth.SelectedIndex = cs.WindowsAuth ? 0 : 1;
        _user.Text = cs.User;
        _password.Text = cs.Password;
    }

    private string Build() => Db.BuildConnectionString(_server.Text.Trim(), _database.Text.Trim(),
        _auth.SelectedIndex == 0, _user.Text.Trim(), _password.Text);

    private void Test()
    {
        Cursor = Cursors.WaitCursor;
        var ok = Db.TestConnection(Build(), out var err);
        Cursor = Cursors.Default;
        if (ok) Ui.Info("Connection successful.");
        else Ui.Error("Connection failed:\n\n" + err);
    }

    private void SaveSettings()
    {
        if (_server.Text.Trim().Length == 0 || _database.Text.Trim().Length == 0) { Ui.Warn("Server and Database are required."); return; }
        if (!Db.TestConnection(Build(), out var err)) { Ui.Error("Connection failed:\n\n" + err); return; }
        AppConfig.Settings.ConnectionString = Build();
        try { AppConfig.Save(); }
        catch (Exception ex) { Ui.Warn("Connected, but appsettings.json could not be saved:\n" + ex.Message); }
        DialogResult = DialogResult.OK;
    }
}
