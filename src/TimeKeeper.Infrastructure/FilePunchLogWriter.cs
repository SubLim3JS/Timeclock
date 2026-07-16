using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using TimeKeeper.Core;

namespace TimeKeeper.Infrastructure;

public sealed class FilePunchLogWriter : IPunchLogWriter
{
    private const string FilePrefix = "timecard-";
    private static readonly string[] Headers =
    [
        "Local Time", "UTC Time", "Employee ID", "Employee Code", "Employee Name",
        "Department", "Position", "Action", "Terminal"
    ];

    private readonly string[] _logDirectories;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public FilePunchLogWriter(IEnumerable<string> logDirectories, TimeProvider? timeProvider = null)
    {
        _logDirectories = logDirectories
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        _timeProvider = timeProvider ?? TimeProvider.System;

        if (_logDirectories.Length == 0)
            throw new ArgumentException("At least one log directory is required.", nameof(logDirectories));
    }

    public async Task WriteAsync(Employee employee, Punch punch, CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            var localTime = punch.OccurredAtUtc.ToLocalTime();
            var baseName = $"{FilePrefix}{localTime:MM-dd-yyyy}";
            var values = new[]
            {
                localTime.ToString("MM-dd-yyyy hh:mm:ss tt zzz", CultureInfo.InvariantCulture),
                punch.OccurredAtUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
                employee.Id.ToString(CultureInfo.InvariantCulture),
                employee.EmployeeCode,
                employee.DisplayName,
                employee.Department,
                employee.Position,
                punch.Action == PunchAction.In ? "IN" : "OUT",
                punch.TerminalName
            };

            var failures = new List<Exception>();
            foreach (var directory in _logDirectories)
            {
                Directory.CreateDirectory(directory);
                var textPath = Path.Combine(directory, $"{baseName}.txt");
                var excelPath = Path.Combine(directory, $"{baseName}.xlsx");

                try
                {
                    await AppendTextAsync(textPath, values, cancellationToken);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    failures.Add(exception);
                    continue;
                }

                try
                {
                    BuildExcelWorkbook(textPath, excelPath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    failures.Add(exception);
                }
            }

            if (failures.Count > 0)
                throw new AggregateException("One or more punch history files could not be updated.", failures);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task RemoveExpiredLogsAsync(CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            var cutoffDate = _timeProvider.GetLocalNow().Date.AddYears(-1);
            foreach (var directory in _logDirectories)
            {
                if (!Directory.Exists(directory))
                    continue;

                foreach (var extension in new[] { ".txt", ".xlsx", ".csv" })
                {
                    foreach (var filePath in Directory.EnumerateFiles(directory, $"{FilePrefix}*{extension}"))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var name = Path.GetFileNameWithoutExtension(filePath);
                        var dateText = name[FilePrefix.Length..];
                        var parsed = DateOnly.TryParseExact(dateText, "MM-dd-yyyy", CultureInfo.InvariantCulture,
                                         DateTimeStyles.None, out var fileDate)
                                     || DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                                         DateTimeStyles.None, out fileDate);
                        if (parsed && fileDate < DateOnly.FromDateTime(cutoffDate))
                        {
                            File.Delete(filePath);
                        }
                    }
                }
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static async Task AppendTextAsync(
        string textPath,
        IReadOnlyList<string> values,
        CancellationToken cancellationToken)
    {
        var needsHeader = !File.Exists(textPath) || new FileInfo(textPath).Length == 0;
        await using var stream = new FileStream(
            textPath, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, useAsync: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        if (needsHeader)
            await writer.WriteLineAsync(string.Join('\t', Headers).AsMemory(), cancellationToken);
        var safeValues = values.Select(SanitizeTextValue);
        await writer.WriteLineAsync(string.Join('\t', safeValues).AsMemory(), cancellationToken);
    }

    private static void BuildExcelWorkbook(string textPath, string excelPath)
    {
        var lines = File.ReadAllLines(textPath, Encoding.UTF8);
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Timecard");

        for (var rowIndex = 0; rowIndex < lines.Length; rowIndex++)
        {
            var cells = lines[rowIndex].Split('\t');
            for (var columnIndex = 0; columnIndex < Headers.Length; columnIndex++)
            {
                var value = columnIndex < cells.Length ? cells[columnIndex] : string.Empty;
                worksheet.Cell(rowIndex + 1, columnIndex + 1).Value = value;
            }
        }

        var header = worksheet.Range(1, 1, 1, Headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#14233C");
        worksheet.SheetView.FreezeRows(1);
        worksheet.RangeUsed()?.SetAutoFilter();
        worksheet.Columns().AdjustToContents(8, 42);
        worksheet.Column(1).Width = 25;
        worksheet.Column(2).Width = 30;

        var temporaryPath = $"{excelPath}.{Guid.NewGuid():N}.xlsx";
        try
        {
            workbook.SaveAs(temporaryPath);
            File.Move(temporaryPath, excelPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static string SanitizeTextValue(string value) =>
        value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
}
