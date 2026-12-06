/* =====================================================================
   Yasiru Motors POS - SQL Server database schema
   Safe to run many times (every object is created only if missing).
   The application runs this script automatically on start-up.
   You can also run it manually in SSMS against database YasiruMotorsPOS.
   ===================================================================== */

/* ---------- Users ---------- */
IF OBJECT_ID('dbo.Users', 'U') IS NULL
CREATE TABLE dbo.Users (
    UserId        NVARCHAR(10)  NOT NULL PRIMARY KEY,          -- U0001
    FullName      NVARCHAR(100) NOT NULL,
    Username      NVARCHAR(50)  NOT NULL UNIQUE,
    PasswordHash  NVARCHAR(200) NOT NULL,
    Role          NVARCHAR(10)  NOT NULL CHECK (Role IN ('Admin', 'Cashier')),
    Phone         NVARCHAR(20)  NULL,
    IsActive      BIT           NOT NULL DEFAULT 1,
    LastLogin     DATETIME      NULL,
    CreatedAt     DATETIME      NOT NULL DEFAULT GETDATE()
);
GO

/* ---------- Lookups ---------- */
IF OBJECT_ID('dbo.Brands', 'U') IS NULL
CREATE TABLE dbo.Brands (
    BrandId    INT IDENTITY(1,1) PRIMARY KEY,
    BrandName  NVARCHAR(100) NOT NULL UNIQUE
);
GO
IF OBJECT_ID('dbo.BikeModels', 'U') IS NULL
CREATE TABLE dbo.BikeModels (
    ModelId    INT IDENTITY(1,1) PRIMARY KEY,
    ModelName  NVARCHAR(100) NOT NULL UNIQUE
);
GO
IF OBJECT_ID('dbo.Categories', 'U') IS NULL
CREATE TABLE dbo.Categories (
    CategoryId    INT IDENTITY(1,1) PRIMARY KEY,
    CategoryName  NVARCHAR(100) NOT NULL UNIQUE
);
GO

