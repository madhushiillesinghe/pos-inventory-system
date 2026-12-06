namespace YasiruMotorsPOS.Forms;

/// <summary>Main window: top bar, left menu (role based) and the content area.</summary>
public class MainForm : Form
{
    private sealed class NavItem
    {
        public string Key, Text;
        public Func<Form> Create;
        public bool AdminOnly;
        public bool KeepAlive;   // POS keeps its cart when switching screens
        public Button Button;
    }

    private readonly Panel _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
    private readonly FlowLayoutPanel _menu;
    private readonly Label _clock = new Label { AutoSize = true, ForeColor = Color.White, Font = Theme.Body, Margin = new Padding(10, 14, 10, 0) };
    private readonly Timer _timer = new Timer { Interval = 1000 };
    private readonly List<NavItem> _items = new List<NavItem>();
    private readonly Dictionary<string, Form> _alive = new Dictionary<string, Form>();
    private Form _current;
    private NavItem _active;

    public bool LogoutRequested { get; private set; }

    public MainForm()
    {
        Text = $"{AppConfig.Settings.ShopName} - POS System";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1200, 700);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Background;
        Font = Theme.Body;
        KeyPreview = true;

        // ---- top bar
        var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 50, BackColor = Theme.Accent, ColumnCount = 4, Padding = new Padding(0) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(new Label { Text = "  " + AppConfig.Settings.ShopName, Dock = DockStyle.Fill, ForeColor = Color.White, Font = Theme.F(14f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        top.Controls.Add(new Label
        {
            Text = $"Logged in: {Session.User.FullName}  ({Session.User.Role})",
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = Theme.BodyBold,
            TextAlign = ContentAlignment.MiddleRight
        }, 1, 0);
        top.Controls.Add(_clock, 2, 0);
        var logout = Ui.Btn("Logout", Color.FromArgb(127, 29, 29), (s, e) => Logout(), 90, 32);
        logout.Margin = new Padding(6, 9, 12, 0);
        top.Controls.Add(logout, 3, 0);

        // ---- side menu
        _menu = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 230,
            BackColor = Theme.Sidebar,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0, 10, 0, 10)
        };

        Section("MAIN");
        Nav("dashboard", "Dashboard", () => new DashboardForm(this), adminOnly: true);
        Nav("pos", "POS / Sales  (F1)", () => new SalesForm(), keepAlive: true);
        Nav("salesreturn", "Sales Returns", () => new SalesReturnForm());
        Nav("stock", "Stock Search", () => new StockSearchForm());
        Nav("customers", "Customers", () => new CustomerManagementForm());
        Section("INVENTORY", true);
        Nav("products", "Products", () => new ProductManagementForm(), adminOnly: true);
        Nav("grn", "GRN (Receive Stock)", () => new GRNForm(), adminOnly: true);
        Nav("returns", "Purchase Returns", () => new PurchaseReturnForm(), adminOnly: true);
        Nav("suppliers", "Suppliers", () => new SupplierManagementForm(), adminOnly: true);
        Section("REPORTS", true);
        Nav("rep_sales", "Sales Reports", () => new SalesReportForm(), adminOnly: true);
        Nav("rep_purchase", "Purchase Reports", () => new PurchaseReportForm(), adminOnly: true);
        Nav("rep_profit", "Profit Reports", () => new ProfitReportForm(), adminOnly: true);
        Nav("rep_best", "Best Selling Products", () => new BestSellingProductsForm(), adminOnly: true);
        Nav("rep_slow", "Slow Moving Products", () => new SlowMovingProductsForm(), adminOnly: true);
        Nav("rep_export", "Report Export Center", () => new ReportExportForm(), adminOnly: true);
        Section("ADMIN", true);
        Nav("expenses", "Expenses", () => new ExpenseForm(), adminOnly: true);
        Nav("users", "User Management", () => new UserManagementForm(), adminOnly: true);
        Nav("settings", "Shop Settings", () => new ShopSettingsForm(), adminOnly: true);

        Controls.Add(_content);
        Controls.Add(_menu);
        Controls.Add(top);

        _timer.Tick += (s, e) => _clock.Text = DateTime.Now.ToString("ddd dd MMM yyyy   hh:mm:ss tt");
        _timer.Start();
        _clock.Text = DateTime.Now.ToString("ddd dd MMM yyyy   hh:mm:ss tt");

        Load += (s, e) => ShowModule(Session.IsAdmin ? "dashboard" : "pos");
    }

