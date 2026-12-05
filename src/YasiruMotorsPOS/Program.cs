namespace YasiruMotorsPOS;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
#if NET
        Application.SetHighDpiMode(HighDpiMode.DpiUnawareGdiScaled);
#endif
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var culture = new CultureInfo("en-GB");   // dd/MM/yyyy dates, 1,234.50 numbers
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        System.Threading.Thread.CurrentThread.CurrentCulture = culture;
        System.Threading.Thread.CurrentThread.CurrentUICulture = culture;

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => Ui.Error("Unexpected error:\n\n" + e.Exception.Message);
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            MessageBox.Show("Fatal error:\n\n" + (e.ExceptionObject as Exception)?.Message, "Yasiru Motors POS");

        AppConfig.Load();
        if (!PrepareDatabase()) return;

        // Login -> Main window. Logging out returns to the login screen.
        while (true)
        {
            using (var login = new LoginForm())
            {
                if (login.ShowDialog() != DialogResult.OK) return;
            }
            var main = new MainForm();
            Application.Run(main);
            if (!main.LogoutRequested) return;
            Session.User = null;
        }
    }

    private static bool PrepareDatabase()
    {
        while (true)
        {
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                DatabaseInitializer.Initialize();
                return true;
            }
            catch (Exception ex)
            {
                Cursor.Current = Cursors.Default;
                var answer = MessageBox.Show(
                    "Could not connect to SQL Server or prepare the database.\n\n" + ex.Message +
                    "\n\nDo you want to open Database Settings?",
                    "Database connection", MessageBoxButtons.YesNo, MessageBoxIcon.Error);
                if (answer != DialogResult.Yes) return false;
                using var f = new DatabaseSettingsForm();
                if (f.ShowDialog() != DialogResult.OK) return false;
            }
        }
    }
}
