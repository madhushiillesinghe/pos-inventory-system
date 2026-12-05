namespace YasiruMotorsPOS.UI;

/// <summary>
/// Base for the data-entry forms (Users, Products, Suppliers, Customers, Expenses).
/// Layout: header / fields card + buttons / search bar / grid.
/// Buttons: New, Save, Update, Delete, Clear, Search.
/// </summary>
public abstract class MasterFormBase : Form
{
    protected readonly FieldLayout Fields;
    protected readonly FlowLayoutPanel ButtonBar;
    protected readonly TextBox SearchBox;
    protected readonly DataGridView Grid;
    protected readonly Label CountLabel;
    protected readonly Button BtnNew, BtnSave, BtnUpdate, BtnDelete, BtnClear, BtnSearch;
    private readonly Timer _searchTimer = new Timer { Interval = 350 };

    /// <summary>Key of the record currently loaded for editing (null = new record).</summary>
    protected string EditingId { get; private set; }
    protected bool IsEditing => EditingId != null;

    protected MasterFormBase(string title, string subtitle, int pairs = 2, string searchHint = "Search")
    {
        Ui.StyleForm(this, title, 1150, 740);
        var root = Ui.Root(this, SizeType.AutoSize, SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent);
        root.Controls.Add(Ui.Header(title, subtitle), 0, 0);

        Fields = new FieldLayout(pairs);
        ButtonBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 10, 0, 0), BackColor = Theme.Surface };
        BtnNew = AddButton("New", Theme.Primary, (s, e) => ClearForm());
        BtnSave = AddButton("Save", Theme.Success, (s, e) => DoSave());
        BtnUpdate = AddButton("Update", Theme.Warning, (s, e) => DoUpdate());
        BtnDelete = AddButton("Delete", Theme.Danger, (s, e) => DoDelete());
        BtnClear = AddButton("Clear", Theme.Neutral, (s, e) => ClearForm());

        var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = Theme.Surface };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.Controls.Add(Fields);
        top.Controls.Add(ButtonBar);
        root.Controls.Add(Ui.Card(top), 0, 1);

        SearchBox = Ui.Txt();
        SearchBox.Width = 340;
        SearchBox.Anchor = AnchorStyles.Left;
        BtnSearch = Ui.Btn("Search", Theme.Primary, (s, e) => RefreshGrid(), 90, 30);
        var showAll = Ui.Btn("Show All", Theme.Neutral, (s, e) => { SearchBox.Clear(); RefreshGrid(); }, 90, 30);
        CountLabel = Ui.Lbl("", Theme.Small, Theme.Muted);
        var searchBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 0, 6) };
        searchBar.Controls.AddRange(new Control[] { Ui.Lbl(searchHint + ":", Theme.BodyBold), SearchBox, BtnSearch, showAll, CountLabel });
        root.Controls.Add(searchBar, 0, 2);

        Grid = Ui.Grid();
        root.Controls.Add(Ui.Card(Grid, false, 0), 0, 3);

        Grid.CellClick += (s, e) =>
        {
            if (e.RowIndex < 0) return;
            var id = Conv.Str(Grid.Rows[e.RowIndex].Cells[KeyColumn].Value);
            if (id.Length == 0) return;
            if (Ui.Try(() => LoadRecord(id))) SetEditing(id);
        };
        SearchBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; RefreshGrid(); } };
        SearchBox.TextChanged += (s, e) => { _searchTimer.Stop(); _searchTimer.Start(); };
        _searchTimer.Tick += (s, e) => { _searchTimer.Stop(); RefreshGrid(); };
    }

    /// <summary>Name of the grid column holding the record key.</summary>
    protected abstract string KeyColumn { get; }
    protected abstract DataTable LoadData(string search);
    protected abstract void ClearFields();
    protected abstract void LoadRecord(string id);
    protected abstract bool Insert();
    protected abstract bool UpdateRecord();
    protected abstract bool DeleteRecord();
    protected virtual void InitData() { }

    protected Button AddButton(string text, Color color, EventHandler handler, int width = 110)
    {
        var b = Ui.Btn(text, color, handler, width);
        ButtonBar.Controls.Add(b);
        return b;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Ui.Try(() => { InitData(); ClearForm(); RefreshGrid(); });
    }

    protected void ClearForm()
    {
        SetEditing(null);
        Ui.Try(ClearFields);
    }

    protected void SetEditing(string id)
    {
        EditingId = id;
        BtnSave.Enabled = id == null;
        BtnUpdate.Enabled = id != null;
        BtnDelete.Enabled = id != null;
    }

    protected void RefreshGrid()
    {
        Ui.Try(() =>
        {
            var dt = LoadData(SearchBox.Text.Trim());
            Grid.DataSource = dt;
            CountLabel.Text = $"{dt.Rows.Count} record(s)";
            OnGridLoaded();
        });
    }

    protected virtual void OnGridLoaded() { }

    private void DoSave()
    {
        if (IsEditing) { Ui.Warn("You are editing an existing record. Use Update, or click New first."); return; }
        bool ok = false;
        Ui.Try(() => ok = Insert());
        if (!ok) return;
        Ui.Info("Saved successfully.");
        ClearForm();
        RefreshGrid();
    }

    private void DoUpdate()
    {
        if (!IsEditing) { Ui.Warn("Select a record from the list first."); return; }
        bool ok = false;
        Ui.Try(() => ok = UpdateRecord());
        if (!ok) return;
        Ui.Info("Updated successfully.");
        ClearForm();
        RefreshGrid();
    }

    private void DoDelete()
    {
        if (!IsEditing) { Ui.Warn("Select a record from the list first."); return; }
        if (!Ui.Confirm("Delete the selected record?")) return;
        bool ok = false;
        Ui.Try(() => ok = DeleteRecord());
        if (!ok) return;
        ClearForm();
        RefreshGrid();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _searchTimer.Dispose();
        base.Dispose(disposing);
    }
}
