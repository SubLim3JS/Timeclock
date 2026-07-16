using TimeKeeper.Core;

namespace TimeKeeper.Core.Tests;

public sealed class TimeClockServiceTests
{
    [Fact]
    public async Task PunchAsync_AlternatesFromInToOut()
    {
        var repository = new FakeRepository();
        var service = new TimeClockService(repository);

        var first = await service.PunchAsync("4826", "FRONT-DESK");
        var second = await service.PunchAsync("4826", "FRONT-DESK");

        Assert.True(first.Success);
        Assert.Equal(PunchAction.In, first.Punch!.Action);
        Assert.True(second.Success);
        Assert.Equal(PunchAction.Out, second.Punch!.Action);
    }

    [Fact]
    public async Task PunchAsync_RejectsNonNumericPin()
    {
        var service = new TimeClockService(new FakeRepository());
        var result = await service.PunchAsync("48A6", "FRONT-DESK");

        Assert.False(result.Success);
        Assert.Null(result.Punch);
    }

    private sealed class FakeRepository : ITimeKeeperRepository
    {
        private readonly Employee _employee = new(1, "E001", "Taylor", "Morgan", "Operations", "Associate", true);
        private Punch? _latest;

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<Employee?> FindActiveEmployeeByPinAsync(string pin, CancellationToken cancellationToken = default) =>
            Task.FromResult<Employee?>(pin == "4826" ? _employee : null);

        public Task<Punch?> GetLatestPunchAsync(long employeeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_latest);

        public Task<Punch> AddPunchAsync(long employeeId, DateTimeOffset occurredAtUtc, PunchAction action,
            string terminalName, CancellationToken cancellationToken = default)
        {
            _latest = new Punch((_latest?.Id ?? 0) + 1, employeeId, occurredAtUtc, action, terminalName, null);
            return Task.FromResult(_latest);
        }
    }
}
