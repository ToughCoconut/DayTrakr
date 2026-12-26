namespace DayCounterWidget;

public sealed class ThemePicker : ToolStripDropDown
{
    private const int ColumnWidth = 190;
    private const int HeaderHeight = 26;
    private const int RowHeight = 28;

    private readonly Panel _panel;
    private readonly ToolStripControlHost _host;
    private readonly Font _font = SystemFonts.MenuFont ?? SystemFonts.DefaultFont;
    private readonly Font _boldFont;

    private Theme? _selected;

    public event Action<Theme>? ThemePicked;

    public ThemePicker()
    {
        _boldFont = new Font(_font, FontStyle.Bold);
        Padding = new Padding(2);

        _panel = new Panel { BackColor = SystemColors.Menu, Margin = Padding.Empty };
        _host = new ToolStripControlHost(_panel)
        {
            AutoSize = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        Items.Add(_host);
        Rebuild(null);
    }

    public void Rebuild(Theme? selected)
    {
        _selected = selected;
        var old = _panel.Controls.Cast<Control>().ToArray();
        _panel.Controls.Clear();
        foreach (var control in old)
        {
            control.Dispose();
        }

        var light = Themes.All.Where(t => !t.IsDark).ToList();
        var dark = Themes.All.Where(t => t.IsDark).ToList();

        AddHeader("Light", 0);
        AddHeader("Dark", 1);

        for (int i = 0; i < light.Count; i++) AddOption(light[i], 0, i);
        for (int i = 0; i < dark.Count; i++) AddOption(dark[i], 1, i);

        int rows = Math.Max(light.Count, dark.Count);
        var size = new Size(ColumnWidth * 2, HeaderHeight + rows * RowHeight + 4);
        _panel.Size = size;
        _host.Size = size;
    }

    private void AddHeader(string text, int column)
    {
        _panel.Controls.Add(new Label
        {
            Text = text,
            Font = _boldFont,
            ForeColor = SystemColors.GrayText,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0),
            Bounds = new Rectangle(column * ColumnWidth, 0, ColumnWidth, HeaderHeight),
        });
    }

    private void AddOption(Theme theme, int column, int row)
    {
        var option = new ThemeOption(theme, ReferenceEquals(theme, _selected), _font, _boldFont)
        {
            Bounds = new Rectangle(column * ColumnWidth + 2, HeaderHeight + row * RowHeight, ColumnWidth - 4, RowHeight - 2),
        };
        option.Click += (_, _) =>
        {
            Close();
            ThemePicked?.Invoke(theme);
        };
        _panel.Controls.Add(option);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _boldFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class ThemeOption : Control
    {
        private readonly Theme _theme;
        private readonly bool _isSelected;
        private readonly Font _regular;
        private readonly Font _bold;
        private bool _hovered;

        public ThemeOption(Theme theme, bool isSelected, Font regular, Font bold)
        {
            _theme = theme;
            _isSelected = isSelected;
            _regular = regular;
            _bold = bold;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            bool isCurrent = _isSelected;

            using (var back = new SolidBrush(_hovered ? ProfessionalColors.MenuItemSelected : SystemColors.Menu))
            {
                g.FillRectangle(back, ClientRectangle);
            }

            if (_hovered)
            {
                using var border = new Pen(ProfessionalColors.MenuItemBorder);
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            }

            var swatch = Themes.Swatch(_theme);
            g.DrawImage(swatch, 10, (Height - swatch.Height) / 2);

            var textBounds = new Rectangle(34, 0, Width - 34 - 24, Height);
            TextRenderer.DrawText(g, _theme.Name, isCurrent ? _bold : _regular, textBounds, SystemColors.MenuText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (isCurrent)
            {
                TextRenderer.DrawText(g, "✓", _bold, new Rectangle(Width - 24, 0, 20, Height), SystemColors.MenuText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
