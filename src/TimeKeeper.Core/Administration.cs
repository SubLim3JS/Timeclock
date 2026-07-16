namespace TimeKeeper.Core;

public sealed record AdministratorSession(long Id, string Username, string Role);

public sealed record NewEmployee(
    string EmployeeCode,
    string FirstName,
    string LastName,
    string Department,
    string Position,
    DateOnly? HireDate,
    string Pin,
    string? Notes);

public sealed record EmployeeUpdate(
    long Id,
    string EmployeeCode,
    string FirstName,
    string LastName,
    string Department,
    string Position,
    DateOnly? HireDate,
    bool Active,
    string? NewPin,
    string? Notes);

public interface IAdministrationRepository
{
    Task<int> GetAdministratorCountAsync(CancellationToken cancellationToken = default);
    Task<AdministratorSession> CreateInitialAdministratorAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default);
    Task<AdministratorSession?> AuthenticateAdministratorAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken cancellationToken = default);
    Task<Employee> AddEmployeeAsync(
        NewEmployee employee,
        long administratorId,
        CancellationToken cancellationToken = default);
    Task<Employee> UpdateEmployeeAsync(
        EmployeeUpdate employee,
        long administratorId,
        CancellationToken cancellationToken = default);
}
