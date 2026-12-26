namespace DayCounterWidget;

public sealed class TaskRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public int Days { get; set; }

    public DateOnly? LastCountDate { get; set; }

    public string? CountCycleId { get; set; }

    public bool IsOpen { get; set; } = true;

    public string? ThemeName { get; set; }
}
