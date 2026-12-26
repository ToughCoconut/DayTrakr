using System.Globalization;
using System.Text.Json;

namespace DayCounterWidget;

internal sealed record CalendarLogEntry(
    string Id,
    string Title,
    string Date,
    string Time,
    int DayCount,
    bool Done,
    string Source,
    string CounterId,
    string? CountCycleId = null);

static class CalendarLogStore
{
    private static readonly string FolderPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DayCounterWidget");
    private static readonly string FilePath = Path.Combine(FolderPath, "counter_logs.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };
    private static readonly Mutex FileMutex = new(false, @"Local\DayCounterWidget.CalendarLogs");

    public static bool HasCountedOnDate(string counterId, DateOnly date, string? countCycleId)
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }

        var logs = JsonSerializer.Deserialize<List<CalendarLogEntry>>(File.ReadAllText(FilePath), JsonOptions)
            ?? throw new JsonException("The calendar log file does not contain a JSON array.");
        var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return logs.Any(log => log.CounterId == counterId && log.Date == dateText &&
                               log.CountCycleId == countCycleId);
    }

    public static List<CalendarLogEntry> LoadAll()
    {
        if (!File.Exists(FilePath))
        {
            return new List<CalendarLogEntry>();
        }

        return JsonSerializer.Deserialize<List<CalendarLogEntry>>(File.ReadAllText(FilePath), JsonOptions)
            ?? throw new JsonException("The calendar log file does not contain a JSON array.");
    }

    public static void RecordCompletion(TaskRecord task, DateTime completedAt)
    {
        FileMutex.WaitOne();
        try
        {
            var logs = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<List<CalendarLogEntry>>(File.ReadAllText(FilePath), JsonOptions)
                    ?? throw new JsonException("The calendar log file does not contain a JSON array.")
                : new List<CalendarLogEntry>();

            var dateText = completedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (logs.Any(log => log.CounterId == task.Id && log.Date == dateText &&
                                log.CountCycleId == task.CountCycleId))
            {
                throw new InvalidOperationException("A calendar entry already exists for this counter and date.");
            }
            logs.Add(new CalendarLogEntry(
                Guid.NewGuid().ToString("N"),
                $"{task.Title} Done☑️",
                dateText,
                completedAt.ToString("HH:mm", CultureInfo.InvariantCulture),
                task.Days,
                true,
                "day_counter",
                task.Id,
                task.CountCycleId));

            SaveLogs(logs);
        }
        finally
        {
            FileMutex.ReleaseMutex();
        }
    }

    public static TaskRecord? DeleteCompletion(string entryId)
    {
        FileMutex.WaitOne();
        try
        {
            var logs = LoadAll();
            var entry = logs.FirstOrDefault(log => log.Id == entryId && log.Source == "day_counter")
                ?? throw new InvalidOperationException("This counter entry no longer exists.");
            var tasks = TaskStore.LoadStrict();
            var task = tasks.FirstOrDefault(candidate => candidate.Id == entry.CounterId);
            logs.Remove(entry);

            if (task == null)
            {
                SaveLogs(logs);
                return null;
            }

            int previousDays = task.Days;
            DateOnly? previousDate = task.LastCountDate;
            bool previouslyOpen = task.IsOpen;
            task.Days = Math.Max(0, task.Days - 1);
            if (entry.CountCycleId == task.CountCycleId &&
                task.LastCountDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) == entry.Date &&
                !logs.Any(log => log.CounterId == task.Id && log.Date == entry.Date &&
                                 log.CountCycleId == task.CountCycleId))
            {
                task.LastCountDate = null;
            }
            if (previousDays > 0 && task.Days == 0)
            {
                task.IsOpen = false;
            }

            TaskStore.SaveAllStrict(tasks);
            try
            {
                SaveLogs(logs);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                task.Days = previousDays;
                task.LastCountDate = previousDate;
                task.IsOpen = previouslyOpen;
                try
                {
                    TaskStore.SaveAllStrict(tasks);
                }
                catch (Exception rollbackError) when (rollbackError is IOException or UnauthorizedAccessException)
                {
                    throw new IOException("The calendar entry could not be deleted and the counter could not be restored.",
                        new AggregateException(ex, rollbackError));
                }
                throw;
            }
            return task;
        }
        finally
        {
            FileMutex.ReleaseMutex();
        }
    }

    private static void SaveLogs(List<CalendarLogEntry> logs)
    {
        Directory.CreateDirectory(FolderPath);
        var temporaryPath = Path.Combine(FolderPath, $"counter_logs.{Guid.NewGuid():N}.tmp");
        try
        {
            var json = JsonSerializer.Serialize(logs, JsonOptions);
            File.WriteAllText(temporaryPath, json);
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

}
