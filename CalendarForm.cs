using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DayCounterWidget;

public sealed partial class CalendarForm : Form
{
    private sealed record CalendarPalette(
        Color Page, Color Panel, Color Ink, Color Muted, Color Green,
        Color GreenLight, Color Line, Color Card, Color PrimaryText, Color Error)
    {
        public static CalendarPalette For(Theme theme)
        {
            if (theme == Themes.Default)
            {
                return new CalendarPalette(
                    ColorTranslator.FromHtml("#F4F5EF"), Color.White,
                    ColorTranslator.FromHtml("#20332B"), ColorTranslator.FromHtml("#78857D"),
                    ColorTranslator.FromHtml("#28634F"), ColorTranslator.FromHtml("#E4EFE8"),
                    ColorTranslator.FromHtml("#E2E7DF"), ColorTranslator.FromHtml("#F7F8F5"),
                    Color.White, ColorTranslator.FromHtml("#A3473F"));
            }

            var panel = Themes.Blend(theme.Background, Color.White, theme.IsDark ? 0.07f : 0.65f);
            var accent = theme.IsDark ? theme.PlusBack : theme.Text;
            return new CalendarPalette(
                theme.Background, panel, theme.Text, Themes.Blend(theme.Text, panel, 0.14f),
                accent, Themes.Blend(panel, accent, theme.IsDark ? 0.08f : 0.12f),
                Themes.Blend(panel, theme.Text, 0.18f), Themes.Blend(panel, theme.Background, 0.35f),
                theme.PlusText, theme.IsDark ? ColorTranslator.FromHtml("#FFDAD6") : ColorTranslator.FromHtml("#A3473F"));
        }
    }

    private enum ButtonStyle { Standard, Subtle, Primary }

    private static readonly CalendarPalette DefaultPalette = CalendarPalette.For(Themes.Default);
    private CalendarPalette _palette = DefaultPalette;
    private Color Page => _palette.Page;
    private Color Panel => _palette.Panel;
    private Color Ink => _palette.Ink;
    private Color Muted => _palette.Muted;
    private Color Green => _palette.Green;
    private Color GreenLight => _palette.GreenLight;
    private Color Line => _palette.Line;
    private Color Card => _palette.Card;
    private Color Error => _palette.Error;
    private readonly Dictionary<Control, (Color Back, Color Fore, Color Border, Color Hover)> _originalColors = new();

