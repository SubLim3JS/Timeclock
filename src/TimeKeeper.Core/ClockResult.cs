namespace TimeKeeper.Core;

public sealed record ClockResult(
    bool Success,
    string Message,
    Employee? Employee = null,
    Punch? Punch = null,
    string? Warning = null)
{
    public static ClockResult Invalid(string message) => new(false, message);
}
