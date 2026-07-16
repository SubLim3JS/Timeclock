using Microsoft.Data.Sqlite;
using TimeKeeper.Core;
using TimeKeeper.Infrastructure;

namespace TimeKeeper.Core.Tests;

public sealed class SqliteRepositoryTests
{
    [Fact]
    public async Task Repository_InitializesAuthenticatesAndStoresPunch()
    {
        var directory = Path.Combine(Path.GetTempPath(), "TimeKeeperTests", Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(directory, "timekeeper.db");

        try
        {
            var repository = new SqliteTimeKeeperRepository(databasePath);
            await repository.InitializeAsync();

            var administrator = await repository.CreateInitialAdministratorAsync("admin", "LongTestPassword!");
            var authenticated = await repository.AuthenticateAdministratorAsync("ADMIN", "LongTestPassword!");
            Assert.Equal(administrator.Id, authenticated!.Id);

            await repository.AddEmployeeAsync(
                new NewEmployee("E001", "Taylor", "Morgan", "Operations", "Associate",
                    new DateOnly(2026, 1, 5), "4826", "Test employee"),
                administrator.Id);

            var duplicatePin = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                repository.AddEmployeeAsync(
                    new NewEmployee("E002", "Jordan", "Lee", "Operations", "Associate",
                        new DateOnly(2026, 2, 2), "4826", null),
                    administrator.Id));
            Assert.Contains("PIN is already assigned", duplicatePin.Message);

            var employee = await repository.FindActiveEmployeeByPinAsync("4826");
            Assert.NotNull(employee);
            Assert.Single(await repository.GetEmployeesAsync());

            var punch = await repository.AddPunchAsync(
                employee!.Id,
                DateTimeOffset.UtcNow,
                PunchAction.In,
                "TEST-TERMINAL");
            var latest = await repository.GetLatestPunchAsync(employee.Id);

            Assert.Equal(punch.Id, latest!.Id);
            Assert.Equal(PunchAction.In, latest.Action);
            Assert.Equal("TEST-TERMINAL", latest.TerminalName);

            var updated = await repository.UpdateEmployeeAsync(
                new EmployeeUpdate(employee.Id, "E001", "Taylor", "Morgan", "Field Operations", "Lead",
                    new DateOnly(2026, 1, 5), true, "7391", "Promoted"),
                administrator.Id);
            Assert.Equal("Field Operations", updated.Department);
            Assert.Null(await repository.FindActiveEmployeeByPinAsync("4826"));
            Assert.Equal(employee.Id, (await repository.FindActiveEmployeeByPinAsync("7391"))!.Id);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
