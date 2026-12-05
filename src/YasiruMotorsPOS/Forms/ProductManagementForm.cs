namespace YasiruMotorsPOS.Forms;

/// <summary>04 - Product (spare part) management.</summary>
public class ProductManagementForm : MasterFormBase
{
    private sealed class ModelItem
    {
        public int Id; public string Name;
        public override string ToString() => Name;
    }

    private readonly TextBox _id = Ui.Txt(true);
    private readonly TextBox _sku = Ui.Txt(false, 50);
    private readonly TextBox _partNo = Ui.Txt(false, 60);
    private readonly TextBox _name = Ui.Txt(false, 150);
    private readonly ComboBox _brand = Ui.Combo(true);
    private readonly ComboBox _model = Ui.Combo(true);
    private readonly ComboBox _category = Ui.Combo(true);
    private readonly TextBox _cost = Ui.MoneyBox();
    private readonly TextBox _selling = Ui.MoneyBox();
    private readonly TextBox _wholesale = Ui.MoneyBox();
    private readonly TextBox _minStock = Ui.IntBox();
    private readonly TextBox _rack = Ui.Txt(false, 30);
    private readonly TextBox _stock = Ui.IntBox();
    private readonly Label _margin = Ui.Lbl("", Theme.Small, Theme.Muted);
    private readonly CheckedListBox _compatible = new CheckedListBox
    {
        CheckOnClick = true, Height = 66, MultiColumn = true, ColumnWidth = 190, Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.FixedSingle, Font = Theme.Body, IntegralHeight = false
    };
    private int _loadedStock;

