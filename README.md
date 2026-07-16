# SubLim3 Innovations Timekeeper

SubLim3 Innovations Timekeeper is a standalone Windows 11 employee time clock based on the supplied project brief. It uses C#, .NET 8, WPF, and a local SQLite database. No cloud service is required.

## Implemented foundation

- Employee PIN entry by keyboard or on-screen keypad
- Full-screen kiosk mode, with `Esc` switching to an administrator-friendly window
- Protected first-run administrator setup and subsequent administrator sign-in
- Administrator employee list, new-employee creation, and existing-employee editing
- Optional PIN reset plus active/inactive employee control with audit logging
- PBKDF2-SHA256 PIN hashing with a unique random salt
- Automatic clock IN / clock OUT selection
- UTC punch storage with local-time display
- SQLite schema for employees, punches, administrators, settings, and audit events
- WAL mode, foreign keys, and indexes for safe local operation
- Core tests for PIN verification and punch alternation
- Daily Excel (`.xlsx`) and text (`.txt`) punch logs mirrored to `Desktop\Timecard` and `%AppData%\SubLim3 Innovations\Timekeeper\History`
- Automatic retention cleanup for history files older than one year

## Current milestone

The clock screen, punch engine, first-run administrator setup, and employee-management workflow are working. The database is created on first launch at `%LOCALAPPDATA%\SubLim3 Innovations\Timekeeper\timekeeper.db`. SQLite remains the authoritative record; the daily Excel and text copies provide convenient access and historical redundancy.

Press `Esc`, then select **Manage Employees** to create the initial administrator account or sign in and add employees.

## Build

Install the .NET 8 SDK, then run from PowerShell:

```powershell
.\build.ps1
```

The app executable is produced under `src\TimeKeeper.App\bin\Release\net8.0-windows\`.

To launch the current build from PowerShell:

```powershell
.\run.ps1
```

## Test installer

`SubLim3-Innovations-Timekeeper-Setup-0.1.0-x64.exe` is a self-contained per-user Windows x64 installer. It does not require administrator rights or a separate .NET installation. It creates Desktop and Start Menu shortcuts and can be removed from Windows Installed Apps.

Uninstall removes the program files but intentionally preserves the SQLite database and the two history-log locations.

To build the installer, install NSIS 3.12 with `makensis.exe` available on `PATH`, then run:

```powershell
dotnet publish .\src\TimeKeeper.App\TimeKeeper.App.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
.\installer\build-installer.ps1
```

The generated installer is written to `artifacts\` and is intentionally excluded from source control.

## Next milestones

1. Punch review and append-only corrections with audit history
2. Daily and weekly time calculations
3. Excel workbook reports and automated backups
4. Production code signing and release packaging
