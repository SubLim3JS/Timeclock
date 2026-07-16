# SubLim3 Innovations Timekeeper

## Quick Administrator Guide

### First-time administrator setup

1. Start **SubLim3 Innovations Timekeeper**. The employee clock opens full screen.
2. Press **Esc** to switch to the administrator window.
3. Select **Manage Employees**.
4. On the first use, enter an administrator username and a password containing at least 10 characters.
5. Enter the password again and select **Create Administrator**.

Keep the administrator password secure. Employee PINs and administrator passwords are stored as secure hashes and cannot be displayed later.

### Add a new employee

1. Press **Esc** and select **Manage Employees**.
2. Sign in with the administrator username and password.
3. Complete the **Add New Employee** form:
   - Employee ID — a unique company identifier, such as `E001`
   - First and last name
   - Department and position
   - Hire date, if desired
   - Employee PIN — 4 to 12 numbers that no other employee uses
   - Optional notes
4. Select **Add Employee**.
5. Confirm that the employee appears in the employee list.
6. Close the administrator window and select **Return to Full Screen**.

### Edit an existing employee

1. Open **Manage Employees** and sign in.
2. Select the employee's row in the employee list.
3. Update the required fields in the form on the right.
4. Leave the PIN box blank to keep the existing PIN, or enter a new unique PIN to reset it.
5. Clear **Active employee** to prevent that employee from clocking in or out.
6. Select **Save Changes**.
7. Select **Cancel Edit** if you want to return to the new-employee form without saving.

Punch corrections and time-card calculations are planned for the next administrator milestone.

### Employee clock-in and clock-out

1. Enter the assigned PIN using the keyboard or on-screen keypad.
2. Select **Clock In / Out** or press **Enter**.
3. The screen confirms the employee name, action, and time.

The application automatically alternates between **IN** and **OUT** based on the employee's last punch.

### View time logs in Microsoft Excel

1. Press **Esc**.
2. Select **Open Timecard Logs**. This opens the `Desktop\Timecard` folder.
3. Open the Excel file for the required day. Files are named `timecard-MM-DD-YYYY.xlsx`.
4. Use Excel's filter controls to filter by employee, department, action, or date and time.
5. A matching plain-text file named `timecard-MM-DD-YYYY.txt` is available in the same folder for simple viewing, searching, or recovery.
6. Avoid editing or replacing the original daily files while employees are actively clocking in and out. Save analysis or formulas as a separate workbook.

Each row includes local time, UTC time, employee ID, employee code, employee name, department, position, IN/OUT action, and terminal name.

### Record locations and retention

- Convenient daily copies: `Desktop\Timecard`
- Historical daily copies: `%APPDATA%\SubLim3 Innovations\Timekeeper\History`
- Authoritative SQLite database: `%LOCALAPPDATA%\SubLim3 Innovations\Timekeeper\timekeeper.db`

Daily Excel and text files older than one year are removed automatically from both log locations. The SQLite database remains the authoritative record and is not removed by uninstalling the application.

For backup, close Timekeeper and copy the entire `%LOCALAPPDATA%\SubLim3 Innovations\Timekeeper` folder to a protected backup location.

### Re-enter full-screen clock mode

Select **Return to Full Screen** from the yellow administrator bar. The employee PIN screen fills the display again.
