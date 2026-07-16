namespace TimeKeeper.Core;

public sealed record Employee(
    long Id,
    string EmployeeCode,
    string FirstName,
    string LastName,
    string Department,
    string Position,
    bool Active,
    DateOnly? HireDate = null,
    string? Notes = null)
{
    public string DisplayName => $"{FirstName} {LastName}".Trim();
}
