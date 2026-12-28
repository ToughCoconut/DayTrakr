# DayTrakr

A Windows desktop app for tracking daily counters alongside a calendar and reminders. Counters open as floating widgets, while the calendar shows reminders and completed counter entries.

## Features

- Create, rename, reset, and reopen counters.
- Increment each counter once per day. Resetting a counter starts a new counting cycle without deleting previous calendar entries.
- Add, edit, complete, and delete reminders in the calendar.
- Double-click a day to view its reminders on a horizontal timeline, with details and actions for the selected reminder.
- Delete individual counter entries from the calendar; this reduces the associated counter by one.
- Choose a calendar theme. New counters inherit it and can be themed independently afterward.
- On Windows 11, the calendar title bar matches the selected theme unless Windows high contrast is enabled.
- The calendar zooms its contents to fit as you resize, snap, or maximize the window.
- Keep the app available in the Windows system tray.

## Requirements

- Windows
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build and run from source

## Run from source

Open a terminal in the project folder and run:

```powershell
dotnet run --project DayTrakr.csproj
```

To build without running:

```powershell
dotnet build DayTrakr.csproj
```

The build produces `DayTrakr.exe`.

## Getting started

1. Select a date in the calendar and choose **Add reminder** to create a reminder. Enter the time in 24-hour `HH:MM` format.
2. Enter a name in the **DAYTRAKR** panel and select **Create counter**. Use **+** on the widget to add a day.
3. Use **Theme** at the top of the calendar to change its colors. A widget's own **Theme** control changes only that counter.
4. Close a counter widget to hide it; reopen it from the calendar or system tray.

Keep the calendar window open to receive reminder alerts. To exit the app completely, right-click its system tray icon and choose **Exit**.

## Local data

Counters, calendar entries, reminders, and the calendar theme are stored on your device in:

```text
%APPDATA%\DayTrakr
```

The app does not synchronize this data between devices. Back up this folder if you want to preserve your data when moving to another computer.
