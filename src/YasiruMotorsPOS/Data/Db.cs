using Microsoft.Data.SqlClient;

namespace YasiruMotorsPOS.Data;

/// <summary>
/// Small ADO.NET helper. All SQL uses parameters: pass them as ("@name", value) tuples.
/// </summary>
public static class Db
{
    public static SqlConnection Open()
    {
        var c = new SqlConnection(AppConfig.ConnectionString);
        c.Open();
        return c;
    }

    internal static SqlCommand Command(SqlConnection c, SqlTransaction tx, string sql, (string Name, object Value)[] p)
    {
        var cmd = new SqlCommand(sql, c, tx) { CommandTimeout = 60 };
        if (p != null)
            foreach (var (name, value) in p)
                cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    internal static DataTable Fill(SqlCommand cmd)
    {
        using var da = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        da.Fill(dt);
        return dt;
    }

    public static DataTable Query(string sql, params (string Name, object Value)[] p)
    {
        using var c = Open();
        using var cmd = Command(c, null, sql, p);
        return Fill(cmd);
    }

    public static DataRow Row(string sql, params (string Name, object Value)[] p)
    {
        var dt = Query(sql, p);
        return dt.Rows.Count > 0 ? dt.Rows[0] : null;
    }

    public static int Execute(string sql, params (string Name, object Value)[] p)
    {
        using var c = Open();
        using var cmd = Command(c, null, sql, p);
        return cmd.ExecuteNonQuery();
    }

    public static object Scalar(string sql, params (string Name, object Value)[] p)
    {
        using var c = Open();
        using var cmd = Command(c, null, sql, p);
        var v = cmd.ExecuteScalar();
        return v == DBNull.Value ? null : v;
    }

    public static decimal Dec(string sql, params (string Name, object Value)[] p) => Conv.Dec(Scalar(sql, p));
    public static int Int(string sql, params (string Name, object Value)[] p) => Conv.Int(Scalar(sql, p));

    /// <summary>Runs work inside one transaction. Any exception rolls everything back.</summary>
    public static void Transaction(Action<DbTx> work)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        try
        {
            work(new DbTx(c, tx));
            tx.Commit();
        }
        catch
        {
            try { tx.Rollback(); } catch { /* connection may already be broken */ }
            throw;
        }
    }

    public static T Transaction<T>(Func<DbTx, T> work)
    {
        T result = default;
        Transaction(tx => { result = work(tx); });
        return result;
    }

    // ---------- connection / database setup helpers ----------

    public static string BuildConnectionString(string server, string database, bool windowsAuth, string user, string password)
    {
        var b = new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = database,
            IntegratedSecurity = windowsAuth,
            TrustServerCertificate = true,
            ConnectTimeout = 10
        };
        if (!windowsAuth) { b.UserID = user; b.Password = password; }
        return b.ConnectionString;
    }

    public static (string Server, string Database, bool WindowsAuth, string User, string Password) ParseConnectionString(string cs)
    {
        try
        {
            var b = new SqlConnectionStringBuilder(cs);
            return (b.DataSource, b.InitialCatalog, b.IntegratedSecurity, b.UserID, b.Password);
        }
        catch
        {
            return (@".\SQLEXPRESS", "YasiruMotorsPOS", true, "", "");
        }
    }

    /// <summary>Connects to master and creates the database if it does not exist.</summary>
    public static void EnsureDatabaseExists(string connectionString)
    {
        var b = new SqlConnectionStringBuilder(connectionString);
        var dbName = string.IsNullOrWhiteSpace(b.InitialCatalog) ? "YasiruMotorsPOS" : b.InitialCatalog;
        b.InitialCatalog = "master";
        using var c = new SqlConnection(b.ConnectionString);
        c.Open();
        using var check = new SqlCommand("SELECT DB_ID(@n)", c);
        check.Parameters.AddWithValue("@n", dbName);
        if (check.ExecuteScalar() is DBNull or null)
        {
            using var create = new SqlCommand($"CREATE DATABASE [{dbName.Replace("]", "]]")}]", c);
            create.ExecuteNonQuery();
        }
    }

    public static bool TestConnection(string connectionString, out string error)
    {
        try
        {
            var b = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
            using var c = new SqlConnection(b.ConnectionString);
            c.Open();
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Executes a T-SQL script that uses GO batch separators.</summary>
    public static void ExecuteScript(string script)
    {
        var batches = new List<string>();
        var current = new StringBuilder();
        foreach (var raw in script.Replace("\r\n", "\n").Split('\n'))
        {
            if (raw.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                batches.Add(current.ToString());
                current.Clear();
            }
            else current.AppendLine(raw);
        }
        batches.Add(current.ToString());

        using var c = Open();
        foreach (var batch in batches.Where(b => b.Trim().Length > 0))
        {
            using var cmd = new SqlCommand(batch, c) { CommandTimeout = 120 };
            cmd.ExecuteNonQuery();
        }
    }
}

/// <summary>Database access bound to an open transaction.</summary>
public sealed class DbTx
{
    private readonly SqlConnection _c;
    private readonly SqlTransaction _tx;

    internal DbTx(SqlConnection c, SqlTransaction tx) { _c = c; _tx = tx; }

    public DataTable Query(string sql, params (string Name, object Value)[] p)
    {
        using var cmd = Db.Command(_c, _tx, sql, p);
        return Db.Fill(cmd);
    }

    public int Execute(string sql, params (string Name, object Value)[] p)
    {
        using var cmd = Db.Command(_c, _tx, sql, p);
        return cmd.ExecuteNonQuery();
    }

    public object Scalar(string sql, params (string Name, object Value)[] p)
    {
        using var cmd = Db.Command(_c, _tx, sql, p);
        var v = cmd.ExecuteScalar();
        return v == DBNull.Value ? null : v;
    }

    public decimal Dec(string sql, params (string Name, object Value)[] p) => Conv.Dec(Scalar(sql, p));
    public int Int(string sql, params (string Name, object Value)[] p) => Conv.Int(Scalar(sql, p));
}

/// <summary>Null-safe conversions for values read from DataRows.</summary>
public static class Conv
{
    public static decimal Dec(object v)
    {
        if (v == null || v == DBNull.Value) return 0m;
        if (v is string s) return decimal.TryParse(s.Replace(",", "").Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0m;
        return Convert.ToDecimal(v);
    }
    public static int Int(object v)
    {
        if (v == null || v == DBNull.Value) return 0;
        if (v is string s) return int.TryParse(s.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : 0;
        return Convert.ToInt32(v);
    }
    public static string Str(object v) => v == null || v == DBNull.Value ? "" : Convert.ToString(v);
    public static DateTime? Date(object v) => v == null || v == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(v);
    public static object DbNullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? (object)DBNull.Value : s.Trim();
}