    private void Section(string title, bool adminOnly = false)
    {
        if (adminOnly && !Session.IsAdmin) return;
        _menu.Controls.Add(new Label
        {
            Text = title,
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = Theme.F(8.5f, FontStyle.Bold),
            AutoSize = false,
            Width = 190,
            Height = 26,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(16, 8, 0, 2)
        });
    }

    private void Nav(string key, string text, Func<Form> create, bool adminOnly = false, bool keepAlive = false)
    {
        if (adminOnly && !Session.IsAdmin) return;
        var item = new NavItem { Key = key, Text = text, Create = create, AdminOnly = adminOnly, KeepAlive = keepAlive };
        var b = new Button
        {
            Text = "   " + text,
            Width = 205,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Theme.SidebarText,
            BackColor = Theme.Sidebar,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Theme.Body,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 1, 4, 1),
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Theme.SidebarHover;
        b.Click += (s, e) => ShowModule(key);
        item.Button = b;
        _items.Add(item);
        _menu.Controls.Add(b);
    }

    /// <summary>Opens a screen inside the main window (used by the menu and dashboard quick actions).</summary>
    public void ShowModule(string key)
    {
        var item = _items.FirstOrDefault(i => i.Key == key);
        if (item == null) return;
        Form form = null;
        if (!Ui.Try(() =>
        {
            if (item.KeepAlive && _alive.TryGetValue(key, out var existing)) form = existing;
            else form = item.Create();
        })) return;
        ShowForm(form, item);
    }

    /// <summary>Opens a custom form instance in the content area (e.g. Stock Search filtered to Low Stock).</summary>
    public void ShowForm(Form form, string highlightKey) => ShowForm(form, _items.FirstOrDefault(i => i.Key == highlightKey));

    private void ShowForm(Form form, NavItem item)
    {
        if (_current != null && _current != form)
        {
            if (_alive.ContainsValue(_current)) _current.Hide();
            else { _current.Close(); _current.Dispose(); }
        }
        form.TopLevel = false;
        form.FormBorderStyle = FormBorderStyle.None;
        form.Dock = DockStyle.Fill;
        if (!_content.Controls.Contains(form)) _content.Controls.Add(form);
        if (item != null && item.KeepAlive) _alive[item.Key] = form;
        form.Show();
        form.BringToFront();
        _current = form;

        if (_active?.Button != null) { _active.Button.BackColor = Theme.Sidebar; _active.Button.ForeColor = Theme.SidebarText; _active.Button.Font = Theme.Body; }
        _active = item;
        if (item?.Button != null) { item.Button.BackColor = Theme.Accent; item.Button.ForeColor = Color.White; item.Button.Font = Theme.BodyBold; }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // F1 opens the POS screen from anywhere (inside POS, F1 = New Sale)
        if (keyData == Keys.F1 && !(_current is SalesForm)) { ShowModule("pos"); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private bool PosHasItems() => _alive.TryGetValue("pos", out var f) && f is SalesForm s && s.HasItems;

    private void Logout()
    {
        if (PosHasItems() && !Ui.Confirm("There are items in the current sale. Logout anyway? (Use Hold Bill to keep them.)")) return;
        if (!Ui.Confirm("Do you want to logout?")) return;
        if (!RunBackup()) return;
        LogoutRequested = true;
        Close();
    }

    /// <summary>Backs up the database (shows a small "please wait" window). Returns false if the user cancels the logout after a failed backup.</summary>
    private bool RunBackup()
    {
        if (!AppConfig.Settings.BackupOnLogout) return true;
        Exception error = null;
        using var dlg = new Form
        {
            Text = "Backup",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            ControlBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(400, 100),
            Font = Theme.Body,
            BackColor = Color.White
        };
        dlg.Controls.Add(new ProgressBar { Style = ProgressBarStyle.Marquee, Dock = DockStyle.Bottom, Height = 18 });
        dlg.Controls.Add(new Label { Text = "Backing up the database, please wait...", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });
        dlg.Shown += async (s, e) =>
        {
            try { await System.Threading.Tasks.Task.Run(() => BackupService.Run()); }
            catch (Exception ex) { error = ex; }
            dlg.Close();
        };
        dlg.ShowDialog(this);
        if (error == null) return true;
        return Ui.Confirm("The database backup FAILED:\n\n" + error.Message + "\n\nContinue anyway?", "Backup failed");
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!LogoutRequested && e.CloseReason == CloseReason.UserClosing)
        {
            if (PosHasItems() && !Ui.Confirm("There are items in the current sale. Exit anyway?")) { e.Cancel = true; return; }
            if (!Ui.Confirm($"Exit {AppConfig.Settings.ShopName} POS?")) { e.Cancel = true; return; }
            if (!RunBackup()) { e.Cancel = true; return; }
        }
        _timer.Stop();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}