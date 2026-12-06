namespace YasiruMotorsPOS.Core;

/// <summary>Generates sequential codes such as U0001, P00001, GRN-000001, INV-000001.</summary>
public static class IdGenerator
{
    public static string Next(string table, string column, string prefix, int digits, DbTx tx = null)
    {
        // table / column names are fixed constants from code (never user input)
        var hint = tx != null ? " WITH (UPDLOCK, HOLDLOCK)" : "";
        var sql = $"SELECT ISNULL(MAX(TRY_CAST(SUBSTRING({column}, {prefix.Length + 1}, 20) AS INT)), 0) + 1 " +
                  $"FROM {table}{hint} WHERE {column} LIKE @p";
        var value = tx != null ? tx.Scalar(sql, ("@p", prefix + "%")) : Db.Scalar(sql, ("@p", prefix + "%"));
        var n = Convert.ToInt32(value);
        return prefix + n.ToString(new string('0', digits));
    }

    public static string User(DbTx tx = null) => Next("Users", "UserId", "U", 4, tx);
    public static string Product(DbTx tx = null) => Next("Products", "ProductId", "P", 5, tx);
    public static string Sku(DbTx tx = null) => Next("Products", "SKU", "YM-", 5, tx);
    public static string Supplier(DbTx tx = null) => Next("Suppliers", "SupplierId", "S", 4, tx);
    public static string Customer(DbTx tx = null) => Next("Customers", "CustomerId", "C", 4, tx);
    public static string Grn(DbTx tx = null) => Next("GRN", "GRNNumber", "GRN-", 6, tx);
    public static string PurchaseReturn(DbTx tx = null) => Next("PurchaseReturns", "ReturnNumber", "PR-", 6, tx);
    public static string SalesReturn(DbTx tx = null) => Next("SalesReturns", "ReturnNumber", "SR-", 6, tx);
    public static string Invoice(DbTx tx = null) => Next("Sales", "InvoiceNumber", "INV-", 6, tx);
}