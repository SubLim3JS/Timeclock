using System.Globalization;
using Microsoft.Data.Sqlite;
using TimeKeeper.Core;

namespace TimeKeeper.Infrastructure;

public sealed class SqliteTimeKeeperRepository(string databasePath) : ITimeKeeperRepository, IAdministrationRepository
{
    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Cache = SqliteCacheMode.Shared
    }.ToString();

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = Schema;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<Employee?> FindActiveEmployeeByPinAsync(
        string pin,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, employee_code, first_name, last_name, department, position, active, pin_hash
            FROM employees
            WHERE active = 1
            ORDER BY id;
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (!PinHasher.Verify(pin, reader.GetString(7)))
            {
                continue;
            }

            return new Employee(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetInt64(6) == 1);
        }

        return null;
    }

    public async Task<Punch?> GetLatestPunchAsync(
        long employeeId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, employee_id, occurred_at_utc, action, terminal_name, notes
            FROM punches
            WHERE employee_id = $employeeId
            ORDER BY occurred_at_utc DESC, id DESC
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$employeeId", employeeId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadPunch(reader) : null;
    }

    public async Task<Punch> AddPunchAsync(
        long employeeId,
        DateTimeOffset occurredAtUtc,
        PunchAction action,
        string terminalName,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            INSERT INTO punches (employee_id, occurred_at_utc, action, terminal_name)
            VALUES ($employeeId, $occurredAtUtc, $action, $terminalName);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$employeeId", employeeId);
        command.Parameters.AddWithValue("$occurredAtUtc", occurredAtUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$action", action == PunchAction.In ? "IN" : "OUT");
        command.Parameters.AddWithValue("$terminalName", terminalName);

        var id = (long)(await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("The punch could not be saved."));
        await transaction.CommitAsync(cancellationToken);
        return new Punch(id, employeeId, occurredAtUtc, action, terminalName, null);
    }

    public async Task<int> GetAdministratorCountAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM administrators WHERE active = 1;";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    public async Task<AdministratorSession> CreateInitialAdministratorAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        username = username.Trim();
        if (username.Length < 3)
            throw new ArgumentException("Administrator username must be at least 3 characters.", nameof(username));
        if (password.Length < 10)
            throw new ArgumentException("Administrator password must be at least 10 characters.", nameof(password));

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var countCommand = connection.CreateCommand();
        countCommand.Transaction = (SqliteTransaction)transaction;
        countCommand.CommandText = "SELECT COUNT(*) FROM administrators;";
        if (Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0)
            throw new InvalidOperationException("The initial administrator has already been created.");

        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            INSERT INTO administrators(username, password_hash, role)
            VALUES ($username, $passwordHash, 'Administrator');
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$username", username);
        command.Parameters.AddWithValue("$passwordHash", PinHasher.Hash(password));
        var id = (long)(await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("Administrator setup failed."));
        await transaction.CommitAsync(cancellationToken);
        return new AdministratorSession(id, username, "Administrator");
    }

    public async Task<AdministratorSession?> AuthenticateAdministratorAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, username, password_hash, role
            FROM administrators
            WHERE username = $username COLLATE NOCASE AND active = 1;
            """;
        command.Parameters.AddWithValue("$username", username.Trim());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || !PinHasher.Verify(password, reader.GetString(2)))
            return null;
        return new AdministratorSession(reader.GetInt64(0), reader.GetString(1), reader.GetString(3));
    }

    public async Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken cancellationToken = default)
    {
        var employees = new List<Employee>();
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, employee_code, first_name, last_name, department, position, active, hire_date, notes
            FROM employees
            ORDER BY last_name, first_name, employee_code;
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            employees.Add(new Employee(
                reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                reader.GetString(4), reader.GetString(5), reader.GetInt64(6) == 1,
                reader.IsDBNull(7) ? null : DateOnly.ParseExact(reader.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(8) ? null : reader.GetString(8)));
        }
        return employees;
    }

    public async Task<Employee> AddEmployeeAsync(
        NewEmployee employee,
        long administratorId,
        CancellationToken cancellationToken = default)
    {
        var code = employee.EmployeeCode.Trim();
        var firstName = employee.FirstName.Trim();
        var lastName = employee.LastName.Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
            throw new ArgumentException("Employee ID, first name, and last name are required.");
        if (employee.Pin.Length is < 4 or > 12 || employee.Pin.Any(character => !char.IsAsciiDigit(character)))
            throw new ArgumentException("Employee PIN must contain 4 to 12 numbers.");

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using (var codeCommand = connection.CreateCommand())
        {
            codeCommand.CommandText = "SELECT COUNT(*) FROM employees WHERE employee_code = $code COLLATE NOCASE;";
            codeCommand.Parameters.AddWithValue("$code", code);
            if (Convert.ToInt32(await codeCommand.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0)
                throw new InvalidOperationException("That Employee ID is already in use.");
        }
        await using (var pinCommand = connection.CreateCommand())
        {
            pinCommand.CommandText = "SELECT pin_hash FROM employees;";
            await using var reader = await pinCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (PinHasher.Verify(employee.Pin, reader.GetString(0)))
                    throw new InvalidOperationException("That PIN is already assigned to another employee.");
            }
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            INSERT INTO employees
                (employee_code, first_name, last_name, department, position, hire_date, pin_hash, notes)
            VALUES
                ($code, $firstName, $lastName, $department, $position, $hireDate, $pinHash, $notes);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue("$firstName", firstName);
        command.Parameters.AddWithValue("$lastName", lastName);
        command.Parameters.AddWithValue("$department", employee.Department.Trim());
        command.Parameters.AddWithValue("$position", employee.Position.Trim());
        command.Parameters.AddWithValue("$hireDate", employee.HireDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$pinHash", PinHasher.Hash(employee.Pin));
        command.Parameters.AddWithValue("$notes", string.IsNullOrWhiteSpace(employee.Notes) ? DBNull.Value : employee.Notes.Trim());
        var id = (long)(await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("The employee could not be saved."));

        await using var auditCommand = connection.CreateCommand();
        auditCommand.Transaction = (SqliteTransaction)transaction;
        auditCommand.CommandText = """
            INSERT INTO audit_log(administrator_id, event_type, entity_type, entity_id, details)
            VALUES ($administratorId, 'CREATE', 'Employee', $employeeId, $details);
            """;
        auditCommand.Parameters.AddWithValue("$administratorId", administratorId);
        auditCommand.Parameters.AddWithValue("$employeeId", id);
        auditCommand.Parameters.AddWithValue("$details", $"Created employee {code}: {firstName} {lastName}");
        await auditCommand.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new Employee(id, code, firstName, lastName, employee.Department.Trim(), employee.Position.Trim(), true);
    }

    public async Task<Employee> UpdateEmployeeAsync(
        EmployeeUpdate employee,
        long administratorId,
        CancellationToken cancellationToken = default)
    {
        var code = employee.EmployeeCode.Trim();
        var firstName = employee.FirstName.Trim();
        var lastName = employee.LastName.Trim();
        if (employee.Id <= 0)
            throw new ArgumentException("Select a valid employee to edit.");
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
            throw new ArgumentException("Employee ID, first name, and last name are required.");
        if (!string.IsNullOrWhiteSpace(employee.NewPin) &&
            (employee.NewPin.Length is < 4 or > 12 || employee.NewPin.Any(character => !char.IsAsciiDigit(character))))
            throw new ArgumentException("A new employee PIN must contain 4 to 12 numbers.");

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using (var codeCommand = connection.CreateCommand())
        {
            codeCommand.CommandText = """
                SELECT COUNT(*) FROM employees
                WHERE employee_code = $code COLLATE NOCASE AND id <> $employeeId;
                """;
            codeCommand.Parameters.AddWithValue("$code", code);
            codeCommand.Parameters.AddWithValue("$employeeId", employee.Id);
            if (Convert.ToInt32(await codeCommand.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0)
                throw new InvalidOperationException("That Employee ID is already in use.");
        }
        if (!string.IsNullOrWhiteSpace(employee.NewPin))
        {
            await using var pinCommand = connection.CreateCommand();
            pinCommand.CommandText = "SELECT id, pin_hash FROM employees WHERE id <> $employeeId;";
            pinCommand.Parameters.AddWithValue("$employeeId", employee.Id);
            await using var reader = await pinCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (PinHasher.Verify(employee.NewPin, reader.GetString(1)))
                    throw new InvalidOperationException("That PIN is already assigned to another employee.");
            }
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = string.IsNullOrWhiteSpace(employee.NewPin)
            ? """
                UPDATE employees SET
                    employee_code = $code,
                    first_name = $firstName,
                    last_name = $lastName,
                    department = $department,
                    position = $position,
                    hire_date = $hireDate,
                    active = $active,
                    notes = $notes,
                    updated_at_utc = strftime('%Y-%m-%dT%H:%M:%fZ', 'now')
                WHERE id = $employeeId;
                """
            : """
                UPDATE employees SET
                    employee_code = $code,
                    first_name = $firstName,
                    last_name = $lastName,
                    department = $department,
                    position = $position,
                    hire_date = $hireDate,
                    active = $active,
                    pin_hash = $pinHash,
                    notes = $notes,
                    updated_at_utc = strftime('%Y-%m-%dT%H:%M:%fZ', 'now')
                WHERE id = $employeeId;
                """;
        command.Parameters.AddWithValue("$employeeId", employee.Id);
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue("$firstName", firstName);
        command.Parameters.AddWithValue("$lastName", lastName);
        command.Parameters.AddWithValue("$department", employee.Department.Trim());
        command.Parameters.AddWithValue("$position", employee.Position.Trim());
        command.Parameters.AddWithValue("$hireDate", employee.HireDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$active", employee.Active ? 1 : 0);
        command.Parameters.AddWithValue("$notes", string.IsNullOrWhiteSpace(employee.Notes) ? DBNull.Value : employee.Notes.Trim());
        if (!string.IsNullOrWhiteSpace(employee.NewPin))
            command.Parameters.AddWithValue("$pinHash", PinHasher.Hash(employee.NewPin));
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException("The selected employee no longer exists.");

        await using var auditCommand = connection.CreateCommand();
        auditCommand.Transaction = (SqliteTransaction)transaction;
        auditCommand.CommandText = """
            INSERT INTO audit_log(administrator_id, event_type, entity_type, entity_id, details)
            VALUES ($administratorId, 'UPDATE', 'Employee', $employeeId, $details);
            """;
        auditCommand.Parameters.AddWithValue("$administratorId", administratorId);
        auditCommand.Parameters.AddWithValue("$employeeId", employee.Id);
        auditCommand.Parameters.AddWithValue("$details", $"Updated employee {code}: {firstName} {lastName}");
        await auditCommand.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new Employee(employee.Id, code, firstName, lastName, employee.Department.Trim(), employee.Position.Trim(),
            employee.Active, employee.HireDate, string.IsNullOrWhiteSpace(employee.Notes) ? null : employee.Notes.Trim());
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        await command.ExecuteNonQueryAsync(cancellationToken);
        return connection;
    }

    private static Punch ReadPunch(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetInt64(1),
        DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
        reader.GetString(3) == "IN" ? PunchAction.In : PunchAction.Out,
        reader.GetString(4),
        reader.IsDBNull(5) ? null : reader.GetString(5));

    private const string Schema = """
        PRAGMA journal_mode = WAL;
        PRAGMA foreign_keys = ON;

        CREATE TABLE IF NOT EXISTS employees (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            employee_code TEXT NOT NULL UNIQUE,
            first_name TEXT NOT NULL,
            last_name TEXT NOT NULL,
            department TEXT NOT NULL DEFAULT '',
            position TEXT NOT NULL DEFAULT '',
            hire_date TEXT,
            active INTEGER NOT NULL DEFAULT 1 CHECK (active IN (0, 1)),
            pin_hash TEXT NOT NULL,
            notes TEXT,
            created_at_utc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
            updated_at_utc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        );

        CREATE TABLE IF NOT EXISTS punches (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            employee_id INTEGER NOT NULL,
            occurred_at_utc TEXT NOT NULL,
            action TEXT NOT NULL CHECK (action IN ('IN', 'OUT')),
            terminal_name TEXT NOT NULL,
            notes TEXT,
            created_by_admin_id INTEGER,
            created_at_utc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
            FOREIGN KEY (employee_id) REFERENCES employees(id),
            FOREIGN KEY (created_by_admin_id) REFERENCES administrators(id)
        );

        CREATE INDEX IF NOT EXISTS ix_punches_employee_time
            ON punches(employee_id, occurred_at_utc DESC);

        CREATE TABLE IF NOT EXISTS administrators (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            username TEXT NOT NULL UNIQUE COLLATE NOCASE,
            password_hash TEXT NOT NULL,
            role TEXT NOT NULL DEFAULT 'Administrator',
            active INTEGER NOT NULL DEFAULT 1 CHECK (active IN (0, 1)),
            created_at_utc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        );

        CREATE TABLE IF NOT EXISTS settings (
            key TEXT PRIMARY KEY,
            value TEXT NOT NULL,
            updated_at_utc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        );

        CREATE TABLE IF NOT EXISTS audit_log (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            administrator_id INTEGER,
            event_type TEXT NOT NULL,
            entity_type TEXT NOT NULL,
            entity_id INTEGER,
            details TEXT NOT NULL,
            occurred_at_utc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
            FOREIGN KEY (administrator_id) REFERENCES administrators(id)
        );

        INSERT OR IGNORE INTO settings(key, value) VALUES
            ('company_name', 'TimeKeeper'),
            ('work_week_start_day', 'Monday'),
            ('overtime_threshold_hours', '40'),
            ('pin_length', '4');
        """;
}