/* ---------- Products ---------- */
IF OBJECT_ID('dbo.Products', 'U') IS NULL
CREATE TABLE dbo.Products (
    ProductId       NVARCHAR(12)   NOT NULL PRIMARY KEY,        -- P00001
    SKU             NVARCHAR(50)   NOT NULL UNIQUE,             -- unique internal code
    PartNumber      NVARCHAR(60)   NULL,
    ProductName     NVARCHAR(150)  NOT NULL,
    BrandId         INT            NOT NULL REFERENCES dbo.Brands(BrandId),
    ModelId         INT            NOT NULL REFERENCES dbo.BikeModels(ModelId),
    CategoryId      INT            NOT NULL REFERENCES dbo.Categories(CategoryId),
    CostPrice       DECIMAL(18,2)  NOT NULL DEFAULT 0,
    SellingPrice    DECIMAL(18,2)  NOT NULL DEFAULT 0,
    WholesalePrice  DECIMAL(18,2)  NOT NULL DEFAULT 0,
    MinimumStock    INT            NOT NULL DEFAULT 0,
    RackNumber      NVARCHAR(30)   NOT NULL,
    CurrentStock    INT            NOT NULL DEFAULT 0,
    IsActive        BIT            NOT NULL DEFAULT 1,
    CreatedAt       DATETIME       NOT NULL DEFAULT GETDATE(),
    UpdatedAt       DATETIME       NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_PartNumber')
    CREATE INDEX IX_Products_PartNumber ON dbo.Products(PartNumber);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_Name')
    CREATE INDEX IX_Products_Name ON dbo.Products(ProductName);
GO

/* Extra bike models a part fits (the main model is Products.ModelId) */
IF OBJECT_ID('dbo.ProductCompatibleModels', 'U') IS NULL
CREATE TABLE dbo.ProductCompatibleModels (
    ProductId  NVARCHAR(12) NOT NULL REFERENCES dbo.Products(ProductId) ON DELETE CASCADE,
    ModelId    INT          NOT NULL REFERENCES dbo.BikeModels(ModelId),
    PRIMARY KEY (ProductId, ModelId)
);
GO

/* ---------- Suppliers ---------- */
IF OBJECT_ID('dbo.Suppliers', 'U') IS NULL
CREATE TABLE dbo.Suppliers (
    SupplierId      NVARCHAR(10)  NOT NULL PRIMARY KEY,         -- S0001
    SupplierName    NVARCHAR(150) NOT NULL,
    ContactPerson   NVARCHAR(100) NULL,
    PhoneNumber     NVARCHAR(20)  NOT NULL,
    WhatsAppNumber  NVARCHAR(20)  NULL,
    Address         NVARCHAR(250) NULL,
    Email           NVARCHAR(100) NULL,
    IsActive        BIT           NOT NULL DEFAULT 1,
    CreatedAt       DATETIME      NOT NULL DEFAULT GETDATE()
);
GO

/* ---------- Customers ---------- */
IF OBJECT_ID('dbo.Customers', 'U') IS NULL
CREATE TABLE dbo.Customers (
    CustomerId          NVARCHAR(10)  NOT NULL PRIMARY KEY,     -- C0001 (C0000 = Walk-in)
    CustomerName        NVARCHAR(150) NOT NULL,
    PhoneNumber         NVARCHAR(20)  NOT NULL,
    WhatsAppNumber      NVARCHAR(20)  NULL,
    Address             NVARCHAR(250) NULL,
    CreditLimit         DECIMAL(18,2) NOT NULL DEFAULT 0,
    OutstandingBalance  DECIMAL(18,2) NOT NULL DEFAULT 0,
    IsActive            BIT           NOT NULL DEFAULT 1,
    CreatedAt           DATETIME      NOT NULL DEFAULT GETDATE()
);
GO

/* ---------- GRN (Goods Received Notes) ---------- */
IF OBJECT_ID('dbo.GRN', 'U') IS NULL
CREATE TABLE dbo.GRN (
    GRNNumber          NVARCHAR(20)  NOT NULL PRIMARY KEY,       -- GRN-000001
    GRNDate            DATETIME      NOT NULL DEFAULT GETDATE(),
    SupplierId         NVARCHAR(10)  NOT NULL REFERENCES dbo.Suppliers(SupplierId),
    SupplierInvoiceNo  NVARCHAR(50)  NULL,
    TotalAmount        DECIMAL(18,2) NOT NULL DEFAULT 0,
    PaidAmount         DECIMAL(18,2) NOT NULL DEFAULT 0,
    Remarks            NVARCHAR(250) NULL,
    UserId             NVARCHAR(10)  NOT NULL REFERENCES dbo.Users(UserId),
    CreatedAt          DATETIME      NOT NULL DEFAULT GETDATE()
);
GO
IF OBJECT_ID('dbo.GRNItems', 'U') IS NULL
CREATE TABLE dbo.GRNItems (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    GRNNumber       NVARCHAR(20)  NOT NULL REFERENCES dbo.GRN(GRNNumber) ON DELETE CASCADE,
    ProductId       NVARCHAR(12)  NOT NULL REFERENCES dbo.Products(ProductId),
    StockBefore     INT           NOT NULL,
    Quantity        INT           NOT NULL CHECK (Quantity > 0),
    CostPrice       DECIMAL(18,2) NOT NULL,
    SellingPrice    DECIMAL(18,2) NOT NULL,
    WholesalePrice  DECIMAL(18,2) NOT NULL,
    LineTotal       DECIMAL(18,2) NOT NULL
);
GO

/* Which bike model a GRN line was received for (optional) */
IF COL_LENGTH('dbo.GRNItems', 'ModelId') IS NULL
    ALTER TABLE dbo.GRNItems ADD ModelId INT NULL REFERENCES dbo.BikeModels(ModelId);
GO

/* ---------- Purchase returns (to supplier) ---------- */
IF OBJECT_ID('dbo.PurchaseReturns', 'U') IS NULL
CREATE TABLE dbo.PurchaseReturns (
    ReturnNumber  NVARCHAR(20)  NOT NULL PRIMARY KEY,            -- PR-000001
    ReturnDate    DATETIME      NOT NULL DEFAULT GETDATE(),
    SupplierId    NVARCHAR(10)  NOT NULL REFERENCES dbo.Suppliers(SupplierId),
    GRNNumber     NVARCHAR(20)  NULL,
    TotalAmount   DECIMAL(18,2) NOT NULL DEFAULT 0,
    Reason        NVARCHAR(250) NULL,
    UserId        NVARCHAR(10)  NOT NULL REFERENCES dbo.Users(UserId)
);
GO
IF OBJECT_ID('dbo.PurchaseReturnItems', 'U') IS NULL
CREATE TABLE dbo.PurchaseReturnItems (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    ReturnNumber  NVARCHAR(20)  NOT NULL REFERENCES dbo.PurchaseReturns(ReturnNumber) ON DELETE CASCADE,
    ProductId     NVARCHAR(12)  NOT NULL REFERENCES dbo.Products(ProductId),
    Quantity      INT           NOT NULL CHECK (Quantity > 0),
    CostPrice     DECIMAL(18,2) NOT NULL,
    LineTotal     DECIMAL(18,2) NOT NULL
);
GO

/* ---------- Supplier payments ---------- */
IF OBJECT_ID('dbo.SupplierPayments', 'U') IS NULL
CREATE TABLE dbo.SupplierPayments (
    PaymentId    INT IDENTITY(1,1) PRIMARY KEY,
    SupplierId   NVARCHAR(10)  NOT NULL REFERENCES dbo.Suppliers(SupplierId),
    PaymentDate  DATETIME      NOT NULL DEFAULT GETDATE(),
    Amount       DECIMAL(18,2) NOT NULL CHECK (Amount > 0),
    Method       NVARCHAR(30)  NOT NULL,
    Remarks      NVARCHAR(250) NULL,
    UserId       NVARCHAR(10)  NOT NULL REFERENCES dbo.Users(UserId)
);
GO

/* ---------- Sales ---------- */
IF OBJECT_ID('dbo.Sales', 'U') IS NULL
CREATE TABLE dbo.Sales (
    InvoiceNumber     NVARCHAR(20)  NOT NULL PRIMARY KEY,         -- INV-000001
    SaleDate          DATETIME      NOT NULL DEFAULT GETDATE(),
    UserId            NVARCHAR(10)  NOT NULL REFERENCES dbo.Users(UserId),
    CustomerId        NVARCHAR(10)  NOT NULL REFERENCES dbo.Customers(CustomerId),
    BikeNumber        NVARCHAR(20)  NULL,
    PriceType         NVARCHAR(10)  NOT NULL DEFAULT 'Retail',
    SubTotal          DECIMAL(18,2) NOT NULL,                     -- sum(qty * unit price)
    ItemDiscount      DECIMAL(18,2) NOT NULL DEFAULT 0,
    BillDiscount      DECIMAL(18,2) NOT NULL DEFAULT 0,
    NetTotal          DECIMAL(18,2) NOT NULL,
    TenderedAmount    DECIMAL(18,2) NOT NULL DEFAULT 0,           -- money given by customer
    ChangeAmount      DECIMAL(18,2) NOT NULL DEFAULT 0,
    CreditAmount      DECIMAL(18,2) NOT NULL DEFAULT 0,           -- added to customer balance
    PaymentMethod     NVARCHAR(20)  NOT NULL,                     -- Cash/Card/Bank Transfer/Credit/Split
    PaymentReference  NVARCHAR(60)  NULL,
    CreditApprovedBy  NVARCHAR(50)  NULL,
    Status            NVARCHAR(15)  NOT NULL DEFAULT 'Completed'
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Sales_SaleDate')
    CREATE INDEX IX_Sales_SaleDate ON dbo.Sales(SaleDate);
GO
IF OBJECT_ID('dbo.SaleItems', 'U') IS NULL
CREATE TABLE dbo.SaleItems (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceNumber   NVARCHAR(20)  NOT NULL REFERENCES dbo.Sales(InvoiceNumber) ON DELETE CASCADE,
    ProductId       NVARCHAR(12)  NOT NULL REFERENCES dbo.Products(ProductId),
    Quantity        INT           NOT NULL CHECK (Quantity > 0),
    UnitPrice       DECIMAL(18,2) NOT NULL,
    CostPrice       DECIMAL(18,2) NOT NULL,                       -- cost at the time of sale
    DiscountAmount  DECIMAL(18,2) NOT NULL DEFAULT 0,
    LineTotal       DECIMAL(18,2) NOT NULL                        -- qty*price - discount
);
GO
IF OBJECT_ID('dbo.SalePayments', 'U') IS NULL
CREATE TABLE dbo.SalePayments (
    Id             INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceNumber  NVARCHAR(20)  NOT NULL REFERENCES dbo.Sales(InvoiceNumber) ON DELETE CASCADE,
    Method         NVARCHAR(20)  NOT NULL,                        -- Cash/Card/Bank Transfer/Credit
    Amount         DECIMAL(18,2) NOT NULL,                        -- amount applied to the bill
    Reference      NVARCHAR(60)  NULL
);
GO

/* ---------- Held bills ---------- */
IF OBJECT_ID('dbo.HeldBills', 'U') IS NULL
CREATE TABLE dbo.HeldBills (
    HoldId        INT IDENTITY(1,1) PRIMARY KEY,
    HoldDate      DATETIME      NOT NULL DEFAULT GETDATE(),
    UserId        NVARCHAR(10)  NOT NULL REFERENCES dbo.Users(UserId),
    CustomerId    NVARCHAR(10)  NOT NULL REFERENCES dbo.Customers(CustomerId),
    BikeNumber    NVARCHAR(20)  NULL,
    PriceType     NVARCHAR(10)  NOT NULL DEFAULT 'Retail',
    BillDiscount  DECIMAL(18,2) NOT NULL DEFAULT 0,
    Note          NVARCHAR(150) NULL
);
GO
IF OBJECT_ID('dbo.HeldBillItems', 'U') IS NULL
CREATE TABLE dbo.HeldBillItems (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    HoldId          INT           NOT NULL REFERENCES dbo.HeldBills(HoldId) ON DELETE CASCADE,
    ProductId       NVARCHAR(12)  NOT NULL REFERENCES dbo.Products(ProductId),
    Quantity        INT           NOT NULL,
    UnitPrice       DECIMAL(18,2) NOT NULL,
    DiscountAmount  DECIMAL(18,2) NOT NULL DEFAULT 0
);
GO

/* ---------- Customer credit payments ---------- */
IF OBJECT_ID('dbo.CustomerPayments', 'U') IS NULL
CREATE TABLE dbo.CustomerPayments (
    PaymentId    INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId   NVARCHAR(10)  NOT NULL REFERENCES dbo.Customers(CustomerId),
    PaymentDate  DATETIME      NOT NULL DEFAULT GETDATE(),
    Amount       DECIMAL(18,2) NOT NULL CHECK (Amount > 0),
    Method       NVARCHAR(30)  NOT NULL,
    Remarks      NVARCHAR(250) NULL,
    UserId       NVARCHAR(10)  NOT NULL REFERENCES dbo.Users(UserId)
);
GO

/* ---------- Expenses (used for Net Profit) ---------- */
IF OBJECT_ID('dbo.Expenses', 'U') IS NULL
CREATE TABLE dbo.Expenses (
    ExpenseId    INT IDENTITY(1,1) PRIMARY KEY,
    ExpenseDate  DATETIME      NOT NULL DEFAULT GETDATE(),
    Category     NVARCHAR(60)  NOT NULL,
    Description  NVARCHAR(250) NULL,
    Amount       DECIMAL(18,2) NOT NULL CHECK (Amount > 0),
    UserId       NVARCHAR(10)  NOT NULL REFERENCES dbo.Users(UserId)
);
GO

/* ---------- Stock movement history ---------- */
IF OBJECT_ID('dbo.StockMovements', 'U') IS NULL
CREATE TABLE dbo.StockMovements (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    MovementDate  DATETIME      NOT NULL DEFAULT GETDATE(),
    ProductId     NVARCHAR(12)  NOT NULL REFERENCES dbo.Products(ProductId) ON DELETE CASCADE,
    MovementType  NVARCHAR(20)  NOT NULL,      -- OPENING / GRN / SALE / PURCHASE_RETURN / ADJUSTMENT
    Quantity      INT           NOT NULL,      -- + in, - out
    BalanceAfter  INT           NOT NULL,
    Reference     NVARCHAR(30)  NULL,
    UserId        NVARCHAR(10)  NULL
);
GO

/* ---------- Sales returns (customer brings an item back) ---------- */
IF OBJECT_ID('dbo.SalesReturns', 'U') IS NULL
CREATE TABLE dbo.SalesReturns (
    ReturnNumber   NVARCHAR(20)  NOT NULL PRIMARY KEY,                -- SR-000001
    ReturnDate     DATETIME      NOT NULL DEFAULT GETDATE(),
    InvoiceNumber  NVARCHAR(20)  NOT NULL REFERENCES dbo.Sales(InvoiceNumber),
    CustomerId     NVARCHAR(10)  NOT NULL REFERENCES dbo.Customers(CustomerId),
    TotalAmount    DECIMAL(18,2) NOT NULL,                            -- value of the returned goods
    CreditReduced  DECIMAL(18,2) NOT NULL DEFAULT 0,                  -- taken off the customer's outstanding balance
    CashRefund     DECIMAL(18,2) NOT NULL DEFAULT 0,                  -- paid back to the customer
    Reason         NVARCHAR(250) NULL,
    UserId         NVARCHAR(10)  NOT NULL REFERENCES dbo.Users(UserId)
);
GO
IF OBJECT_ID('dbo.SalesReturnItems', 'U') IS NULL
CREATE TABLE dbo.SalesReturnItems (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    ReturnNumber  NVARCHAR(20)  NOT NULL REFERENCES dbo.SalesReturns(ReturnNumber) ON DELETE CASCADE,
    SaleItemId    INT           NOT NULL REFERENCES dbo.SaleItems(Id),
    ProductId     NVARCHAR(12)  NOT NULL REFERENCES dbo.Products(ProductId),
    Quantity      INT           NOT NULL CHECK (Quantity > 0),
    UnitPrice     DECIMAL(18,2) NOT NULL,                             -- refund value per unit (after discounts)
    CostPrice     DECIMAL(18,2) NOT NULL,
    LineTotal     DECIMAL(18,2) NOT NULL                              -- refund value for the returned quantity
);
GO

/* ---------- Views used by dashboard and reports ---------- */
CREATE OR ALTER VIEW dbo.vw_SalesWithCost AS
SELECT  s.InvoiceNumber, s.SaleDate, s.UserId, s.CustomerId, s.BikeNumber, s.PaymentMethod,
        s.SubTotal, s.ItemDiscount, s.BillDiscount,
        s.NetTotal - ISNULL(r.ReturnAmount, 0)                                   AS NetTotal,      -- net of sales returns
        s.CreditAmount,
        ISNULL(c.Cogs, 0) - ISNULL(r.ReturnCost, 0)                              AS Cogs,
        (s.NetTotal - ISNULL(r.ReturnAmount, 0)) - (ISNULL(c.Cogs, 0) - ISNULL(r.ReturnCost, 0)) AS GrossProfit
FROM dbo.Sales s
OUTER APPLY (SELECT SUM(si.CostPrice * si.Quantity) AS Cogs
             FROM dbo.SaleItems si WHERE si.InvoiceNumber = s.InvoiceNumber) c
OUTER APPLY (SELECT SUM(ri.LineTotal) AS ReturnAmount, SUM(ri.CostPrice * ri.Quantity) AS ReturnCost
             FROM dbo.SalesReturnItems ri JOIN dbo.SalesReturns sr ON sr.ReturnNumber = ri.ReturnNumber
             WHERE sr.InvoiceNumber = s.InvoiceNumber) r
WHERE s.Status = 'Completed';
GO

/* One row per sold line; the bill discount is shared across lines
   so product / category totals add up to the invoice net totals. */
CREATE OR ALTER VIEW dbo.vw_SaleLines AS
SELECT  si.InvoiceNumber, s.SaleDate, si.ProductId,
        si.Quantity - ISNULL(r.Qty, 0)               AS Quantity,                -- net of sales returns
        si.UnitPrice, si.DiscountAmount,
        CAST(si.LineTotal * CASE WHEN (s.SubTotal - s.ItemDiscount) > 0
                                 THEN s.NetTotal / (s.SubTotal - s.ItemDiscount) ELSE 0 END
             - ISNULL(r.Amount, 0) AS DECIMAL(18,2)) AS NetRevenue,
        CAST(si.CostPrice * (si.Quantity - ISNULL(r.Qty, 0)) AS DECIMAL(18,2)) AS LineCost
FROM dbo.SaleItems si
JOIN dbo.Sales s ON s.InvoiceNumber = si.InvoiceNumber
OUTER APPLY (SELECT SUM(Quantity) AS Qty, SUM(LineTotal) AS Amount
             FROM dbo.SalesReturnItems WHERE SaleItemId = si.Id) r
WHERE s.Status = 'Completed';
GO

/* Supplier payable = GRN totals - paid on GRN - later payments - purchase returns */
CREATE OR ALTER VIEW dbo.vw_SupplierBalance AS
SELECT  sp.SupplierId, sp.SupplierName,
        ISNULL(g.Purchases, 0)  AS TotalPurchases,
        ISNULL(g.PaidOnGrn, 0) + ISNULL(p.Paid, 0) AS TotalPaid,
        ISNULL(r.Returns, 0)    AS TotalReturns,
        ISNULL(g.Purchases, 0) - ISNULL(g.PaidOnGrn, 0) - ISNULL(p.Paid, 0) - ISNULL(r.Returns, 0) AS Payable
FROM dbo.Suppliers sp
OUTER APPLY (SELECT SUM(TotalAmount) AS Purchases, SUM(PaidAmount) AS PaidOnGrn
             FROM dbo.GRN WHERE SupplierId = sp.SupplierId) g
OUTER APPLY (SELECT SUM(Amount) AS Paid FROM dbo.SupplierPayments WHERE SupplierId = sp.SupplierId) p
OUTER APPLY (SELECT SUM(TotalAmount) AS Returns FROM dbo.PurchaseReturns WHERE SupplierId = sp.SupplierId) r;
GO

/* ---------- Default data ---------- */
IF NOT EXISTS (SELECT 1 FROM dbo.Customers WHERE CustomerId = 'C0000')
    INSERT INTO dbo.Customers (CustomerId, CustomerName, PhoneNumber, CreditLimit)
    VALUES ('C0000', 'Walk-in Customer', '0000000000', 0);
GO
IF NOT EXISTS (SELECT 1 FROM dbo.Categories)
    INSERT INTO dbo.Categories (CategoryName) VALUES
    ('Engine Parts'), ('Brake System'), ('Electrical'), ('Body Parts'), ('Tyres & Tubes'),
    ('Oil & Lubricants'), ('Filters'), ('Suspension'), ('Chain & Sprocket'), ('Cables'),
    ('Clutch Parts'), ('Lights & Indicators'), ('Accessories');
GO
IF NOT EXISTS (SELECT 1 FROM dbo.Brands)
    INSERT INTO dbo.Brands (BrandName) VALUES
    ('Bajaj Genuine'), ('Honda Genuine'), ('TVS Genuine'), ('Yamaha Genuine'), ('Hero Genuine'),
    ('Suzuki Genuine'), ('NGK'), ('Bosch'), ('Motul'), ('Castrol'), ('Rolon'), ('Uno Minda'), ('Generic');
GO
IF NOT EXISTS (SELECT 1 FROM dbo.BikeModels)
    INSERT INTO dbo.BikeModels (ModelName) VALUES
    ('Universal (All Bikes)'), ('Bajaj Pulsar 150'), ('Bajaj Pulsar 180'), ('Bajaj Discover 125'),
    ('Bajaj CT 100'), ('Bajaj Platina'), ('Honda CD 125'), ('Honda Dio'), ('Honda Hornet 160'),
    ('TVS Apache RTR 160'), ('TVS Metro'), ('TVS Wego'), ('Yamaha FZ'), ('Yamaha Ray ZR'),
    ('Hero Splendor'), ('Hero Pleasure'), ('Suzuki GN 125');
GO