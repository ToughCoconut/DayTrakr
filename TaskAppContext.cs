using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace DayCounterWidget;

public sealed class TaskAppContext : ApplicationContext
{
    private readonly List<Form1> _windows = new();
    private CalendarForm? _calendarForm;
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _trayMenu;
    private IntPtr _trayIconHandle;
    private bool _isExiting;
    private bool _hasShownTrayTip;

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    public TaskAppContext()
    {
        _trayMenu = new ContextMenuStrip();
        _trayMenu.Items.Add("Open Calendar", null, (_, _) => OpenCalendar());
        _trayMenu.Items.Add("Show all", null, (_, _) => ShowAll());
        _trayMenu.Items.Add("Add new task", null, (_, _) => AddTask());

        var themesItem = new ToolStripMenuItem("Theme for all counters");
        var trayPicker = new ThemePicker();
        themesItem.DropDown = trayPicker;
        themesItem.DropDownOpening += (_, _) => trayPicker.Rebuild(SharedTheme());
        trayPicker.ThemePicked += theme =>
        {
            _trayMenu.Close();
            ApplyThemeToAll(theme);
        };
        _trayMenu.Items.Add(themesItem);

        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("Exit", null, (_, _) => ExitAll());

        _trayIcon = new NotifyIcon
        {
            Text = "DayTrakr",
            ContextMenuStrip = _trayMenu,
        };
        _trayIcon.DoubleClick += (_, _) => ShowAll();
        UpdateTrayIcon();
        _trayIcon.Visible = true;

        TaskStore.AssignMissingThemes(Themes.LegacyAppTheme().Name);

        var openTasks = TaskStore.Load().Where(t => t.IsOpen).ToList();
        for (int i = 0; i < openTasks.Count; i++)
        {
            OpenWindow(openTasks[i], i);
        }

        OpenCalendar();

        if (_windows.Count == 0 && _calendarForm == null)
        {
            ShowTrayTipOnce();
        }

        UpdateTrayIcon();
    }

    private void OpenWindow(TaskRecord task, int cascadeIndex)
    {
        var window = new Form1(task, cascadeIndex);
        window.AddTaskRequested += (_, _) => AddTask();
        window.FormClosed += (_, _) => RemoveWindow(window);
        window.VisibleChanged += (_, _) =>
        {
            if (_isExiting)
            {
                return;
            }

            TaskStore.SetOpen(window.TaskId, window.Visible);
            if (!window.Visible)
            {
                ShowTrayTipOnce();
            }
        };
        _windows.Add(window);
        window.Show();
    }

    private void Reopen(TaskRecord task)
    {
        var existing = _windows.FirstOrDefault(w => w.TaskId == task.Id);
        if (existing != null)
        {
            existing.Show();
            existing.Activate();
        }
        else
        {
            OpenWindow(task, _windows.Count);
        }
    }

    private void OpenCalendar()
    {
        if (_calendarForm == null || _calendarForm.IsDisposed)
        {
            try
            {
                _calendarForm = new CalendarForm(this);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                MessageBox.Show(
                    $"The calendar data could not be loaded.\n\n{ex.Message}",
                    "Calendar unavailable",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            _calendarForm.FormClosed += (_, _) => _calendarForm = null;
            _calendarForm.Show();
            return;
        }

        if (!_calendarForm.Visible)
        {
            _calendarForm.Show();
        }
        _calendarForm.Activate();
    }

    internal void CreateCounterFromCalendar(string title, string? themeName)
    {
        var task = TaskStore.AddTask(title, themeName);
        OpenWindow(task, _windows.Count);
        UpdateTrayIcon();
    }

    internal void ReopenCounterFromCalendar(string taskId)
    {
        var task = TaskStore.Load().FirstOrDefault(candidate => candidate.Id == taskId);
        if (task == null)
        {
            MessageBox.Show("That saved counter could not be found.", "Counter unavailable",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        TaskStore.SetOpen(task.Id, true);
        Reopen(task);
    }

    internal void UpdateCounterAfterCompletionDeleted(TaskRecord? task)
    {
        if (task != null)
        {
            _windows.FirstOrDefault(window => window.TaskId == task.Id)?.UpdateAfterCompletionDeleted(task);
        }
    }

    private void ShowTrayTipOnce()
    {
        if (_hasShownTrayTip)
        {
            return;
        }

        _hasShownTrayTip = true;
        _trayIcon.ShowBalloonTip(
            3000,
            "DayTrakr",
            "Still running in the tray. Double-click the icon to bring it back, or right-click → Exit to shut it down.",
            ToolTipIcon.None);
    }

    private void AddTask()
    {
        var closedTasks = TaskStore.Load().Where(t => !t.IsOpen).ToList();
        Theme calendarTheme;
        try
        {
            calendarTheme = _calendarForm?.SelectedTheme ?? Themes.LoadCalendarTheme();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"The calendar theme could not be loaded.\n\n{ex.Message}",
                "Theme unavailable", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        var choice = InputDialog.Ask(closedTasks, calendarTheme);

        if (choice?.NewTitle is { } title)
        {
            OpenWindow(TaskStore.AddTask(title, choice.ThemeName), _windows.Count);
            UpdateTrayIcon();
        }
        else if (choice?.Reopen is { } task)
        {
            Reopen(task);
        }
    }

    private void RemoveWindow(Form1 window)
    {
        _windows.Remove(window);
        UpdateTrayIcon();
    }

    private static Theme? SharedTheme()
    {
        var names = TaskStore.Load().Select(t => t.ThemeName).Distinct().ToList();
        return names.Count == 1 ? Themes.Find(names[0]) : null;
    }

    private void ApplyThemeToAll(Theme theme)
    {
        TaskStore.SetThemeForAll(theme.Name);
        foreach (var window in _windows)
        {
            window.SetTheme(theme);
        }
    }

    private void ShowAll()
    {
        var tasks = TaskStore.Load();
        if (tasks.Count == 0)
        {
            AddTask();
            return;
        }

        foreach (var task in tasks)
        {
            Reopen(task);
        }
    }

    private void ExitAll()
    {
        _isExiting = true;
        _trayIcon.Visible = false;

        _calendarForm?.Close();

        foreach (var window in _windows.ToArray())
        {
            window.ExitForReal();
        }

        ExitThread();
    }

    private void UpdateTrayIcon()
    {
        var oldIcon = _trayIcon.Icon;
        var oldHandle = _trayIconHandle;

        int count = TaskStore.Load().Count;
        _trayIcon.Icon = BuildTrayIcon(count);
        _trayIcon.Text = count == 1 ? "DayTrakr: 1 counter" : $"DayTrakr: {count} counters";

        oldIcon?.Dispose();
        if (oldHandle != IntPtr.Zero)
        {
            DestroyIcon(oldHandle);
        }
    }

    private Icon BuildTrayIcon(int taskCount)
    {
        var text = taskCount.ToString();
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var backgroundBrush = new SolidBrush(Themes.Default.Background))
            {
                g.FillRectangle(backgroundBrush, 0, 0, 32, 32);
            }

            using var font = new Font("Segoe UI", 16f, FontStyle.Bold);
            using var brush = new SolidBrush(Themes.Default.Text);
            var size = g.MeasureString(text, font);
            var point = new PointF((32 - size.Width) / 2, (32 - size.Height) / 2);
            g.DrawString(text, font, brush, point);
        }

        _trayIconHandle = bitmap.GetHicon();
        return Icon.FromHandle(_trayIconHandle);
    }
}
