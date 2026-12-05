/* =====================================================================
   OPTIONAL demo data for testing (run AFTER 01_Schema.sql, or after the
   app has started once). Do NOT run on your live shop database.
   ===================================================================== */
USE YasiruMotorsPOS;
GO

IF NOT EXISTS (SELECT 1 FROM Suppliers WHERE SupplierId = 'S0001')
INSERT INTO Suppliers (SupplierId, SupplierName, ContactPerson, PhoneNumber, WhatsAppNumber, Address, Email) VALUES
 ('S0001', 'Lanka Auto Parts (Pvt) Ltd', 'Mr. Perera',   '0112345678', '0771234567', 'Panchikawatta, Colombo 10', 'sales@lankaauto.lk'),
 ('S0002', 'Bike World Distributors',    'Mr. Fernando', '0812233445', '0712233445', 'Kandy Road, Kurunegala',    NULL);
GO

IF NOT EXISTS (SELECT 1 FROM Customers WHERE CustomerId = 'C0001')
INSERT INTO Customers (CustomerId, CustomerName, PhoneNumber, WhatsAppNumber, Address, CreditLimit) VALUES
 ('C0001', 'Kamal Garage',    '0779876543', '0779876543', 'Main Street, Gampaha', 50000),
 ('C0002', 'Nimal Silva',     '0715556677', NULL,         'Negombo',               0);
GO

DECLARE @p TABLE (Id NVARCHAR(12), Sku NVARCHAR(50), PartNo NVARCHAR(60), Name NVARCHAR(150), Brand NVARCHAR(100),
                  Model NVARCHAR(100), Cat NVARCHAR(100), Cost DECIMAL(18,2), Sell DECIMAL(18,2), Whole DECIMAL(18,2),
                  MinS INT, Rack NVARCHAR(30), Stock INT);
INSERT INTO @p VALUES
 ('P00001','YM-00001','JE201112','Brake Shoe Set (Rear)',           'Bajaj Genuine','Bajaj Pulsar 150','Brake System',     850,1250,1100, 5,'A-01',20),
 ('P00002','YM-00002','CPR8EA-9','Spark Plug CPR8EA-9',             'NGK',          'Universal (All Bikes)','Engine Parts',  420, 650, 580,10,'A-02',40),
 ('P00003','YM-00003','MOT-3000','Engine Oil 4T 20W-40 1L',          'Motul',        'Universal (All Bikes)','Oil & Lubricants',1650,2100,1950,12,'B-01',30),
 ('P00004','YM-00004','CK-428H', 'Chain Sprocket Kit 428H',          'Rolon',        'Bajaj CT 100','Chain & Sprocket',      3200,4500,4100, 3,'C-03', 6),
 ('P00005','YM-00005','DJ111045','Clutch Cable',                     'Bajaj Genuine','Bajaj Discover 125','Cables',           380, 600, 520, 5,'D-01',15),
 ('P00006','YM-00006','AF-HD160','Air Filter Element',               'Honda Genuine','Honda Hornet 160','Filters',            900,1350,1200, 4,'A-05', 3),
 ('P00007','YM-00007','HL-12V35','Headlight Bulb 12V 35/35W',        'Uno Minda',    'Universal (All Bikes)','Lights & Indicators',180, 300, 260,10,'E-02',50),
 ('P00008','YM-00008','TT-275-18','Tyre Tube 2.75-18',               'Generic',      'Universal (All Bikes)','Tyres & Tubes',  950,1400,1250, 5,'F-01', 0),
 ('P00009','YM-00009','FZ-BP-F', 'Front Disc Brake Pads',            'Yamaha Genuine','Yamaha FZ','Brake System',             1100,1650,1500, 4,'A-01', 8),
 ('P00010','YM-00010','TVS-CP-01','Clutch Plate Set',                'TVS Genuine',  'TVS Apache RTR 160','Clutch Parts',     2400,3300,3000, 2,'C-01', 2);

INSERT INTO Products (ProductId, SKU, PartNumber, ProductName, BrandId, ModelId, CategoryId, CostPrice, SellingPrice,
                      WholesalePrice, MinimumStock, RackNumber, CurrentStock)
SELECT x.Id, x.Sku, x.PartNo, x.Name, b.BrandId, m.ModelId, c.CategoryId, x.Cost, x.Sell, x.Whole, x.MinS, x.Rack, x.Stock
FROM @p x
JOIN Brands b ON b.BrandName = x.Brand
JOIN BikeModels m ON m.ModelName = x.Model
JOIN Categories c ON c.CategoryName = x.Cat
WHERE NOT EXISTS (SELECT 1 FROM Products WHERE ProductId = x.Id OR SKU = x.Sku);

INSERT INTO StockMovements (ProductId, MovementType, Quantity, BalanceAfter, Reference, UserId)
SELECT p.ProductId, 'OPENING', p.CurrentStock, p.CurrentStock, 'Sample data', 'U0001'
FROM Products p JOIN @p x ON x.Id = p.ProductId
WHERE p.CurrentStock > 0 AND NOT EXISTS (SELECT 1 FROM StockMovements s WHERE s.ProductId = p.ProductId);

/* brake shoe also fits Pulsar 180 + Discover 125 */
INSERT INTO ProductCompatibleModels (ProductId, ModelId)
SELECT 'P00001', ModelId FROM BikeModels
WHERE ModelName IN ('Bajaj Pulsar 180', 'Bajaj Discover 125')
  AND NOT EXISTS (SELECT 1 FROM ProductCompatibleModels WHERE ProductId = 'P00001' AND ModelId = BikeModels.ModelId);
GO
