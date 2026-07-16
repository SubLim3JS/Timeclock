namespace TimeKeeper.Core;

public interface IPunchLogWriter
{
    Task WriteAsync(Employee employee, Punch punch, CancellationToken cancellationToken = default);
    Task RemoveExpiredLogsAsync(CancellationToken cancellationToken = default);
}
