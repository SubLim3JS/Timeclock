using ClosedXML.Excel;
using TimeKeeper.Core;
using TimeKeeper.Infrastructure;

namespace TimeKeeper.Core.Tests;

public sealed class FilePunchLogWriterTests
{
    [Fact]
    public async Task Writer_CreatesMatchingLogsAndRemovesFilesOlderThanOneYear()
    {
        var root = Path.Combine(Path.GetTempPath(), "TimeKeeperLogTests", Guid.NewGuid().ToString("N"));
        var desktop = Path.Combine(root, "Desktop", "Timecard");
        var history = Path.Combine(root, "AppData", "TimeKeeper", "History");
        var now = new DateTimeOffset(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

        try
        {
            var writer = new FilePunchLogWriter([desktop, history], new FixedTimeProvider(now));
            var employee = new Employee(1, "E001", "Taylor", "Morgan", "Operations", "Associate", true);
            var punch = new Punch(1, 1, now, PunchAction.In, "FRONT-DESK", null);

            await writer.WriteAsync(employee, punch);

            var baseName = $"timecard-{now.ToLocalTime():MM-dd-yyyy}";
            var desktopText = Path.Combine(desktop, $"{baseName}.txt");
            var historyText = Path.Combine(history, $"{baseName}.txt");
            var desktopExcel = Path.Combine(desktop, $"{baseName}.xlsx");
            var historyExcel = Path.Combine(history, $"{baseName}.xlsx");
            Assert.True(File.Exists(desktopText));
            Assert.True(File.Exists(historyText));
            Assert.True(File.Exists(desktopExcel));
            Assert.True(File.Exists(historyExcel));
            Assert.Equal(await File.ReadAllTextAsync(desktopText), await File.ReadAllTextAsync(historyText));
            Assert.Contains("Taylor Morgan", await File.ReadAllTextAsync(desktopText));
            using (var workbook = new XLWorkbook(desktopExcel))
            {
                var sheet = workbook.Worksheet("Timecard");
                Assert.Equal("Employee Name", sheet.Cell(1, 5).GetString());
                Assert.Equal("Taylor Morgan", sheet.Cell(2, 5).GetString());
                Assert.Equal("IN", sheet.Cell(2, 8).GetString());
            }

            var oldDesktopText = Path.Combine(desktop, "timecard-07-14-2025.txt");
            var oldDesktopExcel = Path.Combine(desktop, "timecard-07-14-2025.xlsx");
            var retainedHistoryText = Path.Combine(history, "timecard-07-15-2025.txt");
            await File.WriteAllTextAsync(oldDesktopText, "old");
            await File.WriteAllTextAsync(oldDesktopExcel, "old");
            await File.WriteAllTextAsync(retainedHistoryText, "retained");

            await writer.RemoveExpiredLogsAsync();

            Assert.False(File.Exists(oldDesktopText));
            Assert.False(File.Exists(oldDesktopExcel));
            Assert.True(File.Exists(retainedHistoryText));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
