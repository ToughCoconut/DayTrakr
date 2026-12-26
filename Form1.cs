using System.Drawing.Drawing2D;

namespace DayCounterWidget;

public partial class Form1 : Form
{
    private const int DesignWidth = 400;
    private const int DesignHeight = 226;
    private const int WindowCornerRadius = 12;
    private const int ResizeBorder = 6;
    private const int CascadeOffset = 32;

    private readonly TaskRecord _task;
    private Theme _theme;

    private readonly Label _titleLabel;
    private readonly Label _milestoneLabel;
    private readonly Label _countLabel;
    private readonly Label _captionLabel;
    private readonly Button _closeButton;
    private readonly RoundedButton _plusButton;
    private readonly RoundedButton _resetButton;
    private readonly Label _addTaskLink;
    private readonly Label _themeLink;
    private readonly Label _renameButton;
    private readonly Label _endTaskLink;
    private readonly ThemePicker _themePicker = new();
    private long _themePickerClosedAt;
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _countAvailabilityTimer = new() { Interval = 30_000 };
    private DateOnly? _availabilityCheckedDate;
    private bool _countedToday;
    private bool _countCheckFailed;
    private TextBox? _titleEditor;
    private readonly Dictionary<Control, (Rectangle Bounds, float FontSize)> _designLayout = new();

    private bool _dragging;
    private Point _dragCursorStart;
    private Point _dragFormStart;

    private bool _isExiting;

    public event EventHandler? AddTaskRequested;

    public string TaskId => _task.Id;

    internal void UpdateAfterCompletionDeleted(TaskRecord task)
    {
        _task.Days = task.Days;
        _task.LastCountDate = task.LastCountDate;
        _task.CountCycleId = task.CountCycleId;
        _countLabel.Text = _task.Days.ToString();
        _milestoneLabel.Text = Milestones.MessageFor(_task.Days);
        _availabilityCheckedDate = null;
        UpdateCountButton();
        if (!task.IsOpen && Visible)
        {
            Hide();
        }
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x0084;

        if (m.Msg == WM_NCHITTEST)
        {
            int lparam = m.LParam.ToInt32();
            var screenPoint = new Point(unchecked((short)(lparam & 0xFFFF)), unchecked((short)((lparam >> 16) & 0xFFFF)));
            var p = PointToClient(screenPoint);

            bool left = p.X <= ResizeBorder;
            bool right = p.X >= ClientSize.Width - ResizeBorder;
            bool top = p.Y <= ResizeBorder;
            bool bottom = p.Y >= ClientSize.Height - ResizeBorder;

            if (left && top) { m.Result = (IntPtr)13; return; }
            if (right && top) { m.Result = (IntPtr)14; return; }
            if (left && bottom) { m.Result = (IntPtr)16; return; }
            if (right && bottom) { m.Result = (IntPtr)17; return; }
            if (left) { m.Result = (IntPtr)10; return; }
            if (right) { m.Result = (IntPtr)11; return; }
            if (top) { m.Result = (IntPtr)12; return; }
            if (bottom) { m.Result = (IntPtr)15; return; }
        }

        base.WndProc(ref m);
    }

