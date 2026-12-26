namespace DayCounterWidget;

public sealed record DialogChoice(string? NewTitle, TaskRecord? Reopen, string? ThemeName);

public class InputDialog : Form
{
    private readonly TextBox _textBox;
    private TaskRecord? _picked;
    private readonly Button _closeButton;
    private readonly RoundedButton _okButton;
    private readonly RoundedButton _cancelButton;
    private readonly Label _promptLabel;
    private readonly Label _themeLink;
    private readonly ThemePicker _themePicker = new();
    private ComboBox? _reopenList;
    private Theme _selectedTheme = Themes.Default;
    private long _themePickerClosedAt;

    private bool _dragging;
    private Point _dragCursorStart;
    private Point _dragFormStart;

    private string InputText => _textBox.Text.Trim();

    public InputDialog(string title, string prompt, IReadOnlyList<TaskRecord> closedTasks, Theme? initialTheme = null)
    {
        _selectedTheme = initialTheme ?? Themes.Default;
        Text = title;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        TopMost = true;
        ClientSize = new Size(520, 339);

        var theme = _selectedTheme;
        BackColor = theme.Background;

        _closeButton = new Button
        {
            Text = "✕",
            Font = new Font("Segoe UI", 10F),
            FlatStyle = FlatStyle.Flat,
            ForeColor = theme.Text,
            BackColor = theme.Background,
            Size = new Size(28, 28),
            Location = new Point(488, 4),
            Cursor = Cursors.Hand,
            TabStop = false,
            DialogResult = DialogResult.Cancel,
        };
        _closeButton.FlatAppearance.BorderSize = 0;
        _closeButton.FlatAppearance.MouseOverBackColor = Themes.Blend(theme.Background, theme.Text, 0.15f);

        _promptLabel = new Label
        {
            Text = prompt,
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            ForeColor = theme.Text,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false,
            Location = new Point(40, 75),
            Size = new Size(440, 50),
        };

        _textBox = new TextBox
        {
            Font = new Font("Segoe UI", 16F),
            ForeColor = theme.PlusText,
            BackColor = theme.PlusBack,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
            Location = new Point(60, 145),
            Size = new Size(400, 40),
        };

        _okButton = new RoundedButton
        {
            Text = "Add",
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            DialogResult = DialogResult.OK,
            Location = new Point(110, 205),
            Size = new Size(140, 48),
        };
        _okButton.SetColors(theme.PlusBack, theme.PlusText, theme.Background);

        _cancelButton = new RoundedButton
        {
            Text = "Cancel",
            Font = new Font("Segoe UI", 12F),
            DialogResult = DialogResult.Cancel,
            Location = new Point(270, 205),
            Size = new Size(140, 48),
        };
        _cancelButton.SetColors(theme.ResetBack, theme.ResetText, theme.Background);

        _themeLink = new Label
        {
            Text = $"Theme: {_selectedTheme.Name}",
            Font = new Font("Segoe UI", 9F, FontStyle.Underline),
            ForeColor = theme.Text,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false,
            Cursor = Cursors.Hand,
            Location = new Point(180, 309),
            Size = new Size(160, 18),
            TabStop = false,
        };
        _themeLink.Click += (_, _) => ToggleThemePicker();
        _themePicker.Closed += (_, _) => _themePickerClosedAt = Environment.TickCount64;
        _themePicker.ThemePicked += pickedTheme =>
        {
            _selectedTheme = pickedTheme;
            _themeLink.Text = $"Theme: {pickedTheme.Name}";
            ApplyDialogTheme(pickedTheme);
        };
        FormClosed += (_, _) => _themePicker.Dispose();

        Controls.Add(_promptLabel);
        Controls.Add(_textBox);
        Controls.Add(_okButton);
        Controls.Add(_cancelButton);
        Controls.Add(_closeButton);
        Controls.Add(_themeLink);
        _closeButton.BringToFront();

        AcceptButton = _okButton;
        CancelButton = _cancelButton;

        var dragSurfaces = new List<Control> { this, _promptLabel };

        if (closedTasks.Count > 0)
        {
            var reopenList = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 12F),
                ForeColor = theme.Text,
                BackColor = Themes.Blend(theme.Background, theme.Text, 0.14f),
                Location = new Point(60, 268),
                Width = 400,
                TabStop = false,
            };
            _reopenList = reopenList;
            reopenList.Items.Add("Or pick a previous counter…");
            foreach (var task in closedTasks)
            {
                reopenList.Items.Add(new ReopenItem(task));
            }
            reopenList.SelectedIndex = 0;

            reopenList.SelectionChangeCommitted += (_, _) =>
            {
                if (reopenList.SelectedItem is ReopenItem item)
                {
                    _picked = item.Task;
                    DialogResult = DialogResult.OK;
                }
            };

            Controls.Add(reopenList);
        }

        foreach (var dragSurface in dragSurfaces)
        {
            dragSurface.MouseDown += Drag_MouseDown;
            dragSurface.MouseMove += Drag_MouseMove;
            dragSurface.MouseUp += Drag_MouseUp;
        }
    }

    private void Drag_MouseDown(object? sender, MouseEventArgs e)
    {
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

        _themePicker.Rebuild(_selectedTheme);
        _themePicker.Show(_themeLink, new Point(-20, 0), ToolStripDropDownDirection.AboveRight);
    }

    private void ApplyDialogTheme(Theme theme)
    {
        BackColor = theme.Background;
        _promptLabel.ForeColor = theme.Text;
        _textBox.ForeColor = theme.PlusText;
        _textBox.BackColor = theme.PlusBack;
        _okButton.SetColors(theme.PlusBack, theme.PlusText, theme.Background);
        _cancelButton.SetColors(theme.ResetBack, theme.ResetText, theme.Background);
        _closeButton.ForeColor = theme.Text;
        _closeButton.BackColor = theme.Background;
        _closeButton.FlatAppearance.MouseOverBackColor = Themes.Blend(theme.Background, theme.Text, 0.15f);
        _themeLink.ForeColor = theme.Text;

        if (_reopenList != null)
        {
            _reopenList.ForeColor = theme.Text;
            _reopenList.BackColor = Themes.Blend(theme.Background, theme.Text, 0.14f);
        }
    }

    private sealed record ReopenItem(TaskRecord Task)
    {
        public override string ToString() => $"{Task.Title}   ·   {Task.Days} {(Task.Days == 1 ? "day" : "days")}";
    }

    public static DialogChoice? Ask(IReadOnlyList<TaskRecord> closedTasks, Theme? initialTheme = null)
    {
        using var dialog = new InputDialog("New task", "What are we counting today?", closedTasks, initialTheme);
        if (dialog.ShowDialog() != DialogResult.OK)
        {
            return null;
        }

        if (dialog._picked != null)
        {
            return new DialogChoice(null, dialog._picked, null);
        }

        return string.IsNullOrWhiteSpace(dialog.InputText)
            ? null
            : new DialogChoice(dialog.InputText, null, dialog._selectedTheme.Name);
    }
}
