using System.Runtime.CompilerServices;

namespace DayCounterWidget;

public sealed partial class CalendarForm
{
    private sealed record DesignMetrics(
        Rectangle Bounds, Padding Padding, Padding Margin, Font? Font, float[] Rows, float[] Columns);

    private static readonly Size DesignWindowSize = new(1120, 760);
    private static readonly Size DesignClientSize = new(1104, 721);
    private static readonly Size DesignMinimumSize = new(720, 500);

    private readonly ConditionalWeakTable<Control, DesignMetrics> _designMetrics = new();
    private readonly Dictionary<(string Family, float Pixels, FontStyle Style), Font> _scaledFonts = new();
    private float _scale = 1;

    private int Z(int value) => (int)Math.Round(value * _scale);

    private Padding Z(Padding value) => new(Z(value.Left), Z(value.Top), Z(value.Right), Z(value.Bottom));

    private Size ForDpi(Size size, int dpi) => new(size.Width * dpi / 96, size.Height * dpi / 96);

    private float FittingScale()
    {
        float dpiScale = DeviceDpi / 96F;
        float zoom = Math.Min(ClientSize.Width / (DesignClientSize.Width * dpiScale),
            ClientSize.Height / (DesignClientSize.Height * dpiScale));
        // Whole 5% steps avoid rebuilding the layout for every pixel of a resize.
        zoom = MathF.Floor(zoom * 20 + 0.2F) / 20;
        return dpiScale * Math.Clamp(zoom, 0.6F, 2F);
    }

    private void CaptureDesign(Control control)
    {
        var inherited = control.Parent?.Font ?? DefaultFont;
        var table = control as TableLayoutPanel;
        _designMetrics.AddOrUpdate(control, new DesignMetrics(
            control.Bounds, control.Padding, control.Margin,
            control == this || !ReferenceEquals(control.Font, inherited) ? control.Font : null,
            table?.RowStyles.Cast<RowStyle>().Select(style => style.Height).ToArray() ?? [],
            table?.ColumnStyles.Cast<ColumnStyle>().Select(style => style.Width).ToArray() ?? []));
        foreach (Control child in control.Controls)
            CaptureDesign(child);
    }

    private void ApplyDesign(Control control)
    {
        if (!_designMetrics.TryGetValue(control, out var design)) return;
        if (design.Font is { } font) control.Font = ScaledFont(font);
        if (control != this)
        {
            control.Margin = Z(design.Margin);
            control.Padding = Z(design.Padding);
            control.Bounds = new Rectangle(Z(design.Bounds.X), Z(design.Bounds.Y),
                Z(design.Bounds.Width), Z(design.Bounds.Height));
        }
        if (control is TableLayoutPanel table)
        {
            for (var i = 0; i < design.Rows.Length; i++)
                if (table.RowStyles[i].SizeType == SizeType.Absolute)
                    table.RowStyles[i].Height = design.Rows[i] * _scale;
            for (var i = 0; i < design.Columns.Length; i++)
                if (table.ColumnStyles[i].SizeType == SizeType.Absolute)
                    table.ColumnStyles[i].Width = design.Columns[i] * _scale;
        }
        foreach (Control child in control.Controls)
            ApplyDesign(child);
        StretchChildren(control);
    }

    private Font ScaledFont(Font design)
    {
        var key = (design.FontFamily.Name, design.SizeInPoints * 96F / 72F * _scale, design.Style);
        if (!_scaledFonts.TryGetValue(key, out var font))
            _scaledFonts[key] = font = new Font(key.Item1, key.Item2, key.Item3, GraphicsUnit.Pixel);
        return font;
    }

    private static void StretchChildren(Control parent)
    {
        foreach (Control child in parent.Controls)
            if (child.Anchor.HasFlag(AnchorStyles.Left | AnchorStyles.Right))
                child.Width = parent.ClientSize.Width - child.Left;
    }

    private void RescaleLayout(bool force = false)
    {
        if (!_designMetrics.TryGetValue(this, out _) || WindowState == FormWindowState.Minimized) return;
        var scale = FittingScale();
        if (!force && Math.Abs(scale - _scale) < 0.001F) return;
        _scale = scale;
        SuspendLayout();
        ApplyDesign(this);
        ResumeLayout(true);
        RefreshCalendar();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        RescaleLayout();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        e.Cancel = true;
        base.OnDpiChanged(e);
        MinimumSize = ForDpi(DesignMinimumSize, e.DeviceDpiNew);
        Bounds = e.SuggestedRectangle;
        BeginInvoke(() => RescaleLayout(force: true));
    }
}