    public Form1(TaskRecord task, int cascadeIndex)
    {
        InitializeComponent();

        _task = task;
        _theme = Themes.Find(task.ThemeName);

        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        MinimumSize = new Size(280, 170);

        var workArea = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(
            workArea.Right - Width - 24 - cascadeIndex * CascadeOffset,
            workArea.Bottom - Height - 24 - cascadeIndex * CascadeOffset);

        _closeButton = new Button
        {
            Text = "✕",
            Font = new Font("Segoe UI", 10F),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(28, 28),
            Location = new Point(DesignWidth - 38, 13),
            Cursor = Cursors.Hand,
            TabStop = false,
        };
        _closeButton.FlatAppearance.BorderSize = 0;
        _closeButton.Click += (_, _) => Close();

        _titleLabel = MakeLabel(_task.Title, new Font("Segoe UI", 20F, FontStyle.Bold), ContentAlignment.MiddleLeft, new Rectangle(34, 6, 300, 42));
        _titleLabel.AutoEllipsis = true;
        Deactivate += (_, _) => EndTitleEdit(save: true);

        _renameButton = MakeLabel("", new Font("Segoe UI Symbol", 11F), ContentAlignment.MiddleCenter, Rectangle.Empty);
        _renameButton.Paint += RenameButton_Paint;
        _renameButton.Cursor = Cursors.Hand;
        _renameButton.Click += (_, _) => BeginTitleEdit();
        _renameButton.MouseEnter += (_, _) => _renameButton.ForeColor = _theme.Text;
        _renameButton.MouseLeave += (_, _) => _renameButton.ForeColor = Themes.Blend(_theme.Text, _theme.Background, 0.4f);
        _toolTip.SetToolTip(_renameButton, "Rename");
        FormClosed += (_, _) =>
        {
            _toolTip.Dispose();
            Region?.Dispose();
        };

        _milestoneLabel = MakeLabel(Milestones.MessageFor(_task.Days), new Font("Segoe UI", 9.5F), ContentAlignment.MiddleCenter, new Rectangle(16, 50, 368, 20));
        _milestoneLabel.AutoEllipsis = true;

        _countLabel = MakeLabel(_task.Days.ToString(), new Font("Segoe UI", 50F, FontStyle.Bold), ContentAlignment.MiddleCenter, new Rectangle(34, 72, 160, 86));
        _captionLabel = MakeLabel("days", new Font("Segoe UI", 12F), ContentAlignment.MiddleCenter, new Rectangle(34, 158, 160, 22));

        _plusButton = new RoundedButton
        {
            Text = "+",
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            Location = new Point(218, 103),
            Size = new Size(66, 46),
        };
        _plusButton.Click += (_, _) => ChangeCount(1);

        _resetButton = new RoundedButton
        {
            Text = "↻",
            Font = new Font("Segoe UI", 13F),
            Location = new Point(300, 103),
            Size = new Size(66, 46),
        };
        _resetButton.Click += (_, _) => ResetCount();

        var linkFont = new Font("Segoe UI", 9F, FontStyle.Underline);

        _addTaskLink = MakeLabel("+ Add new task", linkFont, ContentAlignment.MiddleLeft, new Rectangle(34, 196, 110, 18));
        _addTaskLink.Cursor = Cursors.Hand;
        _addTaskLink.Click += (_, _) => AddTaskRequested?.Invoke(this, EventArgs.Empty);

        _themeLink = MakeLabel("Theme", (Font)linkFont.Clone(), ContentAlignment.MiddleCenter, new Rectangle(150, 196, 100, 18));
        _themeLink.Cursor = Cursors.Hand;
        _themeLink.Click += (_, _) => ToggleThemePicker();
        _themePicker.Closed += (_, _) => _themePickerClosedAt = Environment.TickCount64;
        _themePicker.ThemePicked += theme =>
        {
            SetTheme(theme);
            TaskStore.SetTheme(_task.Id, theme.Name);
        };
        FormClosed += (_, _) => _themePicker.Dispose();

        _endTaskLink = MakeLabel("End task", (Font)linkFont.Clone(), ContentAlignment.MiddleRight, new Rectangle(256, 196, 110, 18));
        _endTaskLink.Cursor = Cursors.Hand;
        _endTaskLink.Click += (_, _) => EndTask();

        Controls.Add(_titleLabel);
        Controls.Add(_milestoneLabel);
        Controls.Add(_countLabel);
        Controls.Add(_captionLabel);
        Controls.Add(_plusButton);
        Controls.Add(_resetButton);
        Controls.Add(_addTaskLink);
        Controls.Add(_themeLink);
        Controls.Add(_endTaskLink);
        Controls.Add(_closeButton);
        Controls.Add(_renameButton);
        _closeButton.BringToFront();
        _renameButton.BringToFront();

        ApplyTheme();
        _countAvailabilityTimer.Tick += (_, _) => UpdateCountButton();
        _countAvailabilityTimer.Start();
        FormClosed += (_, _) =>
        {
            _countAvailabilityTimer.Stop();
            _countAvailabilityTimer.Dispose();
        };

        foreach (Control control in new Control[] { _titleLabel, _milestoneLabel, _countLabel, _captionLabel, _plusButton, _resetButton, _addTaskLink, _themeLink, _endTaskLink, _closeButton })
        {
            _designLayout[control] = (control.Bounds, control.Font.Size);
        }
        Resize += Form1_Resize;

        Form1_Resize(this, EventArgs.Empty);

        foreach (Control dragSurface in new Control[] { this, _countLabel, _captionLabel, _titleLabel, _milestoneLabel })
        {
            dragSurface.MouseDown += Drag_MouseDown;
            dragSurface.MouseMove += Drag_MouseMove;
            dragSurface.MouseUp += Drag_MouseUp;
        }

        FormClosing += Form1_FormClosing;
    }