    private readonly TaskAppContext _appContext;
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 2000 };
    private readonly System.Windows.Forms.Timer _reminderTimer = new() { Interval = 12000 };
    private readonly Button[,] _dayButtons = new Button[6, 7];
    private readonly List<CalendarReminder> _reminders;
    private readonly TableLayoutPanel _calendarGrid = new();
    private readonly FlowLayoutPanel _agendaItems = new();
    private readonly Label _monthLabel = new();
    private readonly Label _todayLabel = new();
    private readonly Label _agendaDateLabel = new();
    private readonly Label _counterStatus = new();
    private readonly TextBox _counterName = new();
    private Button _calendarThemeButton = null!;
    private readonly ComboBox _counterReopen = new();
    private readonly ThemePicker _themePicker = new();
    private long _themePickerClosedAt;
    private Theme _calendarTheme = Themes.Default;
    internal Theme SelectedTheme => _calendarTheme;
    private List<CalendarLogEntry> _counterLogs = new();
    private List<TaskRecord> _counterTasks = new();
    private List<TaskRecord> _closedCounterTasks = new();
    private DateOnly _today = DateOnly.FromDateTime(DateTime.Today);
    private DateOnly _selectedDate = DateOnly.FromDateTime(DateTime.Today);
    private int _displayYear = DateTime.Today.Year;
    private int _displayMonth = DateTime.Today.Month;

    public CalendarForm(TaskAppContext appContext)
    {
        _appContext = appContext;
        _reminders = CalendarReminderStore.Load();
        _counterLogs = CalendarLogStore.LoadAll();
        _counterTasks = TaskStore.Load();
        _calendarTheme = Themes.LoadCalendarTheme();

        Text = "DayTrakr";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = ForDpi(DesignMinimumSize, DeviceDpi);
        Size = ForDpi(DesignWindowSize, DeviceDpi);
        BackColor = Page;
        Font = new Font("Segoe UI", 9F);
        KeyPreview = true;

        SuspendLayout();
        BuildLayout();
        CaptureDesign(this);
        _scale = FittingScale();
        ApplyDesign(this);
        ResumeLayout(true);
        CaptureOriginalColors(this);
        ApplyCalendarTheme(_calendarTheme);
        RefreshCounterOptions();

        _refreshTimer.Tick += (_, _) => RefreshSharedData();
        _refreshTimer.Start();
        _reminderTimer.Tick += (_, _) => CheckDueReminders();
        _reminderTimer.Start();
        FormClosed += (_, _) =>
        {
            _refreshTimer.Stop();
            _reminderTimer.Stop();
            _themePicker.Dispose();
        };
        KeyDown += (_, e) =>
        {
            if (!_dayView.Visible && e.KeyCode == Keys.Left) PreviousMonth();
            if (!_dayView.Visible && e.KeyCode == Keys.Right) NextMonth();
        };
    }

    protected override void OnLoad(EventArgs e)
    {
        var area = Screen.FromControl(this).WorkingArea.Size;
        MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        base.OnLoad(e);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(30, 18, 30, 18),
            BackColor = Page,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Page };
        _calendarThemeButton = MakeButton("Theme", ShowCalendarThemePicker, subtle: true);
        _calendarThemeButton.SetBounds(0, 4, 205, 34);
        _calendarThemeButton.TextAlign = ContentAlignment.MiddleLeft;
        header.Controls.Add(_calendarThemeButton);
        _themePicker.Closed += (_, _) => _themePickerClosedAt = Environment.TickCount64;
        _themePicker.ThemePicked += SetCalendarTheme;
        var headerActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 330,
            Height = 42,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Page,
        };
        _todayLabel.SetBounds(0, 4, 224, 34);
        _todayLabel.TextAlign = ContentAlignment.MiddleRight;
        _todayLabel.ForeColor = Ink;
        _todayLabel.Font = new Font("Segoe UI", 9F);
        var todayButton = MakeButton("Today", GoToday, subtle: true);
        todayButton.SetBounds(0, 4, 82, 34);
        todayButton.Margin = new Padding(12, 4, 0, 0);
        headerActions.Controls.Add(_todayLabel);
        headerActions.Controls.Add(todayButton);
        header.Controls.Add(headerActions);
        root.Controls.Add(header, 0, 0);

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Page,
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var bodyHost = new Panel { Dock = DockStyle.Fill, BackColor = Page };
        root.Controls.Add(bodyHost, 0, 1);
        _monthView = body;
        bodyHost.Controls.Add(body);
        bodyHost.Controls.Add(BuildDayView());

        var calendarPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Panel,
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 16, 0),
            ColumnCount = 1,
            RowCount = 2,
        };
        calendarPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        calendarPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        calendarPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        calendarPanel.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, calendarPanel.ClientRectangle, Line, ButtonBorderStyle.Solid);
        body.Controls.Add(calendarPanel, 0, 0);

        var monthBar = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Panel };
        _monthLabel.SetBounds(8, 8, 280, 36);
        _monthLabel.Font = new Font("Segoe UI", 18F, FontStyle.Bold);
        _monthLabel.ForeColor = Ink;
        var next = MakeButton(">", NextMonth, subtle: true);
        next.SetBounds(0, 9, 42, 34);
        next.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        var previous = MakeButton("<", PreviousMonth, subtle: true);
        previous.SetBounds(0, 9, 42, 34);
        previous.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        monthBar.Controls.Add(_monthLabel);
        monthBar.Controls.Add(next);
        monthBar.Controls.Add(previous);
        monthBar.Layout += (_, _) =>
        {
            next.Left = monthBar.ClientSize.Width - Z(8) - next.Width;
            previous.Left = next.Left - Z(48);
        };
        calendarPanel.Controls.Add(monthBar, 0, 0);

        _calendarGrid.Dock = DockStyle.Fill;
        _calendarGrid.ColumnCount = 7;
        _calendarGrid.RowCount = 7;
        _calendarGrid.Padding = new Padding(4, 2, 4, 4);
        _calendarGrid.BackColor = Panel;
        for (var col = 0; col < 7; col++)
        {
            _calendarGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 7));
            var weekday = new Label
            {
                Text = new[] { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" }[col],
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Muted,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                BackColor = Panel,
            };
            _calendarGrid.Controls.Add(weekday, col, 0);
        }
        _calendarGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        for (var row = 0; row < 6; row++)
        {
            _calendarGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / 6));
            for (var col = 0; col < 7; col++)
            {
                var button = new DayButton
                {
                    Dock = DockStyle.Fill,
                    FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.TopLeft,
                    Padding = new Padding(8, 7, 4, 4),
                    BackColor = Panel,
                    ForeColor = Ink,
                    Font = new Font("Segoe UI", 9F),
                    Margin = new Padding(2),
                    UseVisualStyleBackColor = false,
                };
                button.FlatAppearance.BorderColor = Line;
                button.Click += (_, _) =>
                {
                    if (button.Tag is DateOnly day) SelectDate(day);
                };
                button.DoubleClick += (_, _) =>
                {
                    if (button.Tag is DateOnly day) OpenDayView(day);
                };
                _dayButtons[row, col] = button;
                _calendarGrid.Controls.Add(button, col, row + 1);
            }
        }
        calendarPanel.Controls.Add(_calendarGrid, 0, 1);

        var agendaPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Panel,
            Padding = new Padding(16),
        };
        agendaPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        agendaPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        agendaPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        agendaPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        agendaPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 172));
        agendaPanel.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, agendaPanel.ClientRectangle, Line, ButtonBorderStyle.Solid);
        body.Controls.Add(agendaPanel, 1, 0);

        var agendaHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Panel,
            Margin = new Padding(3, 0, 3, 6),
        };
        agendaHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var agendaTitle = new Label
        {
            Text = "YOUR AGENDA",
            ForeColor = Green,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4),
        };
        _agendaDateLabel.AutoSize = true;
        _agendaDateLabel.Margin = new Padding(0, 0, 0, 8);
        _agendaDateLabel.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
        _agendaDateLabel.ForeColor = Ink;
        var addButton = MakeButton("+  Add reminder", AddReminder, primary: true);
        addButton.Height = 32;
        addButton.Dock = DockStyle.Top;
        addButton.Margin = Padding.Empty;
        agendaHeader.Controls.Add(agendaTitle, 0, 0);
        agendaHeader.Controls.Add(_agendaDateLabel, 0, 1);
        agendaHeader.Controls.Add(addButton, 0, 2);
        agendaPanel.Controls.Add(agendaHeader, 0, 0);

        _agendaItems.Dock = DockStyle.Fill;
        _agendaItems.FlowDirection = FlowDirection.TopDown;
        _agendaItems.WrapContents = false;
        _agendaItems.AutoScroll = true;
        _agendaItems.BackColor = Panel;
        _agendaItems.SizeChanged += (_, _) =>
        {
            foreach (var card in _agendaItems.Controls.OfType<Panel>())
            {
                card.Width = AgendaCardWidth(card);
                StretchChildren(card);
            }
        };
        agendaPanel.Controls.Add(_agendaItems, 0, 1);
        agendaPanel.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Line }, 0, 2);
        agendaPanel.Controls.Add(BuildCounterPanel(), 0, 3);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            BackColor = Page,
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var footerNote = new Label
        {
            Text = "Reminders are saved on this device.",
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            ForeColor = Muted,
            Font = new Font("Segoe UI", 8F),
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var version = typeof(CalendarForm).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "AppVersion").Value
            ?? throw new InvalidOperationException("The application version is missing.");
        var versionLabel = new Label
        {
            Text = $"v{version}",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            ForeColor = Muted,
            Font = new Font("Segoe UI", 8F),
            TextAlign = ContentAlignment.MiddleRight,
        };
        footer.Controls.Add(footerNote, 0, 0);
        footer.Controls.Add(versionLabel, 1, 0);
        root.Controls.Add(footer, 0, 2);
    }

    private Control BuildCounterPanel()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Size = new Size(288, 165),
            BackColor = Panel,
            Padding = new Padding(0, 8, 0, 0),
        };
        var header = new Label
        {
            Text = "DAYTRAKR",
            AutoSize = true,
            ForeColor = Green,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            Location = new Point(0, 6),
        };
        _counterName.PlaceholderText = "Counter name";
        _counterName.SetBounds(0, 28, 270, 28);
        _counterName.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _counterName.BackColor = Card;
        _counterName.ForeColor = Ink;
        _counterName.BorderStyle = BorderStyle.FixedSingle;
        _counterName.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                CreateCounter();
                e.SuppressKeyPress = true;
            }
        };
        _counterReopen.DropDownStyle = ComboBoxStyle.DropDownList;
        _counterReopen.SetBounds(0, 61, 270, 28);
        _counterReopen.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _counterReopen.BackColor = Card;
        _counterReopen.ForeColor = Ink;
        _counterReopen.SelectedIndexChanged += (_, _) => ReopenCounter();
        var createButton = MakeButton("Create counter", CreateCounter, primary: true);
        createButton.SetBounds(0, 95, 270, 32);
        createButton.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _counterStatus.SetBounds(0, 131, 270, 34);
        _counterStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _counterStatus.ForeColor = Muted;
        _counterStatus.Font = new Font("Segoe UI", 8F);
        _counterStatus.AutoEllipsis = true;
        _counterStatus.Text = "Enter a counter name.";
        panel.Controls.AddRange(new Control[]
        {
            header, _counterName, _counterReopen, createButton, _counterStatus,
        });
        panel.SizeChanged += (_, _) => StretchChildren(panel);
        return panel;
    }

    private Button MakeButton(string text, Action action, bool primary = false, bool subtle = false)
    {
        var button = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Green : subtle ? Panel : Page,
            ForeColor = primary ? Color.White : subtle ? Green : Ink,
            Font = new Font("Segoe UI", 9F, primary ? FontStyle.Bold : FontStyle.Regular),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            Tag = primary ? ButtonStyle.Primary : subtle ? ButtonStyle.Subtle : ButtonStyle.Standard,
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = primary ? ColorTranslator.FromHtml("#1F503F") : GreenLight;
        button.Click += (_, _) => action();
        return button;
    }

    private void CaptureOriginalColors(Control control)
    {
        var button = control as Button;
        _originalColors[control] = (control.BackColor, control.ForeColor,
            button?.FlatAppearance.BorderColor ?? Color.Empty,
            button?.FlatAppearance.MouseOverBackColor ?? Color.Empty);
        foreach (Control child in control.Controls)
        {
            CaptureOriginalColors(child);
        }
    }

    private Color MapOriginalColor(Color color)
    {
        if (color.IsEmpty) return color;
        int value = color.ToArgb();
        if (value == DefaultPalette.Page.ToArgb()) return Page;
        if (value == DefaultPalette.Panel.ToArgb()) return Panel;
        if (value == DefaultPalette.Ink.ToArgb()) return Ink;
        if (value == DefaultPalette.Muted.ToArgb()) return Muted;
        if (value == DefaultPalette.Green.ToArgb()) return Green;
        if (value == DefaultPalette.GreenLight.ToArgb()) return GreenLight;
        if (value == DefaultPalette.Line.ToArgb()) return Line;
        if (value == DefaultPalette.Card.ToArgb()) return Card;
        return color;
    }

    private void ShowCalendarThemePicker()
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
        _themePicker.Rebuild(_calendarTheme);
        _themePicker.Show(_calendarThemeButton, 0, _calendarThemeButton.Height);
    }

    private void SetCalendarTheme(Theme theme)
    {
        try
        {
            Themes.SaveCalendarTheme(theme);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The calendar theme could not be saved.\r\n\r\n{ex.Message}",
                "Theme save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        ApplyCalendarTheme(theme);
    }

    private void ApplyCalendarTheme(Theme theme)
    {
        bool statusIsError = _counterStatus.ForeColor.ToArgb() == Error.ToArgb();
        bool statusIsSuccess = _counterStatus.ForeColor.ToArgb() == Green.ToArgb();
        _calendarTheme = theme;
        _palette = CalendarPalette.For(theme);
        if (IsHandleCreated) ApplyTitleBarTheme(Handle, Page, Ink);

        foreach (var (control, colors) in _originalColors)
        {
            control.BackColor = MapOriginalColor(colors.Back);
            control.ForeColor = MapOriginalColor(colors.Fore);
            if (control is Button button)
            {
                button.FlatAppearance.BorderColor = MapOriginalColor(colors.Border);
                button.FlatAppearance.MouseOverBackColor = MapOriginalColor(colors.Hover);
                if (button.Tag is ButtonStyle.Primary)
                {
                    button.BackColor = theme.PlusBack;
                    button.ForeColor = _palette.PrimaryText;
                    button.FlatAppearance.MouseOverBackColor = Themes.Blend(theme.PlusBack, theme.PlusText, 0.12f);
                }
            }
        }

        _calendarThemeButton.Text = $"Theme: {theme.Name}";
        _counterStatus.ForeColor = statusIsError ? Error : statusIsSuccess ? Green : Muted;
        RefreshCalendar();
        Invalidate(true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyTitleBarTheme(Handle, Page, Ink);
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private static void ApplyTitleBarTheme(IntPtr handle, Color background, Color foreground)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;

        const int borderColorAttribute = 34;
        const int captionColorAttribute = 35;
        const int textColorAttribute = 36;
        int captionColor = SystemInformation.HighContrast ? -1 : ColorTranslator.ToWin32(background);
        int textColor = SystemInformation.HighContrast ? -1 : ColorTranslator.ToWin32(foreground);
        SetTitleBarAttribute(handle, borderColorAttribute, captionColor);
        SetTitleBarAttribute(handle, captionColorAttribute, captionColor);
        SetTitleBarAttribute(handle, textColorAttribute, textColor);
    }

    private static void SetTitleBarAttribute(IntPtr handle, int attribute, int value)
    {
        int result = DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));
        if (result < 0)
            Trace.TraceWarning("Could not apply window theme attribute {0}: 0x{1:X8}", attribute, result);
    }

    private void RefreshCalendar()
    {
        _today = DateOnly.FromDateTime(DateTime.Today);
        _todayLabel.Text = _today.ToDateTime(TimeOnly.MinValue).ToString("dddd, MMMM dd", CultureInfo.CurrentCulture);
        _monthLabel.Text = new DateOnly(_displayYear, _displayMonth, 1).ToString("MMMM yyyy", CultureInfo.CurrentCulture);
        var firstWeekday = ((int)new DateOnly(_displayYear, _displayMonth, 1).DayOfWeek + 6) % 7;
        var daysInMonth = DateTime.DaysInMonth(_displayYear, _displayMonth);
        for (var row = 0; row < 6; row++)
        {
            for (var col = 0; col < 7; col++)
            {
                var dayNumber = row * 7 + col - firstWeekday + 1;
                var button = _dayButtons[row, col];
                if (dayNumber < 1 || dayNumber > daysInMonth)
                {
                    button.Text = "";
                    button.Tag = null;
                    button.Enabled = false;
                    button.BackColor = Panel;
                    continue;
                }
                var day = new DateOnly(_displayYear, _displayMonth, dayNumber);
                var items = ItemsFor(day);
                var incomplete = items.Count(item => item is CalendarReminder reminder && !reminder.Done);
                var hasDone = items.Any(item => item is CalendarLogEntry || item is CalendarReminder { Done: true });
                var text = dayNumber.ToString(CultureInfo.InvariantCulture);
                if (incomplete > 0)
                    text += $"\r\n{incomplete} reminder{(incomplete == 1 ? "" : "s")}";
                else if (hasDone)
                    text += "\r\nDone";
                button.Text = text;
                button.Tag = day;
                button.Enabled = true;
                button.BackColor = day == _selectedDate ? GreenLight : Panel;
                button.ForeColor = day == _today || day == _selectedDate ? Green : Ink;
                button.Font = new Font(Font,
                    day == _today || day == _selectedDate ? FontStyle.Bold : FontStyle.Regular);
            }
        }
        RenderAgenda();
        if (_dayView.Visible) RenderDayView();
    }

    private List<object> ItemsFor(DateOnly day)
    {
        var key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return _reminders.Where(reminder => reminder.Date == key)
            .Cast<object>()
            .Concat(_counterLogs.Where(log => log.Date == key && log.Source == "day_counter"))
            .OrderBy(item => item switch
            {
                CalendarReminder reminder => reminder.Time,
                CalendarLogEntry log => log.Time,
                _ => "23:59",
            }, StringComparer.Ordinal)
            .ToList();
    }

    private void RenderAgenda()
    {
        _agendaDateLabel.Text = _selectedDate.ToDateTime(TimeOnly.MinValue)
            .ToString("dddd\r\nMMMM dd", CultureInfo.CurrentCulture);
        foreach (var child in _agendaItems.Controls.Cast<Control>().ToArray())
        {
            _agendaItems.Controls.Remove(child);
            child.Dispose();
        }
        var items = ItemsFor(_selectedDate);
        if (items.Count == 0)
        {
            var heading = new Label
            {
                Text = "Nothing planned yet.",
                AutoSize = true,
                ForeColor = Muted,
                Font = new Font("Segoe UI", 9F),
                Margin = new Padding(6, 14, 6, 0),
            };
            var hint = new Label
            {
                Text = "Add a reminder to this day.",
                AutoSize = true,
                ForeColor = Muted,
                Font = new Font("Segoe UI", 8F),
                Margin = new Padding(6, 2, 6, 6),
            };
            foreach (var label in new[] { heading, hint })
            {
                CaptureDesign(label);
                ApplyDesign(label);
                _agendaItems.Controls.Add(label);
            }
        }
        else
        {
            foreach (var item in items)
            {
                var card = item is CalendarLogEntry log
                    ? BuildCounterCard(log)
                    : BuildReminderCard((CalendarReminder)item);
                CaptureDesign(card);
                ApplyDesign(card);
                card.Width = AgendaCardWidth(card);
                StretchChildren(card);
                _agendaItems.Controls.Add(card);
            }
        }
    }

    private Control BuildCounterCard(CalendarLogEntry log)
    {
        var card = NewCard(100);
        var title = new Label
        {
            Text = log.Title,
            Location = new Point(0, 0),
            Size = new Size(270, 32),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Ink,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            AutoEllipsis = true,
        };
        var details = new Label
        {
            Text = $"Day {log.DayCount} · {log.Time}",
            Location = new Point(0, 32),
            Size = new Size(270, 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Green,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
        };
        var delete = MakeButton("Delete", () => DeleteCounterEntry(log), subtle: true);
        delete.SetBounds(0, 55, 76, 28);
        card.Controls.AddRange(new Control[] { title, details, delete });
        return card;
    }

    private void DeleteCounterEntry(CalendarLogEntry log)
    {
        if (MessageBox.Show(this,
                $"Delete '{log.Title}'? Its counter will decrease by one and move to previous counters if it reaches zero.",
                "Delete counter entry", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        TaskRecord? task;
        try
        {
            task = CalendarLogStore.DeleteCompletion(log.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException)
        {
            MessageBox.Show(this, $"The counter entry could not be deleted.\r\n\r\n{ex.Message}",
                "Calendar delete failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            RefreshSharedData();
            return;
        }
        _appContext.UpdateCounterAfterCompletionDeleted(task);
        _counterLogs.RemoveAll(entry => entry.Id == log.Id);
        RefreshCalendar();
        RefreshCounterOptions();
    }

    private Control BuildReminderCard(CalendarReminder reminder)
    {
        var card = NewCard(reminder.Notes.Length > 0 ? 136 : 104);
        var done = new CheckBox
        {
            Checked = reminder.Done,
            AutoSize = true,
            Location = new Point(0, 2),
        };
        done.CheckedChanged += (_, _) =>
        {
            reminder.Done = done.Checked;
            SaveRemindersAndRefresh();
        };
        var title = new Label
        {
            Text = reminder.Title,
            Location = new Point(24, 0),
            Size = new Size(246, 34),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = reminder.Done ? Muted : Ink,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            AutoEllipsis = true,
        };
        var time = new Label
        {
            Text = reminder.Time,
            Location = new Point(24, 32),
            Size = new Size(246, 18),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Green,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
        };
        var edit = MakeButton("Edit", () => ShowReminderDialog(reminder), subtle: true);
        edit.SetBounds(24, 54, 68, 28);
        var delete = MakeButton("Delete", () => DeleteReminder(reminder), subtle: true);
        delete.SetBounds(98, 54, 76, 28);
        card.Controls.AddRange(new Control[] { done, title, time, edit, delete });
        if (!string.IsNullOrWhiteSpace(reminder.Notes))
        {
            card.Controls.Add(new Label
            {
                Text = reminder.Notes,
                Location = new Point(24, 84),
                Size = new Size(246, 44),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                ForeColor = Muted,
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true,
            });
        }
        return card;
    }

    private int AgendaCardWidth(Control card) => _agendaItems.Width -
        SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi) - card.Margin.Horizontal;

    private Panel NewCard(int height) => new()
    {
        Width = 270,
        Height = height,
        BackColor = Card,
        Margin = new Padding(0, 4, 4, 4),
        Padding = new Padding(9, 8, 9, 6),
    };

    private void SelectDate(DateOnly date)
    {
        _selectedDate = date;
        _displayYear = date.Year;
        _displayMonth = date.Month;
        RefreshCalendar();
    }
    private void GoToday() => SelectDate(DateOnly.FromDateTime(DateTime.Today));
    private void PreviousMonth()
    {
        var month = new DateOnly(_displayYear, _displayMonth, 1).AddMonths(-1);
        _displayYear = month.Year;
        _displayMonth = month.Month;
        RefreshCalendar();
    }
    private void NextMonth()
    {
        var month = new DateOnly(_displayYear, _displayMonth, 1).AddMonths(1);
        _displayYear = month.Year;
        _displayMonth = month.Month;
        RefreshCalendar();
    }
    private void AddReminder() => ShowReminderDialog(null);

    private void ShowReminderDialog(CalendarReminder? existing)
    {
        using var dialog = new ReminderDialog(_selectedDate, existing, _palette);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result == null) return;
        if (existing == null)
            _reminders.Add(dialog.Result);
        else
        {
            var index = _reminders.FindIndex(reminder => reminder.Id == existing.Id);
            if (index >= 0) _reminders[index] = dialog.Result;
        }
        if (_dayView.Visible) _selectedReminderId = dialog.Result.Id;
        SaveRemindersAndRefresh();
        if (_dayView.Visible) ScrollSelectedDayReminderIntoView();
    }

    private void DeleteReminder(CalendarReminder reminder)
    {
        if (MessageBox.Show(this, $"Delete '{reminder.Title}'?", "Delete reminder",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            _reminders.Remove(reminder);
            SaveRemindersAndRefresh();
        }
    }

    private void SaveRemindersAndRefresh()
    {
        try
        {
            CalendarReminderStore.Save(_reminders);
            RefreshCalendar();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The reminder could not be saved.\r\n\r\n{ex.Message}",
                "Calendar save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void CreateCounter()
    {
        var title = _counterName.Text.Trim();
        if (title.Length == 0)
        {
            _counterStatus.Text = "Enter a name for the counter.";
            _counterStatus.ForeColor = Error;
            _counterName.Focus();
            return;
        }
        if (title.Length > 60)
        {
            _counterStatus.Text = "Counter names can be at most 60 characters.";
            _counterStatus.ForeColor = Error;
            return;
        }
        _appContext.CreateCounterFromCalendar(title, _calendarTheme.Name);
        _counterName.Clear();
        _counterStatus.Text = $"Opened \"{title}\".";
        _counterStatus.ForeColor = Green;
        RefreshCounterOptions();
    }

    private void ReopenCounter()
    {
        var index = _counterReopen.SelectedIndex;
        if (index <= 0 || index > _closedCounterTasks.Count) return;
        var task = _closedCounterTasks[index - 1];
        _counterReopen.SelectedIndex = 0;
        _appContext.ReopenCounterFromCalendar(task.Id);
        RefreshCounterOptions();
    }

    private void RefreshCounterOptions()
    {
        _counterTasks = TaskStore.Load();
        _closedCounterTasks = _counterTasks.Where(task => !task.IsOpen).ToList();
        _counterReopen.BeginUpdate();
        _counterReopen.Items.Clear();
        _counterReopen.Items.Add("Reopen a saved counter...");
        foreach (var task in _closedCounterTasks)
            _counterReopen.Items.Add($"{task.Title} · {task.Days} {(task.Days == 1 ? "day" : "days")}");
        _counterReopen.SelectedIndex = 0;
        _counterReopen.EndUpdate();
    }

    private void RefreshSharedData()
    {
        try
        {
            var logs = CalendarLogStore.LoadAll();
            if (!_counterLogs.SequenceEqual(logs))
            {
                _counterLogs = logs;
                RefreshCalendar();
            }
            var tasks = TaskStore.Load();
            if (!_counterTasks.SequenceEqual(tasks))
                RefreshCounterOptions();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _counterStatus.Text = $"Counter data could not be refreshed: {ex.Message}";
            _counterStatus.ForeColor = Error;
        }
    }

    private void CheckDueReminders()
    {
        var now = DateTime.Now;
        var due = new List<CalendarReminder>();
        foreach (var reminder in _reminders)
        {
            if (reminder.Done || reminder.Alerted ||
                !DateOnly.TryParseExact(reminder.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
                !TimeOnly.TryParseExact(reminder.Time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                continue;
            if (date.ToDateTime(time) <= now)
            {
                reminder.Alerted = true;
                due.Add(reminder);
            }
        }
        if (due.Count == 0) return;
        try
        {
            CalendarReminderStore.Save(_reminders);
            RefreshCalendar();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }
        MessageBox.Show(this,
            string.Join(Environment.NewLine, due.Select(reminder => $"{reminder.Time}  {reminder.Title}")),
            "Reminder", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private sealed class ReminderDialog : Form
    {
        private readonly TextBox _title = new();
        private readonly TextBox _time = new();
        private readonly TextBox _notes = new();
        private readonly DateOnly _date;
        private readonly CalendarReminder? _existing;
        private readonly CalendarPalette _palette;
        public CalendarReminder? Result { get; private set; }

        public ReminderDialog(DateOnly date, CalendarReminder? existing, CalendarPalette palette)
        {
            _date = date;
            _existing = existing;
            _palette = palette;
            Text = existing == null ? "New reminder" : "Edit reminder";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(410, 390);
            BackColor = _palette.Panel;

            var heading = new Label
            {
                Text = existing == null ? "NEW REMINDER" : "EDIT REMINDER",
                Location = new Point(24, 20),
                AutoSize = true,
                ForeColor = _palette.Green,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            };
            var dateLabel = new Label
            {
                Text = date.ToDateTime(TimeOnly.MinValue).ToString("dddd, MMMM dd, yyyy", CultureInfo.CurrentCulture),
                Location = new Point(24, 46),
                Size = new Size(360, 32),
                ForeColor = _palette.Ink,
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            };
            AddFieldLabel("REMINDER", 91);
            _title.SetBounds(24, 111, 362, 30);
            _title.Text = existing?.Title ?? "";
            AddFieldLabel("TIME (24-HOUR, HH:MM)", 153);
            _time.SetBounds(24, 173, 362, 30);
            _time.Text = existing?.Time ?? "09:00";
            AddFieldLabel("NOTES", 215);
            _notes.SetBounds(24, 235, 362, 78);
            _notes.Multiline = true;
            _notes.ScrollBars = ScrollBars.Vertical;
            _notes.Text = existing?.Notes ?? "";
            foreach (var field in new[] { _title, _time, _notes })
            {
                field.BackColor = _palette.Card;
                field.ForeColor = _palette.Ink;
            }
            var cancel = new Button
            {
                Text = "Cancel",
                DialogResult = DialogResult.Cancel,
                Bounds = new Rectangle(194, 332, 90, 34),
                BackColor = _palette.Panel,
                ForeColor = _palette.Ink,
                FlatStyle = FlatStyle.Flat,
            };
            var save = new Button
            {
                Text = "Save reminder",
                Bounds = new Rectangle(292, 332, 94, 34),
                BackColor = _palette.Green,
                ForeColor = _palette.Panel,
                FlatStyle = FlatStyle.Flat,
            };
            save.Click += (_, _) => SaveReminder();
            Controls.AddRange(new Control[] { heading, dateLabel, _title, _time, _notes, cancel, save });
            AcceptButton = save;
            CancelButton = cancel;
            ResumeLayout(false);
            PerformLayout();
        }

        private void AddFieldLabel(string text, int top)
        {
            Controls.Add(new Label
            {
                Text = text,
                Location = new Point(24, top),
                AutoSize = true,
                ForeColor = _palette.Muted,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            });
        }

        private void SaveReminder()
        {
            var title = _title.Text.Trim();
            if (title.Length == 0)
            {
                MessageBox.Show(this, "Enter a reminder title.", "A title is needed",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _title.Focus();
                return;
            }
            if (!TimeOnly.TryParseExact(_time.Text.Trim(), "HH:mm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                MessageBox.Show(this, "Enter a time in 24-hour HH:MM format.", "Check the time",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _time.Focus();
                return;
            }
            Result = new CalendarReminder
            {
                Id = _existing?.Id ?? Guid.NewGuid().ToString("D"),
                Title = title,
                Date = _date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Time = time.ToString("HH:mm", CultureInfo.InvariantCulture),
                Notes = _notes.Text.Trim(),
                Done = _existing?.Done ?? false,
                Alerted = _existing?.Alerted ?? false,
            };
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
