using System.Text.Json;

namespace DayCounterWidget;

internal sealed class CalendarReminder
{
    public string Id { get; set; } = Guid.NewGuid().ToString("D");
    public string Title { get; set; } = "";
    public string Time { get; set; } = "09:00";
    public string Notes { get; set; } = "";
    public bool Done { get; set; }
    public bool Alerted { get; set; }
    public string Date { get; set; } = "";
}

internal static class CalendarReminderStore
{
    private static readonly string FolderPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DayCounterWidget");
    private static readonly string FilePath = Path.Combine(FolderPath, "reminders.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static List<CalendarReminder> Load()
    {
        if (File.Exists(FilePath))
        {
            return Deserialize(FilePath);
        }

        return new List<CalendarReminder>();
    }

    public static void Save(IReadOnlyCollection<CalendarReminder> reminders)
    {
        Directory.CreateDirectory(FolderPath);
        var temporaryPath = Path.Combine(FolderPath, $"reminders.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(reminders, JsonOptions));
            File.Move(temporaryPath, FilePath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static List<CalendarReminder> Deserialize(string path) =>
        JsonSerializer.Deserialize<List<CalendarReminder>>(File.ReadAllText(path), JsonOptions)
        ?? throw new JsonException("The reminder file does not contain a JSON list.");
}
