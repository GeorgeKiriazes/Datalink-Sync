namespace Datalink.App;

enum CellKind { Text, Choice, Check, Audible, DateButton, TimeButton }

sealed record GridColumn(string Title, int Width, CellKind Kind = CellKind.Text, bool Right = false, string[]? Choices = null, int MaxLength = 255);

/// <summary>
/// The original's spreadsheet: black-lined grey headings, beige row numbers, pale grid lines and fixed-width text.
/// Every cell holds text; ticks are "1" or empty. <see cref="Tidy"/> reformats or rejects what was typed.
/// </summary>
class RetroGrid : DataGridView
{
    readonly GridColumn[] spec;
    static readonly Color Beige = Color.FromArgb(212, 203, 186);

    /// <summary>Given a column and typed text, returns the text to keep, or throws FormatException with a message.</summary>
    public Func<int, string, string>? Tidy;

    public RetroGrid(int rows, int rowHeight, int numberWidth, params GridColumn[] columns)
    {
        spec = columns;
        DoubleBuffered = true;
        AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeColumns = AllowUserToResizeRows = AllowUserToOrderColumns = false;
        RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
        RowHeadersWidth = numberWidth;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        ColumnHeadersHeight = 27;
        RowTemplate.Height = rowHeight;
        BackgroundColor = Color.White;
        BorderStyle = BorderStyle.None;
        SelectionMode = DataGridViewSelectionMode.CellSelect;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
        ScrollBars = ScrollBars.Vertical;
        ShowCellToolTips = false;
        foreach (var c in columns)
        {
            DataGridViewColumn column = c.Kind == CellKind.Choice
                ? new DataGridViewComboBoxColumn { DataSource = c.Choices, FlatStyle = FlatStyle.Flat }
                : new DataGridViewTextBoxColumn { MaxInputLength = c.MaxLength };
            column.Width = c.Width;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.ReadOnly = !Editable(c.Kind);
            Columns.Add(column);
        }
        RowCount = rows;
        DataError += (_, e) => e.ThrowException = false;
    }

    static bool Editable(CellKind kind) => kind is CellKind.Text or CellKind.Choice;

    public string Value(int row, int column) => this[column, row].Value as string ?? "";
    public void Set(int row, params string[] values) { for (int c = 0; c < values.Length; c++) this[c, row].Value = values[c]; }
    public bool Flag(int row, int column = 0) => Value(row, column) == "1";

