namespace TimeKeeper.Core;

public interface ITimeKeeperRepository
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<Employee?> FindActiveEmployeeByPinAsync(string pin, CancellationToken cancellationToken = default);
    Task<Punch?> GetLatestPunchAsync(long employeeId, CancellationToken cancellationToken = default);
    Task<Punch> AddPunchAsync(
        long employeeId,
        DateTimeOffset occurredAtUtc,
        PunchAction action,
        string terminalName,
        CancellationToken cancellationToken = default);
}
