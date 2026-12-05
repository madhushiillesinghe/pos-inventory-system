namespace YasiruMotorsPOS.Forms;

/// <summary>Shop expenses (rent, salary, electricity...). Used to calculate Net Profit.</summary>
public class ExpenseForm : MasterFormBase
{
    private readonly TextBox _id = Ui.Txt(true);
    private readonly DateTimePicker _date = Ui.Date();
    private readonly ComboBox _category = Ui.Combo(true);
    private readonly TextBox _description = Ui.Txt(false, 250);
    private readonly TextBox _amount = Ui.MoneyBox();

    public ExpenseForm() : base("Expenses", "Record shop expenses - used for the Net Profit report", 2, "Search description / category")
    {
        _category.Items.AddRange(Constants.ExpenseCategories);
        _date.Anchor = AnchorStyles.Left;
        Fields.Add("Expense ID", _id);
        Fields.Add("Date", _date, true);
        Fields.Add("Category", _category, true);
        Fields.Add("Amount (Rs.)", _amount, true);
        Fields.Add("Description", _description, false, 2);
    }

    protected override string KeyColumn => "ID";

    protected override DataTable LoadData(string search) => Db.Query(
        @"SELECT TOP 1000 ExpenseId AS [ID], ExpenseDate AS [Date], Category, Description, Amount, UserId AS [Entered By]
          FROM Expenses WHERE @s = '' OR Description LIKE @l OR Category LIKE @l ORDER BY ExpenseDate DESC, ExpenseId DESC",
        ("@s", search), ("@l", "%" + Repo.EscapeLike(search) + "%"));

    protected override void ClearFields()
    {
        _id.Text = "(new)";
        _date.Value = DateTime.Today;
        _category.Text = "";
        _description.Clear();
        _amount.Clear();
    }

    protected override void LoadRecord(string id)
    {
        var r = Db.Row("SELECT * FROM Expenses WHERE ExpenseId = @id", ("@id", Conv.Int(id)));
        if (r == null) return;
        _id.Text = id;
        _date.Value = Convert.ToDateTime(r["ExpenseDate"]);
        _category.Text = Conv.Str(r["Category"]);
        _description.Text = Conv.Str(r["Description"]);
        _amount.Text = Conv.Dec(r["Amount"]).ToString("0.00", CultureInfo.InvariantCulture);
    }

    private bool ValidateInput()
    {
        var v = new ValidationList();
        v.Required(_category, "Category");
        if (Validators.Money(_amount.Text) <= 0) v.Add(_amount, "Amount must be greater than zero.");
        return v.Ok;
    }

    protected override bool Insert()
    {
        if (!ValidateInput()) return false;
        Db.Execute("INSERT INTO Expenses (ExpenseDate, Category, Description, Amount, UserId) VALUES (@d, @c, @ds, @a, @u)",
            ("@d", _date.Value.Date), ("@c", _category.Text.Trim()), ("@ds", Conv.DbNullIfEmpty(_description.Text)),
            ("@a", Validators.Money(_amount.Text)), ("@u", Session.User.UserId));
        return true;
    }

    protected override bool UpdateRecord()
    {
        if (!ValidateInput()) return false;
        Db.Execute("UPDATE Expenses SET ExpenseDate = @d, Category = @c, Description = @ds, Amount = @a WHERE ExpenseId = @id",
            ("@id", Conv.Int(EditingId)), ("@d", _date.Value.Date), ("@c", _category.Text.Trim()),
            ("@ds", Conv.DbNullIfEmpty(_description.Text)), ("@a", Validators.Money(_amount.Text)));
        return true;
    }

    protected override bool DeleteRecord()
    {
        Db.Execute("DELETE FROM Expenses WHERE ExpenseId = @id", ("@id", Conv.Int(EditingId)));
        return true;
    }
}
