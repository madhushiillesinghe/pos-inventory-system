using System.Reflection;

namespace YasiruMotorsPOS.Data;

public static class DatabaseInitializer
{
    /// <summary>Creates the database (if needed), runs the schema script and seeds default users.</summary>
    public static void Initialize()
    {
        Db.EnsureDatabaseExists(AppConfig.ConnectionString);
        Db.ExecuteScript(LoadSchema());
        SeedUsers();
    }

    private static string LoadSchema()
    {
        var asm = Assembly.GetExecutingAssembly();
        using var s = asm.GetManifestResourceStream("Schema.sql");
        if (s == null) throw new InvalidOperationException("Embedded Schema.sql was not found.");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    private static void SeedUsers()
    {
        if (Db.Int("SELECT COUNT(*) FROM Users") > 0) return;
        const string sql = "INSERT INTO Users (UserId, FullName, Username, PasswordHash, Role, Phone) VALUES (@id, @n, @u, @p, @r, @ph)";
        Db.Execute(sql, ("@id", "U0001"), ("@n", "System Administrator"), ("@u", "admin"),
            ("@p", PasswordHasher.Hash("admin123")), ("@r", Roles.Admin), ("@ph", null));
        Db.Execute(sql, ("@id", "U0002"), ("@n", "Default Cashier"), ("@u", "cashier"),
            ("@p", PasswordHasher.Hash("cashier123")), ("@r", Roles.Cashier), ("@ph", null));
    }
}
