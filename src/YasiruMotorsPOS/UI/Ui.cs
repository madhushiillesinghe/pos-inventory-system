using System.Diagnostics;

namespace YasiruMotorsPOS.UI;

/// <summary>Factory helpers so every form looks the same.</summary>
public static class Ui
{
    // ---------------- controls ----------------
    public static Button Btn(string text, Color back, EventHandler onClick = null, int width = 110, int height = 36)
    {
        var b = new Button
        {
            Text = text,
            BackColor = back,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Width = width,
            Height = height,
            Font = Theme.BodyBold,
            Cursor = Cursors.Hand,
            Margin = new Padding(3),
            UseVisualStyleBackColor = false,
            TabStop = true
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.15f);
        b.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(back, 0.05f);
        if (onClick != null) b.Click += onClick;
        return b;
    }

    public static Button SmallPlus(EventHandler onClick)
    {
        var b = Btn("+", Theme.Success, onClick, 32, 27);
        b.Font = Theme.F(11f, FontStyle.Bold);
        b.Margin = new Padding(3, 0, 0, 0);
        b.Padding = new Padding(0);
        return b;
    }

    public static Label Lbl(string text, Font font = null, Color? color = null)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = font ?? Theme.Body,
            ForeColor = color ?? Theme.Text,
            Margin = new Padding(3, 6, 3, 3),
            UseMnemonic = false
        };
    }

    public static TextBox Txt(bool readOnly = false, int maxLength = 150)
    {
        var t = new TextBox
        {
            Font = Theme.Body,
            ReadOnly = readOnly,
            MaxLength = maxLength,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(3, 3, 3, 3)
        };
        if (readOnly) t.BackColor = Color.FromArgb(241, 245, 249);
        return t;
    }

    /// <summary>TextBox that only accepts money values (digits and one dot).</summary>
    public static TextBox MoneyBox(bool readOnly = false)
    {
        var t = Txt(readOnly, 15);
        t.TextAlign = HorizontalAlignment.Right;
        t.KeyPress += (s, e) =>
        {
            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar)) return;
            if (e.KeyChar == '.' && !((TextBox)s).Text.Contains(".")) return;
            e.Handled = true;
        };
        return t;
    }

    /// <summary>TextBox that only accepts whole numbers.</summary>
    public static TextBox IntBox()
    {
        var t = Txt(false, 9);
        t.TextAlign = HorizontalAlignment.Right;
        t.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
        return t;
    }

    public static ComboBox Combo(bool editable = false)
    {
        var c = new ComboBox
        {
            Font = Theme.Body,
            DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(3)
        };
        if (editable)
        {
            c.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            c.AutoCompleteSource = AutoCompleteSource.ListItems;
        }
        return c;
    }

    public static void Bind(ComboBox c, DataTable dt, string valueMember, string displayMember, object selected = null)
    {
        c.DataSource = null;
        c.ValueMember = valueMember;
        c.DisplayMember = displayMember;
        c.DataSource = dt;
        if (selected != null) c.SelectedValue = selected;
        else c.SelectedIndex = -1;
    }

    public static DateTimePicker Date(bool withTime = false)
    {
        return new DateTimePicker
        {
            Font = Theme.Body,
            Format = DateTimePickerFormat.Custom,
            CustomFormat = withTime ? "dd/MM/yyyy hh:mm tt" : "dd/MM/yyyy",
            Width = withTime ? 170 : 120,
            Margin = new Padding(3)
        };
    }

    /// <summary>Puts a control and a small button side by side (e.g. combo + "+").</summary>
    public static Control WithButton(Control main, Button button)
    {
        var p = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        main.Dock = DockStyle.Fill;
        p.Controls.Add(main, 0, 0);
        p.Controls.Add(button, 1, 0);
        return p;
    }

    public static FlowLayoutPanel Flow(params Control[] controls)
    {
        var f = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        f.Controls.AddRange(controls);
        return f;
    }

    /// <summary>White card. autoSize=true for field areas, false for grids that fill the space.</summary>
    public static TableLayoutPanel Card(Control content, bool autoSize = true, int padding = 12)
    {
        var p = new TableLayoutPanel
        {
            BackColor = Theme.Surface,
            Padding = new Padding(padding),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 10),
            ColumnCount = 1,
            RowCount = 1,
            AutoSize = autoSize,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.RowStyles.Add(autoSize ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Percent, 100));
        content.Dock = DockStyle.Fill;
        p.Controls.Add(content, 0, 0);
        return p;
    }

    public static Control Header(string title, string subtitle = null)
    {
        var p = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.Controls.Add(new Label { Text = title, Font = Theme.H1, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(0) });
        if (!string.IsNullOrEmpty(subtitle))
            p.Controls.Add(new Label { Text = subtitle, Font = Theme.Body, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(1, 2, 0, 0) });
        return p;
    }

    /// <summary>Root layout used by most forms: a single column, last row fills.</summary>
    public static TableLayoutPanel Root(Form form, params SizeType[] rows)
    {
        var t = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = rows.Length,
            Padding = new Padding(18, 14, 18, 14),
            BackColor = Theme.Background
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var r in rows)
            t.RowStyles.Add(r == SizeType.Percent ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        form.Controls.Add(t);
        return t;
    }

    /// <summary>Root layout with explicit row sizes: 0 = auto size, any other value = percent.</summary>
    public static TableLayoutPanel RootP(Control parent, params float[] rows)
    {
        var t = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = rows.Length,
            Padding = new Padding(18, 14, 18, 14),
            BackColor = Theme.Background
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var r in rows)
            t.RowStyles.Add(r > 0 ? new RowStyle(SizeType.Percent, r) : new RowStyle(SizeType.AutoSize));
        parent.Controls.Add(t);
        return t;
    }

    /// <summary>Horizontal split: column widths in percent (0 = auto size).</summary>
    public static TableLayoutPanel Columns(params float[] cols)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = cols.Length, Margin = new Padding(0), Padding = new Padding(0) };
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (var c in cols)
            t.ColumnStyles.Add(c > 0 ? new ColumnStyle(SizeType.Percent, c) : new ColumnStyle(SizeType.AutoSize));
        return t;
    }

    public static void StyleForm(Form f, string title, int width = 1100, int height = 700)
    {
        f.Text = title;
        f.BackColor = Theme.Background;
        f.Font = Theme.Body;
        f.StartPosition = FormStartPosition.CenterParent;
        f.Size = new Size(width, height);
        f.KeyPreview = true;
    }

    public static void StyleDialog(Form f, string title, int width, int height)
    {
        StyleForm(f, title, width, height);
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.MaximizeBox = false;
        f.MinimizeBox = false;
        f.ShowInTaskbar = false;
    }

    // ---------------- grid ----------------
    public static DataGridView Grid(bool readOnly = true) => StyleGrid(new DataGridView(), readOnly);

    public static T StyleGrid<T>(T g, bool readOnly = true) where T : DataGridView
    {
        {
            g.Dock = DockStyle.Fill;
            g.ReadOnly = readOnly;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.RowHeadersVisible = false;
            g.BackgroundColor = Theme.Surface;
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Theme.Border;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 34;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.Font = Theme.Body;
            g.Margin = new Padding(0);
        }
        g.RowTemplate.Height = 28;
        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.GridHeader;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        g.ColumnHeadersDefaultCellStyle.Font = Theme.BodyBold;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.GridHeader;
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        g.DefaultCellStyle.SelectionBackColor = Theme.GridSelect;
        g.DefaultCellStyle.SelectionForeColor = Theme.Text;
        g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        g.AlternatingRowsDefaultCellStyle.BackColor = Theme.GridAlt;
        g.DataBindingComplete += (s, e) => FormatColumns(g);
        g.DataError += (s, e) => { e.ThrowException = false; };
        return g;
    }

    /// <summary>Applies number/date formats and right alignment based on column types.</summary>
    public static void FormatColumns(DataGridView g)
    {
        foreach (DataGridViewColumn c in g.Columns)
        {
            c.SortMode = DataGridViewColumnSortMode.Automatic;
            c.MinimumWidth = 60;
            var t = c.ValueType;
            if (t == typeof(decimal) || t == typeof(double) || t == typeof(float))
            {
                c.DefaultCellStyle.Format = c.HeaderText.Contains("%") ? "N1" : "N2";
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            else if (t == typeof(int) || t == typeof(long) || t == typeof(short))
            {
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            else if (t == typeof(DateTime))
            {
                c.DefaultCellStyle.Format = "dd/MM/yyyy hh:mm tt";
                c.MinimumWidth = 130;
            }
            else if (t == typeof(bool))
            {
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }
    }

    public static string SelectedValue(DataGridView g, string column)
    {
        if (g.CurrentRow == null || g.CurrentRow.Index < 0) return null;
        return Conv.Str(g.CurrentRow.Cells[column].Value);
    }

    // ---------------- messages ----------------
    public static void Info(string msg, string title = "Yasiru Motors POS") =>
        MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static void Warn(string msg, string title = "Yasiru Motors POS") =>
        MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static void Error(string msg, string title = "Error") =>
        MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

    public static bool Confirm(string msg, string title = "Please confirm") =>
        MessageBox.Show(msg, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>Runs an action and shows friendly messages for errors.</summary>
    public static bool Try(Action action)
    {
        try
        {
            Cursor.Current = Cursors.WaitCursor;
            action();
            return true;
        }
        catch (BusinessException bex)
        {
            Warn(bex.Message);
            return false;
        }
        catch (Exception ex)
        {
            Error(FriendlyError(ex));
            return false;
        }
        finally
        {
            Cursor.Current = Cursors.Default;
        }
    }

    /// <summary>Runs a function; on error shows the message and returns default.</summary>
    public static T TryGet<T>(Func<T> func)
    {
        T result = default;
        Try(() => result = func());
        return result;
    }

    public static string FriendlyError(Exception ex)
    {
        var m = ex.Message ?? "";
        if (m.Contains("UNIQUE KEY") || m.Contains("duplicate key"))
            return "This value already exists (duplicate). Please use a different value.\n\n" + m;
        if (m.Contains("REFERENCE constraint"))
            return "This record is used by other records (sales, GRN, products...) so it cannot be deleted.\n\n" + m;
        return m;
    }

    public static string Money(decimal d) => d.ToString("N2");

    public static void OpenFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { Warn("File saved, but could not be opened automatically.\n" + ex.Message); }
    }
}