    public void ExitForReal()
    {
        _isExiting = true;
        Close();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var brush = new SolidBrush(_theme.Background);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }

    private static Label MakeLabel(string text, Font font, ContentAlignment align, Rectangle bounds) => new()
    {
        Text = text,
        Font = font,
        BackColor = Color.Transparent,
        TextAlign = align,
        AutoSize = false,
        Bounds = bounds,
    };

    public void SetTheme(Theme theme)
    {
        _theme = theme;
        _task.ThemeName = theme.Name;
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        var theme = _theme;

        foreach (var label in new[] { _titleLabel, _milestoneLabel, _countLabel, _captionLabel, _addTaskLink, _themeLink, _endTaskLink })
        {
            label.ForeColor = theme.Text;
        }

        _renameButton.ForeColor = Themes.Blend(theme.Text, theme.Background, 0.4f);

        _closeButton.ForeColor = theme.Text;
        _closeButton.BackColor = theme.Background;
        _closeButton.FlatAppearance.MouseOverBackColor = Themes.Blend(theme.Background, theme.Text, 0.15f);

        _resetButton.SetColors(theme.ResetBack, theme.ResetText, theme.Background);
        UpdateCountButton();

        Invalidate(true);
    }

    private void BeginTitleEdit()
    {
        if (_titleEditor != null)
        {
            return;
        }

        _dragging = false;

        var editor = new TextBox
        {
            Text = _task.Title,
            Font = _titleLabel.Font,
            ForeColor = _theme.Text,
            BackColor = Themes.Blend(_theme.Background, _theme.Text, 0.1f),
            BorderStyle = BorderStyle.None,
            MaxLength = 60,
            Width = _titleLabel.Width,
        };
        editor.Location = new Point(_titleLabel.Left, _titleLabel.Top + (_titleLabel.Height - editor.Height) / 2);

        editor.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                EndTitleEdit(save: true);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                EndTitleEdit(save: false);
            }
        };
        editor.Leave += (_, _) => EndTitleEdit(save: true);

        _titleEditor = editor;
        _titleLabel.Visible = false;
        _renameButton.Visible = false;
        Controls.Add(editor);
        editor.BringToFront();
        editor.Focus();
        editor.SelectAll();
    }

    private void EndTitleEdit(bool save)
    {
        if (_titleEditor is not { } editor)
        {
            return;
        }

        _titleEditor = null;

        var newTitle = editor.Text.Trim();
        if (save && newTitle.Length > 0 && newTitle != _task.Title)
        {
            _task.Title = newTitle;
            _titleLabel.Text = newTitle;
            TaskStore.SetTitle(_task.Id, newTitle);
        }

        _titleLabel.Visible = true;
        _renameButton.Visible = true;
        PositionRenameButton();
        Controls.Remove(editor);
        editor.Dispose();
    }

    private void ToggleThemePicker()
    {
        if (_themePicker.Visible)
        {
            _themePicker.Close();
            return;
        }

        if (Environment.TickCount64 - _themePickerClosedAt < 250)
        {
            return;
        }

        _themePicker.Rebuild(_theme);
        _themePicker.Show(_themeLink, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
    }

    private void Form1_Resize(object? sender, EventArgs e)
    {
        float scaleX = (float)ClientSize.Width / DesignWidth;
        float scaleY = (float)ClientSize.Height / DesignHeight;
        float fontScale = Math.Min(scaleX, scaleY);

        foreach (var (control, design) in _designLayout)
        {
            control.Bounds = new Rectangle(
                (int)Math.Round(design.Bounds.X * scaleX),
                (int)Math.Round(design.Bounds.Y * scaleY),
                (int)Math.Round(design.Bounds.Width * scaleX),
                (int)Math.Round(design.Bounds.Height * scaleY));

            ScaleControlFont(control, Math.Max(6f, design.FontSize * fontScale));
        }

        ScaleControlFont(_renameButton, Math.Max(6f, 11F * fontScale));
        PositionRenameButton();
        UpdateWindowRegion();
    }

    private void ScaleControlFont(Control control, float size)
    {
        var oldFont = control.Font;
        var newFont = new Font(oldFont.FontFamily, size, oldFont.Style);
        control.Font = newFont;

        if (ReferenceEquals(control.Font, oldFont))
        {
            newFont.Dispose();
        }
        else
        {
            if (ReferenceEquals(control, _titleLabel) && _titleEditor != null && ReferenceEquals(_titleEditor.Font, oldFont))
            {
                _titleEditor.Font = control.Font;
            }
            oldFont.Dispose();
        }
    }

    private void UpdateWindowRegion()
    {
        int width = ClientSize.Width;
        int height = ClientSize.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        int diameter = Math.Min(WindowCornerRadius * 2, Math.Min(width, height));
        using var path = new GraphicsPath();
        path.AddArc(0, 0, diameter, diameter, 180, 90);
        path.AddArc(width - diameter - 1, 0, diameter, diameter, 270, 90);
        path.AddArc(width - diameter - 1, height - diameter - 1, diameter, diameter, 0, 90);
        path.AddArc(0, height - diameter - 1, diameter, diameter, 90, 90);
        path.CloseFigure();

        var newRegion = new Region(path);
        var oldRegion = Region;
        Region = newRegion;
        oldRegion?.Dispose();
    }

    private void RenameButton_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.TranslateTransform(_renameButton.Width, 0);
        g.ScaleTransform(-1, 1);

        using var brush = new SolidBrush(_renameButton.ForeColor);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("✎", _renameButton.Font, brush, new RectangleF(0, 0, _renameButton.Width, _renameButton.Height), format);
        g.ResetTransform();
    }

    private void PositionRenameButton()
    {
        int size = _renameButton.Font.Height + 2;
        int textWidth = TextRenderer.MeasureText(_titleLabel.Text, _titleLabel.Font).Width;
        int x = _titleLabel.Left + Math.Min(textWidth, _titleLabel.Width);
        int textTop = _titleLabel.Top + (_titleLabel.Height - _titleLabel.Font.Height) / 2;
        _renameButton.Bounds = new Rectangle(x, textTop + size / 4, size, size);
    }

    private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_isExiting)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void ChangeCount(int delta)
    {
        var countedAt = DateTime.Now;
        var today = DateOnly.FromDateTime(countedAt);
        UpdateCountButton();
        if (_task.LastCountDate == today || _countedToday)
        {
            UpdateCountButton();
            return;
        }

        try
        {
            if (CalendarLogStore.HasCountedOnDate(_task.Id, today, _task.CountCycleId))
            {
                _task.LastCountDate = today;
                TaskStore.UpdateCount(_task.Id, _task.Days, today);
                _availabilityCheckedDate = null;
                UpdateCountButton();
                return;
            }
        }
        catch (IOException ex)
        {
            ShowCountCheckError(ex.Message);
            return;
        }
        catch (UnauthorizedAccessException ex)
        {
            ShowCountCheckError(ex.Message);
            return;
        }
        catch (System.Text.Json.JsonException ex)
        {
            ShowCountCheckError(ex.Message);
            return;
        }

        _task.Days += delta;
        _task.LastCountDate = today;
        _countLabel.Text = _task.Days.ToString();
        _milestoneLabel.Text = Milestones.MessageFor(_task.Days);
        TaskStore.UpdateCount(_task.Id, _task.Days, today);
        _availabilityCheckedDate = null;
        UpdateCountButton();

        try
        {
            CalendarLogStore.RecordCompletion(_task, countedAt);
        }
        catch (IOException ex)
        {
            MessageBox.Show(
                $"The counter was increased, but its calendar entry could not be saved.\n\n{ex.Message}",
                "Calendar entry not saved",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageBox.Show(
                $"The counter was increased, but the calendar log could not be accessed.\n\n{ex.Message}",
                "Calendar entry not saved",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch (System.Text.Json.JsonException ex)
        {
            MessageBox.Show(
                $"The counter was increased, but the calendar log contains invalid data and could not be updated.\n\n{ex.Message}",
                "Calendar entry not saved",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(
                $"The counter was increased, but its calendar entry could not be saved.\n\n{ex.Message}",
                "Calendar entry not saved",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void UpdateCountButton()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (_availabilityCheckedDate != today)
        {
            _availabilityCheckedDate = today;
            _countedToday = _task.LastCountDate == today;
            _countCheckFailed = false;

            if (!_countedToday)
            {
                try
                {
                    _countedToday = CalendarLogStore.HasCountedOnDate(_task.Id, today, _task.CountCycleId);
                    if (_countedToday)
                    {
                        _task.LastCountDate = today;
                        TaskStore.UpdateCount(_task.Id, _task.Days, today);
                    }
                }
                catch (IOException ex)
                {
                    _countedToday = true;
                    ShowCountCheckError(ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    _countedToday = true;
                    ShowCountCheckError(ex.Message);
                }
                catch (System.Text.Json.JsonException ex)
                {
                    _countedToday = true;
                    ShowCountCheckError(ex.Message);
                }
            }
        }
        else if (_task.LastCountDate == today)
        {
            _countedToday = true;
        }

        _plusButton.Enabled = !_countedToday;
        _plusButton.Text = _countCheckFailed ? "!" : _countedToday ? "✓" : "+";
        var plusBack = _countCheckFailed
            ? Themes.Blend(_theme.ResetBack, _theme.Background, 0.5f)
            : _countedToday
            ? Themes.Blend(_theme.PlusBack, _theme.Background, 0.5f)
            : _theme.PlusBack;
        var plusText = _countCheckFailed
            ? _theme.ResetText
            : _countedToday
            ? Themes.Blend(_theme.PlusText, _theme.Background, 0.35f)
            : _theme.PlusText;
        _plusButton.SetColors(plusBack, plusText, _theme.Background);
        _toolTip.SetToolTip(
            _plusButton,
            _countCheckFailed
                ? "Count disabled because today's calendar entry could not be verified."
                : _countedToday ? "Already counted today. Available again tomorrow." : "Count one day.");
    }

    private void ShowCountCheckError(string details)
    {
        _availabilityCheckedDate = DateOnly.FromDateTime(DateTime.Now);
        _countedToday = true;
        _countCheckFailed = true;
        _plusButton.Enabled = false;
        _plusButton.Text = "!";
        _plusButton.SetColors(
            Themes.Blend(_theme.ResetBack, _theme.Background, 0.5f),
            _theme.ResetText,
            _theme.Background);
        _toolTip.SetToolTip(_plusButton, "Count disabled because today's calendar entry could not be verified.");

        MessageBox.Show(
            $"Today's count could not be verified, so this counter is blocked to prevent a duplicate calendar entry.\n\n{details}",
            "Unable to verify today's count",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private void ResetCount()
    {
        var confirm = MessageBox.Show(
            $"Reset \"{_task.Title}\" back to 0 days?",
            "Confirm reset",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);

        if (confirm != DialogResult.Yes)
        {
            return;
        }

        try
        {
            ClearCount();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException)
        {
            MessageBox.Show(
                $"The counter could not be reset.\n\n{ex.Message}",
                "Counter reset failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    internal void ClearCount()
    {
        var cycleId = TaskStore.ResetCount(_task.Id);
        _task.Days = 0;
        _task.LastCountDate = null;
        _task.CountCycleId = cycleId;
        _countLabel.Text = "0";
        _milestoneLabel.Text = "";
        _availabilityCheckedDate = null;
        _countedToday = false;
        _countCheckFailed = false;
        UpdateCountButton();

        Invalidate(true);
    }

    private void EndTask()
    {
        var confirm = MessageBox.Show(
            $"End \"{_task.Title}\" permanently? This closes the window and erases its stored data. This can't be undone.",
            "End task",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);

        if (confirm != DialogResult.Yes)
        {
            return;
        }

        TaskStore.RemoveTask(_task.Id);
        _isExiting = true;
        Close();
    }

    private void Drag_MouseDown(object? sender, MouseEventArgs e)
    {
        EndTitleEdit(save: true);

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragging = true;
        _dragCursorStart = Cursor.Position;
        _dragFormStart = Location;
    }

    private void Drag_MouseMove(object? sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        var diff = Point.Subtract(Cursor.Position, new Size(_dragCursorStart));
        Location = Point.Add(_dragFormStart, new Size(diff));
    }

    private void Drag_MouseUp(object? sender, MouseEventArgs e)
    {
        _dragging = false;
    }
}
