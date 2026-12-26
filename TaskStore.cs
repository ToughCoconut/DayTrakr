using System.Linq;
using System.Text.Json;

namespace DayCounterWidget;

static class TaskStore
{
    private static readonly string FolderPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DayCounterWidget");

    private static readonly string FilePath = Path.Combine(FolderPath, "tasks.json");

    public static List<TaskRecord> Load()
    {
        try
        {
            return LoadStrict();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (JsonException) { }

        return new List<TaskRecord>();
    }

    internal static List<TaskRecord> LoadStrict()
    {
        if (!File.Exists(FilePath))
        {
            return new List<TaskRecord>();
        }

        return JsonSerializer.Deserialize<List<TaskRecord>>(File.ReadAllText(FilePath))
            ?? throw new JsonException("The counter file does not contain a JSON array.");
    }

    public static void SaveAll(List<TaskRecord> tasks)
    {
        try
        {
            SaveAllStrict(tasks);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static void SaveAllStrict(List<TaskRecord> tasks)
    {
        Directory.CreateDirectory(FolderPath);
        var json = JsonSerializer.Serialize(tasks, new JsonSerializerOptions { WriteIndented = true });
        var temporaryPath = Path.Combine(FolderPath, $"tasks.{Guid.NewGuid():N}.tmp");
        try
        {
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

    public static TaskRecord AddTask(string title, string? themeName = null)
    {
        var tasks = Load();
        var task = new TaskRecord
        {
            Title = title,
            ThemeName = Themes.Find(themeName).Name,
        };
        tasks.Add(task);
        SaveAll(tasks);
        return task;
    }

    public static void SetTitle(string id, string title)
    {
        var tasks = Load();
        var task = tasks.FirstOrDefault(t => t.Id == id);
        if (task != null)
        {
            task.Title = title;
            SaveAll(tasks);
        }
    }

    public static void SetTheme(string id, string themeName)
    {
        var tasks = Load();
        var task = tasks.FirstOrDefault(t => t.Id == id);
        if (task != null)
        {
            task.ThemeName = themeName;
            SaveAll(tasks);
        }
    }

    public static void SetThemeForAll(string themeName)
    {
        var tasks = Load();
        tasks.ForEach(t => t.ThemeName = themeName);
        SaveAll(tasks);
    }

    public static void AssignMissingThemes(string themeName)
    {
        var tasks = Load();
        bool changed = false;
        foreach (var task in tasks)
        {
            if (task.ThemeName == null || task.ThemeName == "Driftwood")
            {
                task.ThemeName = themeName;
                changed = true;
            }
        }

        if (changed)
        {
            SaveAll(tasks);
        }
    }

    public static string ResetCount(string id)
    {
        var tasks = LoadStrict();
        var task = tasks.FirstOrDefault(t => t.Id == id)
            ?? throw new InvalidOperationException("The counter could not be found.");
        var cycleId = Guid.NewGuid().ToString("N");
        task.Days = 0;
        task.LastCountDate = null;
        task.CountCycleId = cycleId;
        SaveAllStrict(tasks);
        return cycleId;
    }

    public static void UpdateCount(string id, int days, DateOnly lastCountDate)
    {
        var tasks = Load();
        var task = tasks.FirstOrDefault(t => t.Id == id);
        if (task != null)
        {
            task.Days = days;
            task.LastCountDate = lastCountDate;
            SaveAll(tasks);
        }
    }

    public static void SetOpen(string id, bool isOpen)
    {
        var tasks = Load();
        var task = tasks.FirstOrDefault(t => t.Id == id);
        if (task != null && task.IsOpen != isOpen)
        {
            task.IsOpen = isOpen;
            SaveAll(tasks);
        }
    }

    public static void RemoveTask(string id)
    {
        var tasks = Load();
        tasks.RemoveAll(t => t.Id == id);
        SaveAll(tasks);
    }
}
