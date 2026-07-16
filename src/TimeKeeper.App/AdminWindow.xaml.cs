using System.Windows;
using System.Windows.Media;
using TimeKeeper.Core;

namespace TimeKeeper.App;

public partial class AdminWindow : Window
{
    private readonly IAdministrationRepository _repository;
    private bool _isInitialSetup;
    private AdministratorSession? _administrator;
    private Employee? _editingEmployee;

    public AdminWindow(IAdministrationRepository repository)
    {
        _repository = repository;
        InitializeComponent();
        Loaded += async (_, _) => await ConfigureAuthenticationAsync();
    }

    private async Task ConfigureAuthenticationAsync()
    {
        _isInitialSetup = await _repository.GetAdministratorCountAsync() == 0;
        if (_isInitialSetup)
        {
            AuthenticationTitle.Text = "First-time administrator setup";
            AuthenticationHelp.Text = "Create the protected administrator account used to manage employees. Use a password of at least 10 characters.";
            ConfirmPasswordLabel.Visibility = Visibility.Visible;
            ConfirmPasswordBox.Visibility = Visibility.Visible;
            AuthenticationButton.Content = "CREATE ADMINISTRATOR";
        }
        else
        {
            AuthenticationHelp.Text = "Enter your administrator credentials to manage employees.";
        }
        UsernameBox.Focus();
    }

    private async void AuthenticationButton_OnClick(object sender, RoutedEventArgs e)
    {
        AuthenticationButton.IsEnabled = false;
        AuthenticationError.Visibility = Visibility.Collapsed;
        try
        {
            if (_isInitialSetup)
            {
                if (PasswordBox.Password != ConfirmPasswordBox.Password)
                    throw new ArgumentException("The administrator passwords do not match.");
                _administrator = await _repository.CreateInitialAdministratorAsync(UsernameBox.Text, PasswordBox.Password);
            }
            else
            {
                _administrator = await _repository.AuthenticateAdministratorAsync(UsernameBox.Text, PasswordBox.Password);
                if (_administrator is null)
                    throw new UnauthorizedAccessException("The username or password was not recognized.");
            }

            PasswordBox.Clear();
            ConfirmPasswordBox.Clear();
            AuthenticationPanel.Visibility = Visibility.Collapsed;
            ManagementPanel.Visibility = Visibility.Visible;
            SignedInText.Text = $"Signed in as {_administrator.Username}";
            await RefreshEmployeesAsync();
            EmployeeCodeBox.Focus();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            AuthenticationError.Text = exception.Message;
            AuthenticationError.Visibility = Visibility.Visible;
        }
        finally
        {
            AuthenticationButton.IsEnabled = true;
        }
    }

    private async void AddEmployeeButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_administrator is null) return;
        AddEmployeeButton.IsEnabled = false;
        EmployeeStatusText.Visibility = Visibility.Collapsed;
        try
        {
            DateOnly? hireDate = HireDatePicker.SelectedDate is { } selected
                ? DateOnly.FromDateTime(selected)
                : null;
            Employee employee;
            var wasEditing = _editingEmployee is not null;
            if (_editingEmployee is null)
            {
                employee = await _repository.AddEmployeeAsync(
                    new NewEmployee(
                        EmployeeCodeBox.Text, FirstNameBox.Text, LastNameBox.Text,
                        DepartmentBox.Text, PositionBox.Text, hireDate, EmployeePinBox.Password, NotesBox.Text),
                    _administrator.Id);
            }
            else
            {
                employee = await _repository.UpdateEmployeeAsync(
                    new EmployeeUpdate(
                        _editingEmployee.Id, EmployeeCodeBox.Text, FirstNameBox.Text, LastNameBox.Text,
                        DepartmentBox.Text, PositionBox.Text, hireDate, ActiveCheckBox.IsChecked == true,
                        string.IsNullOrWhiteSpace(EmployeePinBox.Password) ? null : EmployeePinBox.Password,
                        NotesBox.Text),
                    _administrator.Id);
            }

            EmployeeStatusText.Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52));
            EmployeeStatusText.Text = wasEditing
                ? $"{employee.DisplayName} was updated successfully."
                : $"{employee.DisplayName} was added successfully.";
            EmployeeStatusText.Visibility = Visibility.Visible;
            ClearEmployeeForm();
            await RefreshEmployeesAsync();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            EmployeeStatusText.Foreground = new SolidColorBrush(Color.FromRgb(176, 35, 35));
            EmployeeStatusText.Text = exception.Message;
            EmployeeStatusText.Visibility = Visibility.Visible;
        }
        finally
        {
            AddEmployeeButton.IsEnabled = true;
        }
    }

    private async Task RefreshEmployeesAsync() => EmployeesGrid.ItemsSource = await _repository.GetEmployeesAsync();

    private void EmployeesGrid_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (EmployeesGrid.SelectedItem is not Employee employee)
            return;

        _editingEmployee = employee;
        EmployeeFormTitle.Text = $"Edit {employee.DisplayName}";
        EmployeeCodeBox.Text = employee.EmployeeCode;
        FirstNameBox.Text = employee.FirstName;
        LastNameBox.Text = employee.LastName;
        DepartmentBox.Text = employee.Department;
        PositionBox.Text = employee.Position;
        HireDatePicker.SelectedDate = employee.HireDate?.ToDateTime(TimeOnly.MinValue);
        ActiveCheckBox.IsChecked = employee.Active;
        EmployeePinBox.Clear();
        NotesBox.Text = employee.Notes ?? string.Empty;
        PinHelpText.Text = "Leave blank to keep the current PIN, or enter a new unique 4–12 digit PIN.";
        AddEmployeeButton.Content = "SAVE CHANGES";
        CancelEditButton.Visibility = Visibility.Visible;
        EmployeeStatusText.Visibility = Visibility.Collapsed;
    }

    private void CancelEditButton_OnClick(object sender, RoutedEventArgs e) => ClearEmployeeForm();

    private void ClearEmployeeForm()
    {
        _editingEmployee = null;
        EmployeesGrid.SelectedItem = null;
        EmployeeFormTitle.Text = "Add New Employee";
        EmployeeCodeBox.Clear();
        FirstNameBox.Clear();
        LastNameBox.Clear();
        DepartmentBox.Clear();
        PositionBox.Clear();
        HireDatePicker.SelectedDate = null;
        ActiveCheckBox.IsChecked = true;
        EmployeePinBox.Clear();
        NotesBox.Clear();
        PinHelpText.Text = "Use 4–12 numbers. Every employee must have a unique PIN.";
        AddEmployeeButton.Content = "ADD EMPLOYEE";
        CancelEditButton.Visibility = Visibility.Collapsed;
        EmployeeCodeBox.Focus();
    }
}