    public ProductManagementForm() : base("Product Management", "Spare parts, prices, stock levels and rack locations", 3,
        "Search product name / part number / SKU")
    {
        Fields.Add("Product ID", _id, true);
        Fields.Add("SKU Code", Ui.WithButton(_sku, Ui.Btn("Auto", Theme.Neutral, (s, e) => Ui.Try(() => _sku.Text = IdGenerator.Sku()), 52, 27)), true);
        Fields.Add("Part Number", _partNo);
        Fields.Add("Product Name", _name, true, 2);
        Fields.Add("Rack Number", _rack, true);
        Fields.Add("Brand", Ui.WithButton(_brand, Ui.SmallPlus((s, e) => AddLookup(LookupKind.Brand, _brand))), true);
        Fields.Add("Bike Model", Ui.WithButton(_model, Ui.SmallPlus((s, e) => AddLookup(LookupKind.BikeModel, _model))), true);
        Fields.Add("Category", Ui.WithButton(_category, Ui.SmallPlus((s, e) => AddLookup(LookupKind.Category, _category))), true);
        Fields.Add("Cost Price", _cost, true);
        Fields.Add("Selling Price", _selling, true);
        Fields.Add("Wholesale Price", _wholesale, true);
        Fields.Add("Minimum Stock", _minStock, true);
        Fields.Add("Current Stock", _stock, true);
        Fields.Add("Profit Margin", _margin);
        Fields.Add("Also fits models", _compatible, false, 3);

        _cost.TextChanged += (s, e) => ShowMargin();
        _selling.TextChanged += (s, e) => ShowMargin();
        AddButton("View Details", Theme.Teal, (s, e) => ViewDetails(), 120);
        Grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ViewDetails(); };
    }

    protected override string KeyColumn => "Product ID";

    protected override void InitData()
    {
        Ui.Bind(_brand, Repo.Brands(), "BrandId", "BrandName");
        Ui.Bind(_model, Repo.Models(), "ModelId", "ModelName");
        Ui.Bind(_category, Repo.Categories(), "CategoryId", "CategoryName");
        LoadCompatibleList();
    }

    private void LoadCompatibleList()
    {
        var checkedIds = CheckedModelIds();
        _compatible.Items.Clear();
        foreach (DataRow r in Repo.Models().Rows)
        {
            var item = new ModelItem { Id = Conv.Int(r["ModelId"]), Name = Conv.Str(r["ModelName"]) };
            _compatible.Items.Add(item, checkedIds.Contains(item.Id));
        }
    }

    private List<int> CheckedModelIds() => _compatible.CheckedItems.Cast<ModelItem>().Select(m => m.Id).ToList();

    private void AddLookup(LookupKind kind, ComboBox combo)
    {
        using var f = new LookupForm(kind);
        var result = f.ShowDialog(this);
        Ui.Try(() =>
        {
            var current = combo.SelectedValue;
            var dt = kind switch { LookupKind.Brand => Repo.Brands(), LookupKind.BikeModel => Repo.Models(), _ => Repo.Categories() };
            var vm = combo.ValueMember; var dm = combo.DisplayMember;
            Ui.Bind(combo, dt, vm, dm, result == DialogResult.OK && f.SelectedId.HasValue ? f.SelectedId.Value : current);
            if (kind == LookupKind.BikeModel) LoadCompatibleList();
        });
    }

    protected override DataTable LoadData(string search) => Repo.SearchProducts(search, "All", null, null, "All", 2000);

    protected override void OnGridLoaded()
    {
        foreach (DataGridViewRow row in Grid.Rows)
        {
            var stock = Conv.Int(row.Cells["Stock"].Value);
            var min = Conv.Int(row.Cells["Min Stock"].Value);
            if (stock <= 0) row.DefaultCellStyle.BackColor = Theme.OutStockBack;
            else if (stock <= min) row.DefaultCellStyle.BackColor = Theme.LowStockBack;
        }
    }

    private void ShowMargin()
    {
        var c = Validators.Money(_cost.Text);
        var s = Validators.Money(_selling.Text);
        if (c > 0 && s > 0)
        {
            var m = s - c;
            _margin.Text = $"Rs. {Ui.Money(m)}  ({m * 100 / c:0.#}% on cost)";
            _margin.ForeColor = m >= 0 ? Theme.Success : Theme.Danger;
        }
        else _margin.Text = "";
    }

    protected override void ClearFields()
    {
        _id.Text = IdGenerator.Product();
        _sku.Text = IdGenerator.Sku();
        foreach (var t in new[] { _partNo, _name, _rack }) t.Clear();
        _cost.Text = _selling.Text = _wholesale.Text = "";
        _minStock.Text = "5";
        _stock.Text = "0";
        _stock.ReadOnly = false;
        _brand.SelectedIndex = _model.SelectedIndex = _category.SelectedIndex = -1;
        _brand.Text = _model.Text = _category.Text = "";
        for (int i = 0; i < _compatible.Items.Count; i++) _compatible.SetItemChecked(i, false);
        _loadedStock = 0;
        _margin.Text = "";
        _name.Focus();
    }

    protected override void LoadRecord(string id)
    {
        var r = Repo.Product(id);
        if (r == null) return;
        _id.Text = Conv.Str(r["ProductId"]);
        _sku.Text = Conv.Str(r["SKU"]);
        _partNo.Text = Conv.Str(r["PartNumber"]);
        _name.Text = Conv.Str(r["ProductName"]);
        _brand.SelectedValue = Conv.Int(r["BrandId"]);
        _model.SelectedValue = Conv.Int(r["ModelId"]);
        _category.SelectedValue = Conv.Int(r["CategoryId"]);
        _cost.Text = Conv.Dec(r["CostPrice"]).ToString("0.00", CultureInfo.InvariantCulture);
        _selling.Text = Conv.Dec(r["SellingPrice"]).ToString("0.00", CultureInfo.InvariantCulture);
        _wholesale.Text = Conv.Dec(r["WholesalePrice"]).ToString("0.00", CultureInfo.InvariantCulture);
        _minStock.Text = Conv.Int(r["MinimumStock"]).ToString();
        _rack.Text = Conv.Str(r["RackNumber"]);
        _loadedStock = Conv.Int(r["CurrentStock"]);
        _stock.Text = _loadedStock.ToString();
        var compat = Db.Query("SELECT ModelId FROM ProductCompatibleModels WHERE ProductId = @id", ("@id", id))
            .Rows.Cast<DataRow>().Select(x => Conv.Int(x["ModelId"])).ToHashSet();
        for (int i = 0; i < _compatible.Items.Count; i++)
            _compatible.SetItemChecked(i, compat.Contains(((ModelItem)_compatible.Items[i]).Id));
    }

    private bool ValidateInput()
    {
        var v = new ValidationList();
        v.Required(_sku, "SKU Code");
        v.Required(_name, "Product Name");
        v.RequiredSelection(_brand, "Brand");
        v.RequiredSelection(_model, "Bike Model");
        v.RequiredSelection(_category, "Category");
        v.Required(_cost, "Cost Price");
        v.Required(_selling, "Selling Price");
        v.Required(_wholesale, "Wholesale Price");
        v.Required(_minStock, "Minimum Stock");
        v.Required(_rack, "Rack Number");
        v.Required(_stock, "Current Stock");
        if (_sku.Text.Trim().Length > 0 &&
            Db.Int("SELECT COUNT(*) FROM Products WHERE SKU = @s AND ProductId <> @id", ("@s", _sku.Text.Trim()), ("@id", _id.Text)) > 0)
            v.Add(_sku, "SKU Code already exists. SKU must be unique.");
        if (!v.Ok) return false;

        var cost = Validators.Money(_cost.Text);
        var sell = Validators.Money(_selling.Text);
        var whole = Validators.Money(_wholesale.Text);
        if (sell < cost && !Ui.Confirm("Selling price is LOWER than cost price. Save anyway?")) return false;
        if (whole > sell && !Ui.Confirm("Wholesale price is HIGHER than selling price. Save anyway?")) return false;
        if (whole < cost && !Ui.Confirm("Wholesale price is LOWER than cost price. Save anyway?")) return false;
        return true;
    }

    private (string, object)[] Params(string id) => new (string, object)[]
    {
        ("@id", id), ("@sku", _sku.Text.Trim()), ("@pn", Conv.DbNullIfEmpty(_partNo.Text)), ("@n", _name.Text.Trim()),
        ("@b", _brand.SelectedValue), ("@m", _model.SelectedValue), ("@c", _category.SelectedValue),
        ("@cp", Validators.Money(_cost.Text)), ("@sp", Validators.Money(_selling.Text)), ("@wp", Validators.Money(_wholesale.Text)),
        ("@min", Conv.Int(_minStock.Text)), ("@r", _rack.Text.Trim()), ("@st", Conv.Int(_stock.Text))
    };

    private void SaveCompatible(DbTx tx, string productId)
    {
        tx.Execute("DELETE FROM ProductCompatibleModels WHERE ProductId = @p", ("@p", productId));
        foreach (var mid in CheckedModelIds().Where(m => !Equals(m, _model.SelectedValue)))
            tx.Execute("INSERT INTO ProductCompatibleModels (ProductId, ModelId) VALUES (@p, @m)", ("@p", productId), ("@m", mid));
    }

    protected override bool Insert()
    {
        if (!ValidateInput()) return false;
        Db.Transaction(tx =>
        {
            var id = IdGenerator.Product(tx);
            tx.Execute(@"INSERT INTO Products (ProductId, SKU, PartNumber, ProductName, BrandId, ModelId, CategoryId,
                           CostPrice, SellingPrice, WholesalePrice, MinimumStock, RackNumber, CurrentStock)
                         VALUES (@id, @sku, @pn, @n, @b, @m, @c, @cp, @sp, @wp, @min, @r, @st)", Params(id));
            SaveCompatible(tx, id);
            var st = Conv.Int(_stock.Text);
            if (st != 0) Repo.LogStock(tx, id, "OPENING", st, "Opening stock");
        });
        return true;
    }

    protected override bool UpdateRecord()
    {
        if (!ValidateInput()) return false;
        var newStock = Conv.Int(_stock.Text);
        if (newStock != _loadedStock &&
            !Ui.Confirm($"Current stock will be changed from {_loadedStock} to {newStock} (stock adjustment). Continue?"))
            return false;
        Db.Transaction(tx =>
        {
            var dbStock = tx.Int("SELECT CurrentStock FROM Products WITH (UPDLOCK) WHERE ProductId = @id", ("@id", EditingId));
            tx.Execute(@"UPDATE Products SET SKU = @sku, PartNumber = @pn, ProductName = @n, BrandId = @b, ModelId = @m, CategoryId = @c,
                           CostPrice = @cp, SellingPrice = @sp, WholesalePrice = @wp, MinimumStock = @min, RackNumber = @r,
                           CurrentStock = @st, UpdatedAt = GETDATE()
                         WHERE ProductId = @id", Params(EditingId));
            SaveCompatible(tx, EditingId);
            if (newStock != dbStock) Repo.LogStock(tx, EditingId, "ADJUSTMENT", newStock - dbStock, "Manual adjustment");
        });
        return true;
    }

    protected override bool DeleteRecord()
    {
        var used = Db.Int(@"SELECT (SELECT COUNT(*) FROM SaleItems WHERE ProductId = @id) + (SELECT COUNT(*) FROM GRNItems WHERE ProductId = @id)
                                 + (SELECT COUNT(*) FROM PurchaseReturnItems WHERE ProductId = @id)", ("@id", EditingId));
        if (used > 0)
        {
            Db.Execute("UPDATE Products SET IsActive = 0, UpdatedAt = GETDATE() WHERE ProductId = @id", ("@id", EditingId));
            Ui.Info("This product has sales/purchase history, so it was hidden (deactivated) instead of deleted.");
        }
        else
        {
            Db.Transaction(tx =>
            {
                tx.Execute("DELETE FROM HeldBillItems WHERE ProductId = @id", ("@id", EditingId));
                tx.Execute("DELETE FROM Products WHERE ProductId = @id", ("@id", EditingId));
            });
            Ui.Info("Product deleted.");
        }
        return true;
    }

    private void ViewDetails()
    {
        var id = IsEditing ? EditingId : Ui.SelectedValue(Grid, KeyColumn);
        if (string.IsNullOrEmpty(id)) { Ui.Warn("Select a product first."); return; }
        using var f = new ProductDetailsForm(id);
        f.ShowDialog(this);
    }
}
