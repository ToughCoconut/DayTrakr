namespace DayCounterWidget;

public sealed record Theme(
    string Name,
    Color Background,
    Color Text,
    Color PlusBack,
    Color PlusText,
    Color ResetBack,
    Color ResetText,
    bool IsDark);

static class Themes
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DayCounterWidget",
        "theme.txt");

    private static readonly string CalendarThemePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DayCounterWidget",
        "calendar-theme.txt");

    private static readonly Dictionary<Theme, Bitmap> SwatchCache = new();

    public static IReadOnlyList<Theme> All { get; } = new[]
    {
        Make("Daymark", "#F4F5EF", "#20332B", "#28634F", "#FFFFFF", "#E4EFE8", "#28634F", isDark: false),
        Make("Lavender Mist", "#ECE7F7", "#4B3F72", "#B9AAE6", "#2E2550", "#F4C9DA", "#5A2D45", isDark: false),
        Make("Peach Sorbet", "#FCEBE1", "#8A4B3A", "#F5B49B", "#5A2E22", "#CBE4D3", "#2F5440", isDark: false),
        Make("Mint Cream", "#E3F4EA", "#2F5D4B", "#9FD9BD", "#1F4636", "#F6E3A6", "#5B4A1C", isDark: false),
        Make("Baby Blue", "#E3EEF9", "#2D4A6B", "#A9CBEA", "#1E3550", "#F5D0DC", "#6A3348", isDark: false),
        Make("Cotton Candy", "#FDE7F0", "#7A3A5C", "#F3AFCB", "#5A2041", "#BFE2F0", "#2D5466", isDark: false),
        Make("Butter & Sage", "#FBF4DA", "#5B5A2E", "#CFDAA8", "#3F4A1E", "#F1CCB3", "#6B3F2A", isDark: false),
        Make("Sea Glass", "#E2F4F2", "#2A5E5C", "#A6DCD7", "#1C4644", "#F7D6C4", "#6A3B24", isDark: false),

        Make("Midnight Lavender", "#2A2540", "#E3DAFB", "#B9AAE6", "#231C3D", "#F4C9DA", "#4A2338", isDark: true),
        Make("Cocoa Peach", "#3B2A26", "#FBE3D6", "#F5B49B", "#4A2418", "#CBE4D3", "#22402F", isDark: true),
        Make("Forest Mint", "#1F3A32", "#D8F2E4", "#9FD9BD", "#163328", "#F6E3A6", "#4A3A12", isDark: true),
        Make("Navy Sky", "#1E2A3E", "#DCE9F7", "#A9CBEA", "#18263A", "#F5D0DC", "#5A2A3C", isDark: true),
        Make("Charcoal Candy", "#26232B", "#F2E8F0", "#F3AFCB", "#3A1A2C", "#BFE2F0", "#1E3D4A", isDark: true),
        Make("Olive Butter", "#2F3324", "#F6EEC9", "#F1E3A0", "#3A3210", "#CFDAA8", "#323C18", isDark: true),
        Make("Plum Dusk", "#3A2433", "#F7D9E6", "#F3AFCB", "#3A1A2C", "#C9B8F0", "#2D2450", isDark: true),
        Make("Deep Teal", "#055254", "#F4E9BE", "#F4E9BE", "#055254", "#5FA09D", "#055254", isDark: true),
    };

    public static Theme Default => All.First(t => t.Name == "Daymark");

    public static Theme Find(string? name) => All.FirstOrDefault(t => t.Name == name) ?? Default;

    public static Theme LoadCalendarTheme() =>
        File.Exists(CalendarThemePath) ? Find(File.ReadAllText(CalendarThemePath).Trim()) : Default;

    public static void SaveCalendarTheme(Theme theme)
    {
        var folder = Path.GetDirectoryName(CalendarThemePath)!;
        Directory.CreateDirectory(folder);
        var temporaryPath = Path.Combine(folder, $"calendar-theme.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, theme.Name);
            File.Move(temporaryPath, CalendarThemePath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public static Color Blend(Color a, Color b, float amount) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * amount),
        (int)(a.G + (b.G - a.G) * amount),
        (int)(a.B + (b.B - a.B) * amount));

    public static Bitmap Swatch(Theme theme)
    {
        if (SwatchCache.TryGetValue(theme, out var cached))
        {
            return cached;
        }

        var bitmap = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bitmap))
        {
            using var bg = new SolidBrush(theme.Background);
            using var plus = new SolidBrush(theme.PlusBack);
            using var reset = new SolidBrush(theme.ResetBack);
            using var border = new Pen(theme.Text);
            g.FillRectangle(bg, 0, 0, 6, 16);
            g.FillRectangle(plus, 6, 0, 5, 16);
            g.FillRectangle(reset, 11, 0, 5, 16);
            g.DrawRectangle(border, 0, 0, 15, 15);
        }

        SwatchCache[theme] = bitmap;
        return bitmap;
    }

    private static Theme Make(string name, string bg, string text, string plusBack, string plusText, string resetBack, string resetText, bool isDark) =>
        new(name,
            ColorTranslator.FromHtml(bg),
            ColorTranslator.FromHtml(text),
            ColorTranslator.FromHtml(plusBack),
            ColorTranslator.FromHtml(plusText),
            ColorTranslator.FromHtml(resetBack),
            ColorTranslator.FromHtml(resetText),
            isDark);

    public static Theme LegacyAppTheme()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return Find(File.ReadAllText(FilePath).Trim());
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return Default;
    }
}
