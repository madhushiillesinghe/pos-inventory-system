namespace YasiruMotorsPOS.Data;

/// <summary>Shared queries used by several forms.</summary>
public static class Repo
{
    public static DataTable Brands() => Db.Query("SELECT BrandId, BrandName FROM Brands ORDER BY BrandName");
    public static DataTable Models() => Db.Query("SELECT ModelId, ModelName FROM BikeModels ORDER BY ModelName");
    public static DataTable Categories() => Db.Query("SELECT CategoryId, CategoryName FROM Categories ORDER BY CategoryName");

    public static DataTable Suppliers() => Db.Query(
        "SELECT SupplierId, SupplierName + ' (' + SupplierId + ')' AS Display FROM Suppliers WHERE IsActive = 1 ORDER BY SupplierName");

    public static DataTable Customers() => Db.Query(
        @"SELECT CustomerId, CASE WHEN CustomerId = 'C0000' THEN CustomerName
                 ELSE CustomerName + ' - ' + PhoneNumber END AS Display
          FROM Customers WHERE IsActive = 1
          ORDER BY CASE WHEN CustomerId = 'C0000' THEN 0 ELSE 1 END, CustomerName");

    public const string ProductSelect = @"
        SELECT TOP (@top) p.ProductId AS [Product ID], p.SKU, p.PartNumber AS [Part No], p.ProductName AS [Product Name],
               b.BrandName AS Brand, m.ModelName AS Model, c.CategoryName AS Category, p.RackNumber AS Rack,
               p.CurrentStock AS Stock, p.SellingPrice AS [Selling Price], p.WholesalePrice AS [Wholesale Price],
               p.CostPrice AS [Cost Price], p.MinimumStock AS [Min Stock]
        FROM Products p
        JOIN Brands b ON b.BrandId = p.BrandId
        JOIN BikeModels m ON m.ModelId = p.ModelId
        JOIN Categories c ON c.CategoryId = p.CategoryId";

    /// <summary>
    /// mode: All / Name / PartNumber / SKU.  modelId: only parts compatible with that bike model.
    /// stockFilter: All / Low / Out.
    /// </summary>
    public static DataTable SearchProducts(string text, string mode = "All", int? modelId = null,
        int? categoryId = null, string stockFilter = "All", int top = 200)
    {
        text = (text ?? "").Trim();
        var like = "%" + EscapeLike(text) + "%";
        var sql = ProductSelect + @"
        WHERE p.IsActive = 1
          AND (@q = ''
               OR (@mode IN ('All', 'Name') AND p.ProductName LIKE @like)
               OR (@mode IN ('All', 'PartNumber') AND p.PartNumber LIKE @like)
               OR (@mode IN ('All', 'SKU') AND p.SKU LIKE @like)
               OR (@mode = 'All' AND b.BrandName LIKE @like))
          AND (@model IS NULL OR p.ModelId = @model
               OR EXISTS (SELECT 1 FROM ProductCompatibleModels pc WHERE pc.ProductId = p.ProductId AND pc.ModelId = @model)
               OR m.ModelName LIKE 'Universal%')
          AND (@cat IS NULL OR p.CategoryId = @cat)
          AND (@stock = 'All'
               OR (@stock = 'Low' AND p.CurrentStock > 0 AND p.CurrentStock <= p.MinimumStock)
               OR (@stock = 'Out' AND p.CurrentStock <= 0))
        ORDER BY p.ProductName";
        return Db.Query(sql, ("@top", top), ("@q", text), ("@mode", mode), ("@like", like),
            ("@model", modelId.HasValue ? (object)modelId.Value : null),
            ("@cat", categoryId.HasValue ? (object)categoryId.Value : null),
            ("@stock", stockFilter));
    }

    public static DataRow Product(string productId) => Db.Row(
        @"SELECT p.*, b.BrandName, m.ModelName, c.CategoryName
          FROM Products p
          JOIN Brands b ON b.BrandId = p.BrandId
          JOIN BikeModels m ON m.ModelId = p.ModelId
          JOIN Categories c ON c.CategoryId = p.CategoryId
          WHERE p.ProductId = @id", ("@id", productId));

    /// <summary>Finds an active product by exact SKU or part number (barcode scan).</summary>
    public static string FindExact(string code)
    {
        code = (code ?? "").Trim();
        if (code.Length == 0) return null;
        return Conv.Str(Db.Scalar(
            @"SELECT TOP 1 ProductId FROM Products WHERE IsActive = 1 AND (SKU = @c OR PartNumber = @c OR ProductId = @c)
              ORDER BY CASE WHEN SKU = @c THEN 0 ELSE 1 END", ("@c", code)));
    }

    public static int Stock(string productId) =>
        Db.Int("SELECT CurrentStock FROM Products WHERE ProductId = @id", ("@id", productId));

    public static void LogStock(DbTx tx, string productId, string type, int qty, string reference)
    {
        tx.Execute(@"INSERT INTO StockMovements (ProductId, MovementType, Quantity, BalanceAfter, Reference, UserId)
                     SELECT @p, @t, @q, CurrentStock, @r, @u FROM Products WHERE ProductId = @p",
            ("@p", productId), ("@t", type), ("@q", qty), ("@r", reference), ("@u", Session.User?.UserId));
    }

    public static string EscapeLike(string s) =>
        (s ?? "").Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
