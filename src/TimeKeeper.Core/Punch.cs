namespace TimeKeeper.Core;

public enum PunchAction
{
    In,
    Out
}

public sealed record Punch(
    long Id,
    long EmployeeId,
    DateTimeOffset OccurredAtUtc,
    PunchAction Action,
    string TerminalName,
    string? Notes);