    // ---- appearance ----

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        var g = e.Graphics!;
        var r = e.CellBounds;
        e.Handled = true;
        if (e.RowIndex < 0 || e.ColumnIndex < 0) PaintHeading(g, r, e.RowIndex, e.ColumnIndex);
        else PaintCell(g, r, e.RowIndex, e.ColumnIndex, (e.State & DataGridViewElementStates.Selected) != 0);
    }

    void PaintHeading(Graphics g, Rectangle r, int row, int column)
    {
        using var back = new SolidBrush(row >= 0 ? Beige : Retro.Face);
        g.FillRectangle(back, r);
        if (row >= 0)
        {
            g.DrawLine(Pens.White, r.Left, r.Top, r.Right - 3, r.Top);
            g.DrawLine(Pens.White, r.Left, r.Top, r.Left, r.Bottom - 3);
            g.DrawLine(Pens.Gray, r.Right - 2, r.Top, r.Right - 2, r.Bottom - 2);
            g.DrawLine(Pens.Gray, r.Left, r.Bottom - 2, r.Right - 2, r.Bottom - 2);
            Retro.Text(g, (row + 1).ToString(), Retro.Fixed, new(r.X, r.Y, r.Width - 2, r.Height - 1), Color.Black, Retro.Middle | Retro.Center);
        }
        else if (column >= 0)
        {
            var c = spec[column];
            if (c.Kind == CellKind.DateButton) Art.Draw(g, Art.Get("calendar"), r.X, r.Y + 1);
            else if (c.Kind == CellKind.TimeButton) Art.Draw(g, Art.Get("clock"), r.X, r.Y + 1);
            // The original cut off the headings of narrow columns; a smaller font lets them fit.
            else Retro.Text(g, c.Title, c.Width < 60 ? Retro.Bold : Retro.Heading, r, Color.Black, Retro.Middle | Retro.Center);
        }
        g.DrawLine(Pens.Black, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
        g.DrawLine(Pens.Black, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
    }

    void PaintCell(Graphics g, Rectangle r, int row, int column, bool selected)
    {
        using var line = new Pen(Retro.Face);
        g.FillRectangle(Brushes.White, r);
        g.DrawLine(line, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
        g.DrawLine(line, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);

        string text = Value(row, column);
        if (spec[column].Kind == CellKind.Choice && IsBlank(row)) text = "";
        bool current = CurrentCell?.RowIndex == row && CurrentCell.ColumnIndex == column;
        switch (spec[column].Kind)
        {
            case CellKind.Check or CellKind.Audible:
                var image = Art.Get((spec[column].Kind == CellKind.Check ? "check-" : "sound-") + (text == "1" ? "on" : "off"));
                var at = new Rectangle(r.X + (r.Width - 1 - image.Width) / 2, r.Y + (r.Height - 1 - image.Height) / 2, image.Width, image.Height);
                Art.Draw(g, image, at.X, at.Y);
                if (current) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(at, 2, 1), Color.Black, Color.White);
                break;
            case CellKind.DateButton or CellKind.TimeButton:
                if (CurrentCell?.RowIndex == row) ControlPaint.DrawButton(g, r.X, r.Y, r.Width - 1, r.Height - 1, ButtonState.Normal);
                break;
            default:
                var inside = new Rectangle(r.X + 2, r.Y, r.Width - 5, r.Height - 1);
                if (selected && text == "") ControlPaint.DrawFocusRectangle(g, new(r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3), Color.Black, Color.White);
                if (selected && text != "")
                {
                    int width = Math.Min(inside.Width, Retro.Measure(text, Retro.Fixed).Width);
                    using var blue = new SolidBrush(Retro.Selection);
                    g.FillRectangle(blue, spec[column].Right ? inside.Right - width : inside.X, r.Y + 2, width, r.Height - 5);
                }
                Retro.Text(g, text, Retro.Fixed, inside, selected ? Color.White : Color.Black, Retro.Middle | Retro.Literal | (spec[column].Right ? Retro.Right : 0));
                break;
        }
    }

    protected override void OnCurrentCellChanged(EventArgs e) { Invalidate(); base.OnCurrentCellChanged(e); }

    protected override void OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs e)
    {
        Retro.Use(e.Control, Retro.Fixed);
        base.OnEditingControlShowing(e);
    }

    // ---- mouse and keyboard ----

    protected override void OnCellMouseClick(DataGridViewCellMouseEventArgs e)
    {
        base.OnCellMouseClick(e);
        if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && e.Button == MouseButtons.Left) Press(e.RowIndex, e.ColumnIndex);
    }

    protected override void OnCellDoubleClick(DataGridViewCellEventArgs e)
    {
        base.OnCellDoubleClick(e);
        if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && Editable(spec[e.ColumnIndex].Kind)) BeginEdit(false);
    }

    protected override bool ProcessDataGridViewKey(KeyEventArgs e)
    {
        if (CurrentCell is { } cell && !IsCurrentCellInEditMode)
        {
            if (e.KeyCode == Keys.Space && !Editable(spec[cell.ColumnIndex].Kind)) { Press(cell.RowIndex, cell.ColumnIndex); return true; }
            if (e.KeyCode == Keys.Delete) { ClearSelected(); return true; }
            if (e.Control && e.KeyCode == Keys.C) { Copy(); return true; }
            if (e.Control && e.KeyCode == Keys.X) { Copy(); ClearSelected(); return true; }
            if (e.Control && e.KeyCode == Keys.V) { Paste(insert: false); return true; }
        }
        return base.ProcessDataGridViewKey(e);
    }

    void Press(int row, int column)
    {
        switch (spec[column].Kind)
        {
            case CellKind.Check or CellKind.Audible:
                this[column, row].Value = Flag(row, column) ? "" : "1";
                break;
            case CellKind.DateButton:
                if (PickDateForm.Ask(FindForm()!, Value(row, column - 1)) is { } date) Accept(row, column - 1, date);
                break;
            case CellKind.TimeButton:
                if (PickTimeForm.Ask(FindForm()!, Value(row, column - 1)) is { } time) Accept(row, column - 1, time);
                break;
        }
    }

    protected override void OnCellValidating(DataGridViewCellValidatingEventArgs e)
    {
        base.OnCellValidating(e);
        if (!IsCurrentCellInEditMode || spec[e.ColumnIndex].Kind != CellKind.Text || Tidy == null) return;
        try { Tidy(e.ColumnIndex, (e.FormattedValue as string ?? "").Trim()); }
        catch (FormatException error) { e.Cancel = true; Retro.Error(FindForm(), error.Message); }
    }

    protected override void OnCellEndEdit(DataGridViewCellEventArgs e)
    {
        base.OnCellEndEdit(e);
        Accept(e.RowIndex, e.ColumnIndex, Value(e.RowIndex, e.ColumnIndex), beforeEdit);
    }

    string beforeEdit = "";
    protected override void OnCellBeginEdit(DataGridViewCellCancelEventArgs e) { beforeEdit = Value(e.RowIndex, e.ColumnIndex); base.OnCellBeginEdit(e); }

    /// <returns>False if the value was not acceptable and was left out.</returns>
    bool Accept(int row, int column, string value, string? before = null)
    {
        value = value.Trim();
        var c = spec[column];
        if (c.Kind == CellKind.Text && Tidy != null)
            try { value = Tidy(column, value); } catch (FormatException) { return false; }
        if (c.Kind == CellKind.Choice)
            value = c.Choices!.FirstOrDefault(choice => value != "" && choice.StartsWith(value, StringComparison.OrdinalIgnoreCase)) ?? c.Choices![0];
        if (c.Kind is CellKind.DateButton or CellKind.TimeButton) return true;
        // A new entry is ticked for sending.
        if (spec[0].Kind == CellKind.Check && column == 1 && value != "" && (before ?? Value(row, 1)) == "") this[0, row].Value = "1";
        this[column, row].Value = value;
        return true;
    }

    /// <summary>Finishes typing in a cell. False if it holds something invalid.</summary>
    public bool Finish() => !IsCurrentCellInEditMode || EndEdit();

    // ---- the Edit and View menus ----

    public void Copy()
    {
        if (GetClipboardContent() is { } content) Clipboard.SetDataObject(content, true);
    }

    public void ClearSelected()
    {
        foreach (DataGridViewCell cell in SelectedCells) cell.Value = spec[cell.ColumnIndex].Kind == CellKind.Choice ? spec[cell.ColumnIndex].Choices![0] : "";
    }

    public void Paste(bool insert)
    {
        if (CurrentCell == null || !Finish()) return;
        if (!Clipboard.ContainsText()) { Retro.Error(FindForm(), "Clipboard buffer does not contain text data!"); return; }
        string[] lines = Clipboard.GetText().TrimEnd('\r', '\n').Split('\n');
        int row = CurrentCell.RowIndex, column = CurrentCell.ColumnIndex;
        if (row + lines.Length > RowCount) { Retro.Error(FindForm(), "Clipboard buffer too large for grid!"); return; }
        if (insert) InsertRows(row, lines.Length);
        bool all = true;
        for (int i = 0; i < lines.Length; i++)
        {
            string[] cells = lines[i].TrimEnd('\r').Split('\t');
            for (int c = 0; c < cells.Length && column + c < ColumnCount; c++) all &= Accept(row + i, column + c, cells[c]);
        }
        if (!all) Retro.Error(FindForm(), "Invalid/Blank data fields detected.");
    }

    public void InsertRows(int row, int count)
    {
        if (Enumerable.Range(RowCount - count, count).Any(r => !IsBlank(r))) { Retro.Error(FindForm(), "Not enough free space in grid!"); return; }
        for (int i = 0; i < count; i++) { Rows.RemoveAt(RowCount - 1); Rows.Insert(row, 1); }
    }

    public void DeleteRows()
    {
        foreach (int row in SelectedCells.Cast<DataGridViewCell>().Select(c => c.RowIndex).Distinct().OrderDescending().ToList()) { Rows.RemoveAt(row); Rows.Add(); }
    }

    /// <summary>True if nothing has been typed in the row.</summary>
    public bool IsBlank(int row) => Enumerable.Range(0, spec.Length).All(c => spec[c].Kind != CellKind.Text || Value(row, c) == "");

    /// <summary>Sorts by a key made from each row, with empty rows last.</summary>
    public void SortBy<T>(Func<int, T> key)
    {
        if (!Finish()) return;
        var sorted = Enumerable.Range(0, RowCount).OrderBy(IsBlank).ThenBy(r => IsBlank(r) ? default : key(r))
            .Select(r => Enumerable.Range(0, spec.Length).Select(c => Value(r, c)).ToArray()).ToList();
        for (int r = 0; r < sorted.Count; r++) Set(r, sorted[r]);
    }
}
