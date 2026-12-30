# DayTrakr

A Windows desktop app for tracking daily counters alongside a calendar and reminders. Each counter is a small floating widget; the calendar shows your reminders and the days you counted.

## Features

**Counters**

- Create, rename, reset, and reopen counters. Names can be up to 60 characters.
- Count each counter once per day. After you do, **+** shows **✓** until tomorrow.
- See a message at milestones such as one week, 30 days, 100 days, and one year.
- Drag a widget to move it, or drag its edges to resize it.

**Calendar and reminders**

- Add, edit, and delete reminders with optional notes.
- Double-click a day to see its reminders on a horizontal timeline, where you can also mark them done or not done.
- Get a pop-up when a reminder is due.
- See a calendar entry for every day you count.
- Use the left and right arrow keys to change month.

**Appearance and tray**

- Choose from 8 light and 8 dark themes. The calendar and each counter can be themed separately.
- The calendar scales its contents as you resize, snap, or maximize the window.
- On Windows 11, the calendar title bar matches the theme unless high contrast is on.
- The tray icon shows how many counters you have.

## Requirements

- Windows
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build from source

## Run from source

From the project folder:

```powershell
dotnet run --project DayTrakr.csproj
```

To build without running:

```powershell
dotnet build DayTrakr.csproj
```

The debug build is written to `bin\Debug\net10.0-windows\DayTrakr.exe`.

Only one copy of the app runs at a time. If it is already in the tray, starting it again does nothing, so exit it before running a new build.

## Publish a standalone executable

To make a single `.exe` for 64-bit Windows that does not need .NET installed:

```powershell
dotnet publish DayTrakr.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The output is in `bin\Release\net10.0-windows\win-x64\publish\`. For distribution, name a copy `DayTrakr-{Version}.exe`, using the `Version` in `DayTrakr.csproj`.

## Using DayTrakr

### Counters

1. In the **DAYTRAKR** panel of the calendar, enter a name and select **Create counter**.
2. Select **+** on the widget once a day.

| Action | What it does |
| --- | --- |
| **✎** | Renames the counter. Press Enter to save or Esc to cancel. |
| **✕** | Hides the widget. The counter is kept, and you can reopen it from the calendar or tray. |
| **↻** | Resets the count to 0. Past calendar entries are kept, and you can count again the same day. |
| **End task** | Permanently deletes the counter. Its past calendar entries remain. |
| **Theme** | Changes the colors of this counter only. |

To undo a count, delete its entry from the calendar. This lowers the counter by one, and a counter that reaches zero is hidden.

### Reminders

1. Select a date and choose **Add reminder**.
2. Enter a title and a time in 24-hour `HH:MM` format.

Alerts only appear while the calendar window is open. Reminders that came due while it was closed appear after you open it again.

### System tray

Right-click the tray icon to open the calendar, show all counters, add a counter, set one theme for all counters, or exit. Double-click it to show all counters.

Closing the windows does not quit the app. To quit, choose **Exit** from the tray menu.

## Your data

Everything is stored on your device in `%APPDATA%\DayTrakr`:

| File | Contents |
| --- | --- |
| `tasks.json` | Counters |
| `counter_logs.json` | Calendar entries for counted days |
| `reminders.json` | Reminders |
| `calendar-theme.txt` | Calendar theme |

Nothing is synced between devices. To back up or move your data, exit the app and copy this folder.

## Project layout

| File | Responsibility |
| --- | --- |
| `Program.cs` | Entry point and single-instance check |
| `TaskAppContext.cs` | Tray icon and window management |
| `Form1.cs` | Counter widget |
| `CalendarForm*.cs` | Calendar, day timeline, and window scaling |
| `InputDialog.cs` | New-counter dialog |
| `*Store.cs` | Reading and writing the data files |
| `Themes.cs`, `ThemePicker.cs` | Theme definitions and picker |
| `Milestones.cs` | Milestone messages |

The namespace is still `DayCounterWidget`, the app's earlier name.
