using System.Globalization;

namespace DayCounterWidget;

public sealed partial class CalendarForm
{
    private int TimelineHourWidth => Z(120);
    private int TimelineLeft => Z(32);
    private int TimelineItemWidth => Z(170);
    private int TimelineLaneHeight => Z(58);
    private readonly TableLayoutPanel _dayView = new();
    private Control _monthView = null!;
    private readonly Label _dayViewDate = new();
    private readonly Panel _timelineScroll = new();
    private readonly Panel _timelineContent = new();
    private readonly Label _dayDetailsTitle = new();
    private readonly Label _dayDetailsTime = new();
    private readonly TextBox _dayDetailsNotes = new();
    private readonly Button _dayDone = new();
    private readonly Button _dayEdit = new();
    private readonly Button _dayDelete = new();
    private string? _selectedReminderId;

    private sealed class DayButton : Button
    {
        public DayButton()
        {
            SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
        }
    }

    private Control BuildDayView()
    {
        _dayView.Dock = DockStyle.Fill;
        _dayView.Visible = false;
        _dayView.BackColor = Panel;
        _dayView.Padding = new Padding(16);
        _dayView.ColumnCount = 1;
        _dayView.RowCount = 4;
        _dayView.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        _dayView.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        _dayView.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _dayView.RowStyles.Add(new RowStyle(SizeType.Absolute, 184));
        _dayView.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, _dayView.ClientRectangle, Line, ButtonBorderStyle.Solid);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, BackColor = Panel };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        var back = MakeButton("< Calendar", CloseDayView, subtle: true);
        back.Dock = DockStyle.Fill;
        back.Margin = new Padding(0, 4, 8, 6);
        _dayViewDate.Dock = DockStyle.Fill;
        _dayViewDate.Font = new Font("Segoe UI", 15F, FontStyle.Bold);
        _dayViewDate.ForeColor = Ink;
        _dayViewDate.TextAlign = ContentAlignment.MiddleLeft;
        _dayViewDate.AutoEllipsis = true;
        var add = MakeButton("+ Add reminder", AddReminder, primary: true);
        add.Dock = DockStyle.Fill;
        add.Margin = new Padding(8, 4, 0, 6);
        header.Controls.Add(back, 0, 0);
        header.Controls.Add(_dayViewDate, 1, 0);
        header.Controls.Add(add, 2, 0);
        _dayView.Controls.Add(header, 0, 0);

        var hint = new Label
        {
            Text = "Select a reminder to view its details. Scroll horizontally to explore the day.",
            Dock = DockStyle.Fill,
            ForeColor = Muted,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        _dayView.Controls.Add(hint, 0, 1);
        _timelineScroll.Dock = DockStyle.Fill;
        _timelineScroll.AutoScroll = true;
        _timelineScroll.BackColor = Card;
        _timelineContent.BackColor = Card;
        _timelineContent.Paint += PaintTimeline;
        _timelineScroll.Controls.Add(_timelineContent);
        _dayView.Controls.Add(_timelineScroll, 0, 2);

        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Panel,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(0, 10, 0, 0),
        };
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        _dayDetailsTitle.Dock = DockStyle.Fill;
        _dayDetailsTitle.ForeColor = Ink;
        _dayDetailsTitle.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        _dayDetailsTitle.AutoEllipsis = true;
        _dayDetailsTime.Dock = DockStyle.Fill;
        _dayDetailsTime.ForeColor = Green;
        _dayDetailsNotes.Dock = DockStyle.Fill;
        _dayDetailsNotes.Multiline = true;
        _dayDetailsNotes.ReadOnly = true;
        _dayDetailsNotes.ScrollBars = ScrollBars.Vertical;
        _dayDetailsNotes.BorderStyle = BorderStyle.None;
        _dayDetailsNotes.BackColor = Panel;
        _dayDetailsNotes.ForeColor = Muted;
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Panel, WrapContents = false };
        ConfigureDayAction(_dayDone, "Mark done", ToggleDayReminder);
        ConfigureDayAction(_dayEdit, "Edit", EditDayReminder);
        ConfigureDayAction(_dayDelete, "Delete", DeleteDayReminder);
        actions.Controls.AddRange(new Control[] { _dayDone, _dayEdit, _dayDelete });
        details.Controls.Add(_dayDetailsTitle, 0, 0);
        details.Controls.Add(_dayDetailsTime, 0, 1);
        details.Controls.Add(_dayDetailsNotes, 0, 2);
        details.Controls.Add(actions, 0, 3);
        _dayView.Controls.Add(details, 0, 3);
        return _dayView;
    }

    private void ConfigureDayAction(Button button, string text, Action action)
    {
        button.Text = text;
        button.Size = new Size(110, 30);
        button.Margin = new Padding(0, 4, 8, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = GreenLight;
        button.ForeColor = Green;
        button.UseVisualStyleBackColor = false;
        button.Click += (_, _) => action();
    }

    private void OpenDayView(DateOnly day)
    {
        SelectDate(day);
        _selectedReminderId = null;
        _monthView.Visible = false;
        _dayView.Visible = true;
        RenderDayView();
        if (_selectedReminderId == null)
            _timelineScroll.AutoScrollPosition = new Point(TimelineHourWidth * 8, 0);
        else
            ScrollSelectedDayReminderIntoView();
    }

    private void CloseDayView()
    {
        _dayView.Visible = false;
        _monthView.Visible = true;
    }

    private CalendarReminder? SelectedDayReminder() =>
        _reminders.FirstOrDefault(reminder => reminder.Id == _selectedReminderId &&
            reminder.Date == _selectedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    private void RenderDayView()
    {
        _dayViewDate.Text = _selectedDate.ToDateTime(TimeOnly.MinValue)
            .ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture);
        var date = _selectedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var reminders = _reminders.Where(reminder => reminder.Date == date)
            .OrderBy(reminder => TimeOnly.TryParseExact(reminder.Time, "HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _) ? 0 : 1)
            .ThenBy(reminder => reminder.Time, StringComparer.Ordinal).ToList();
        if (!reminders.Any(reminder => reminder.Id == _selectedReminderId))
            _selectedReminderId = reminders.FirstOrDefault()?.Id;

        var scrollPosition = new Point(-_timelineScroll.AutoScrollPosition.X, -_timelineScroll.AutoScrollPosition.Y);
        foreach (Control child in _timelineContent.Controls.Cast<Control>().ToArray())
        {
            _timelineContent.Controls.Remove(child);
            child.Dispose();
        }
        var laneEnds = new List<int>();
        foreach (var reminder in reminders)
        {
            bool validTime = TimeOnly.TryParseExact(reminder.Time, "HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time);
            int x = TimelineLeft + (validTime ? (time.Hour * 60 + time.Minute) * TimelineHourWidth / 60
                : 24 * TimelineHourWidth);
            int lane = laneEnds.FindIndex(end => x >= end);
            if (lane < 0)
            {
                lane = laneEnds.Count;
                laneEnds.Add(0);
            }
            laneEnds[lane] = x + TimelineItemWidth + Z(8);
            var item = new Button
            {
                Text = $"{(validTime ? reminder.Time : "Invalid time")}  {reminder.Title}",
                AccessibleName = $"{(validTime ? reminder.Time : "Invalid time")} {reminder.Title}",
                Tag = reminder.Id,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Bounds = new Rectangle(x, Z(82) + lane * TimelineLaneHeight, TimelineItemWidth, Z(46)),
                FlatStyle = FlatStyle.Flat,
                BackColor = reminder.Id == _selectedReminderId ? GreenLight : Panel,
                ForeColor = reminder.Done ? Muted : Ink,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
            };
            item.FlatAppearance.BorderColor = reminder.Id == _selectedReminderId ? Green : Line;
            item.Click += (_, _) =>
            {
                _selectedReminderId = reminder.Id;
                RenderDayView();
                _timelineContent.Controls.Cast<Control>()
                    .First(control => Equals(control.Tag, _selectedReminderId)).Focus();
            };
            _timelineContent.Controls.Add(item);
        }
        _timelineContent.Size = new Size(TimelineLeft + 24 * TimelineHourWidth + TimelineItemWidth,
            Math.Max(_timelineScroll.ClientSize.Height - SystemInformation.HorizontalScrollBarHeight,
                Z(100) + laneEnds.Count * TimelineLaneHeight));
        _timelineContent.Invalidate();
        _timelineScroll.AutoScrollPosition = scrollPosition;
        RenderDayDetails();
    }

    private void ScrollSelectedDayReminderIntoView()
    {
        var item = _timelineContent.Controls.Cast<Control>()
            .FirstOrDefault(control => Equals(control.Tag, _selectedReminderId));
        if (item != null) _timelineScroll.ScrollControlIntoView(item);
    }

    private void PaintTimeline(object? sender, PaintEventArgs e)
    {
        using var linePen = new Pen(Line);
        for (int hour = 0; hour <= 24; hour++)
        {
            int x = TimelineLeft + hour * TimelineHourWidth;
            e.Graphics.DrawLine(linePen, x, Z(38), x, _timelineContent.Height);
            TextRenderer.DrawText(e.Graphics, $"{hour:00}:00", Font,
                new Point(x - Z(2), Z(12)), Muted);
        }
    }

    private void RenderDayDetails()
    {
        var reminder = SelectedDayReminder();
        _dayDetailsTitle.Text = reminder?.Title ?? "No reminder selected";
        _dayDetailsTime.Text = reminder == null ? "" : $"{reminder.Time}  ·  {(reminder.Done ? "Done" : "Not done")}";
        _dayDetailsNotes.Text = reminder == null ? "Add a reminder to this day." :
            string.IsNullOrWhiteSpace(reminder.Notes) ? "No notes." : reminder.Notes;
        _dayDone.Enabled = _dayEdit.Enabled = _dayDelete.Enabled = reminder != null;
        _dayDone.Text = reminder?.Done == true ? "Mark not done" : "Mark done";
    }

    private void ToggleDayReminder()
    {
        var reminder = SelectedDayReminder();
        if (reminder == null) return;
        reminder.Done = !reminder.Done;
        SaveRemindersAndRefresh();
    }

    private void EditDayReminder()
    {
        var reminder = SelectedDayReminder();
        if (reminder != null) ShowReminderDialog(reminder);
    }

    private void DeleteDayReminder()
    {
        var reminder = SelectedDayReminder();
        if (reminder != null) DeleteReminder(reminder);
    }
}
