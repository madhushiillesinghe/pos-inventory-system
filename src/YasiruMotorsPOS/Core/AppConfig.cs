#if NET
using System.Text.Json;
#endif

namespace YasiruMotorsPOS.Core;

/// <summary>Application settings stored in appsettings.json next to the .exe.</summary>
public class AppSettings
{
    public string ConnectionString { get; set; } =
        "Server=.\\SQLEXPRESS;Database=YasiruMotorsPOS;Trusted_Connection=True;TrustServerCertificate=True;";
    public string ShopName { get; set; } = "AJITH MOTORS";
    public string ShopAddress { get; set; } = "";
    public string ShopPhone { get; set; } = "";
    public string ReceiptFooter { get; set; } = "Thank you! Come again.";
    public string ReceiptPrinterName { get; set; } = "";
    public int ReceiptPaperWidthMm { get; set; } = 80;
    /// <summary>Width actually printed on the roll (mm). 0 = automatic. Lower it (e.g. 60) if the right side of the receipt is cut off.</summary>
    public int ReceiptPrintWidthMm { get; set; } = 0;
    /// <summary>Shifts the receipt to the right (+) or left (-) in mm if the left or right side is cut.</summary>
    public int ReceiptLeftOffsetMm { get; set; } = 0;
    public bool AutoPrintInvoice { get; set; }
    /// <summary>Back up the database every time a user logs out / exits.</summary>
    public bool BackupOnLogout { get; set; } = true;
    /// <summary>Folder (on the SQL Server PC) where .bak files are saved.</summary>
    public string BackupFolder { get; set; } = @"C:\POS_Backups";
    /// <summary>Optional second folder (USB drive, OneDrive, Google Drive...) that also receives a copy of every backup.</summary>
    public string BackupCopyFolder { get; set; } = "";
    /// <summary>How many of the newest backups to keep (older ones are deleted).</summary>
    public int BackupKeepCount { get; set; } = 30;
    public bool CreditRequiresAdminApproval { get; set; }
}

public static class AppConfig
{
    public static AppSettings Settings { get; private set; } = new AppSettings();

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "appsettings.json");

    public static string ConnectionString => Settings.ConnectionString;

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) { Save(); return; }
#if NET
            var json = File.ReadAllText(FilePath);
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            Settings = JsonSerializer.Deserialize<AppSettings>(json, opts) ?? new AppSettings();
#endif
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not read appsettings.json. Default settings will be used.\n\n" + ex.Message,
                "Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Settings = new AppSettings();
        }
    }

    public static void Save()
    {
#if NET
        var json = JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(FilePath, json);
#endif
    }
}