# Still Calendar

Still Calendar is a local Windows desktop app for scheduling time blocks and tracking deadlines. It runs offline and saves changes automatically.

## Run on Windows

Extract the Windows ZIP to a writable folder, such as Documents, and open **Still Calendar.exe**. Keep **Still Calendar.exe.config** beside it. The app requires Windows 10 or 11 with .NET Framework 4.8 or later.

To update an existing copy, close the app and replace the executable and its configuration in the existing folder. Keep the existing `data` folder.

## Calendar

- Use **Month**, **Week**, **Day**, or **Planner** to view your schedule. Select a date heading in the calendar to open its day view.
- Choose **New block**, click an empty time, or drag over a time range. Blocks support dates, times, all-day scheduling, colors, and notes. An all-day block includes the selected end date.
- Enable **Repeat weekly** to repeat on the same weekday and local time. Set **Repeat end date** to the last date the series may start a block. Right-click a repeating block and select **Set repeat end date** to change the cutoff directly.
- The saved repeat end date appears in the block editor, in Planner, and when you hover over the block. The status bar confirms when you save or clear the date.
- In **Week** or **Day**, drag the top or bottom edge of a timed block to adjust its start or end in five-minute steps. Press **Esc** to cancel the drag. For a repeating block, choose whether the resize applies to the selected occurrence or regular occurrences in the series.
- Select a block to edit or delete it. For a repeating block, choose whether the change applies to one occurrence or the entire series.
- Resolved blocks stay on the calendar. Still calculates their status from their end time.

## Tasks

In **Tasks**, select **New task**, enter a name, and choose a due date. Select the task name to edit it, or use the checkbox to mark it complete.

The deadline is the end of the due date in your Windows time zone. Unfinished tasks remain on the list and show **Late** after the deadline. Completed tasks are removed after the due date has passed. Completing an already late task removes it immediately. Cleanup runs while the app is open and catches up at the next launch.

| Shortcut | Action |
| --- | --- |
| N | New block or task in the current view |
| T | Today |
| Left / Right | Previous or next calendar period |
| Esc | Close an editor |
| F1 | Help and shortcuts |

## Data and backups

Still saves data to `data\calendar.dat` beside the executable. Windows Data Protection encrypts the file for the current Windows account. The previous successful save is kept as `data\calendar.previous.dat`.

Use **Backup & restore** to export or restore a JSON backup. JSON exports contain calendar and task details in plain text. Use a JSON backup when moving to a different computer or Windows account. Restoring replaces the current calendar and tasks after confirmation.

An advanced launch option, `--data-dir "C:\path\to\folder"`, selects a separate data folder. The **Help & shortcuts** dialog shows the data file in use.

## Build and package

Building from source requires Windows, a .NET SDK, and the .NET Framework 4.8 Developer Pack. Source and native checks are in `desktop/`.

```powershell
& '.\Build Desktop.ps1' -Stage
& '.\desktop\StillCalendar.Tests.exe' --self-test --data-dir '.\desktop\build\test-data'
& '.\Package Release.ps1'
```

The release script builds and runs the checks, then writes Windows and source ZIPs and SHA-256 checksums to `release/`. Both ZIPs use explicit file lists so customer data, backups, and local diagnostic files stay out of the distribution.

## Contributing

For each feature or fix, run the relevant native checks, review the staged files, then commit and push the change to GitHub. Keep real calendars, backups, screenshots with personal data, credentials, and generated binaries out of Git. Use synthetic data in tests and examples.
