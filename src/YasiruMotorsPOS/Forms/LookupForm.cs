namespace YasiruMotorsPOS.Forms;

public enum LookupKind { Brand, BikeModel, Category }

/// <summary>Add / rename / delete Brands, Bike Models and Categories (the "+" buttons).</summary>
public class LookupForm : Form
{
    private readonly LookupKind _kind;
    private readonly string _table, _idCol, _nameCol, _label;
    private readonly DataGridView _grid = Ui.Grid();
    private readonly TextBox _name = Ui.Txt(false, 100);
    public int? SelectedId { get; private set; }

    public LookupForm(LookupKind kind)
    {
        _kind = kind;
        (_table, _idCol, _nameCol, _label) = kind switch
        {
            LookupKind.Brand => ("Brands", "BrandId", "BrandName", "Brand"),
            LookupKind.BikeModel => ("BikeModels", "ModelId", "ModelName", "Bike Model"),
            _ => ("Categories", "CategoryId", "CategoryName", "Category")
        };
        Ui.StyleDialog(this, "Manage " + _label + "s", 520, 560);
        var root = Ui.Root(this, SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent, SizeType.AutoSize);
        root.Controls.Add(Ui.Header(_label + "s", "Add a new " + _label.ToLower() + " or select one"), 0, 0);

        var f = new FieldLayout(1, 100);
        f.Add(_label + " Name", _name, true);
        var buttons = Ui.Flow(
            Ui.Btn("Add", Theme.Success, (s, e) => AddItem(), 80),
            Ui.Btn("Rename", Theme.Warning, (s, e) => RenameItem(), 80),
            Ui.Btn("Delete", Theme.Danger, (s, e) => DeleteItem(), 80));
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, BackColor = Theme.Surface };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.Controls.Add(f);
        top.Controls.Add(buttons);
        root.Controls.Add(Ui.Card(top), 0, 1);
        root.Controls.Add(Ui.Card(_grid, false, 0), 0, 2);

        var select = Ui.Btn("Select", Theme.Primary, (s, e) => SelectCurrent(), 100);
        var close = Ui.Btn("Close", Theme.Neutral, (s, e) => DialogResult = DialogResult.Cancel, 90);
        var bottom = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        bottom.Controls.Add(close);
        bottom.Controls.Add(select);
        root.Controls.Add(bottom, 0, 3);

        _grid.CellClick += (s, e) => { if (e.RowIndex >= 0) _name.Text = Conv.Str(_grid.Rows[e.RowIndex].Cells["Name"].Value); };
        _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) SelectCurrent(); };
        _name.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddItem(); } };
        Load += (s, e) => LoadGrid();
        CancelButton = close;
    }

    private void LoadGrid() => Ui.Try(() =>
    {
        _grid.DataSource = Db.Query($"SELECT {_idCol} AS Id, {_nameCol} AS Name FROM {_table} ORDER BY {_nameCol}");
        _grid.Columns["Id"].Visible = false;
    });

    private int? CurrentId => _grid.CurrentRow == null ? (int?)null : Conv.Int(_grid.CurrentRow.Cells["Id"].Value);

    private void AddItem()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0) { Ui.Warn("Enter a name."); return; }
        Ui.Try(() =>
        {
            if (Db.Int($"SELECT COUNT(*) FROM {_table} WHERE {_nameCol} = @n", ("@n", name)) > 0)
                throw new BusinessException("This name already exists.");
            var id = Conv.Int(Db.Scalar($"INSERT INTO {_table} ({_nameCol}) OUTPUT INSERTED.{_idCol} VALUES (@n)", ("@n", name)));
            SelectedId = id;
            DialogResult = DialogResult.OK; // add & return immediately
        });
    }

    private void RenameItem()
    {
        var id = CurrentId;
        var name = _name.Text.Trim();
        if (id == null || name.Length == 0) { Ui.Warn("Select an item and type the new name."); return; }
        if (Ui.Try(() => Db.Execute($"UPDATE {_table} SET {_nameCol} = @n WHERE {_idCol} = @id", ("@n", name), ("@id", id.Value))))
            LoadGrid();
    }

    private void DeleteItem()
    {
        var id = CurrentId;
        if (id == null) { Ui.Warn("Select an item first."); return; }
        if (!Ui.Confirm("Delete the selected " + _label.ToLower() + "?")) return;
        if (Ui.Try(() => Db.Execute($"DELETE FROM {_table} WHERE {_idCol} = @id", ("@id", id.Value))))
        {
            _name.Clear();
            LoadGrid();
        }
    }

    private void SelectCurrent()
    {
        var id = CurrentId;
        if (id == null) return;
        SelectedId = id;
        DialogResult = DialogResult.OK;
    }
}
