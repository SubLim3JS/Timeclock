namespace TimeKeeper.Core;

public sealed class TimeClockService(
    ITimeKeeperRepository repository,
    IPunchLogWriter? punchLogWriter = null,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<ClockResult> PunchAsync(
        string pin,
        string terminalName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pin) || pin.Any(character => !char.IsAsciiDigit(character)))
        {
            return ClockResult.Invalid("Enter your numeric PIN.");
        }

        var employee = await repository.FindActiveEmployeeByPinAsync(pin, cancellationToken);
        if (employee is null)
        {
            return ClockResult.Invalid("PIN not recognized. Please try again.");
        }

        var latest = await repository.GetLatestPunchAsync(employee.Id, cancellationToken);
        var nextAction = latest?.Action == PunchAction.In ? PunchAction.Out : PunchAction.In;
        var now = _timeProvider.GetUtcNow();
        var punch = await repository.AddPunchAsync(
            employee.Id,
            now,
            nextAction,
            string.IsNullOrWhiteSpace(terminalName) ? Environment.MachineName : terminalName,
            cancellationToken);

        string? warning = null;
        if (punchLogWriter is not null)
        {
            try
            {
                await punchLogWriter.WriteAsync(employee, punch, cancellationToken);
            }
            catch (Exception)
            {
                warning = "The punch was saved, but one or more history files could not be updated.";
            }
        }

        var verb = nextAction == PunchAction.In ? "IN" : "OUT";
        return new ClockResult(true, $"Clocked {verb}", employee, punch, warning);
    }
}
