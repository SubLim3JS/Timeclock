using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TimeKeeper.Core;

namespace TimeKeeper.App;

public partial class MainWindow : Window
{
    private readonly TimeClockService _clockService;
    private readonly IAdministrationRepository _administrationRepository;
    private readonly string _desktopLogDirectory;
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    public MainWindow(
        TimeClockService clockService,
        IAdministrationRepository administrationRepository,
        string desktopLogDirectory)
    {
        _clockService = clockService;
        _administrationRepository = administrationRepository;
        _desktopLogDirectory = desktopLogDirectory;
        InitializeComponent();
        UpdateClock();
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();
        Loaded += (_, _) => PinBox.Focus();
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("h:mm:ss tt");
        DateText.Text = now.ToString("dddd, MM-dd-yyyy");
    }

    private void NumberButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Content: string digit } && PinBox.Password.Length < PinBox.MaxLength)
            PinBox.Password += digit;
        PinBox.Focus();
    }

    private void ClearButton_OnClick(object sender, RoutedEventArgs e)
    {
        PinBox.Clear();
        PinBox.Focus();
    }

    private void BackspaceButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (PinBox.Password.Length > 0)
            PinBox.Password = PinBox.Password[..^1];
        PinBox.Focus();
    }

    private async void SubmitButton_OnClick(object sender, RoutedEventArgs e) => await SubmitAsync();

    private async void PinBox_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return)
        {
            e.Handled = true;
            await SubmitAsync();
        }
    }

    private void Window_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && WindowState == WindowState.Maximized)
        {
            e.Handled = true;
            EnterAdministratorWindowMode();
        }
    }

    private void EnterAdministratorWindowMode()
    {
        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        Width = 1100;
        Height = 760;
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + Math.Max(0, (workArea.Width - Width) / 2);
        Top = workArea.Top + Math.Max(0, (workArea.Height - Height) / 2);
        AdminModeBar.Visibility = Visibility.Visible;
        PinBox.Focus();
    }

    private void FullScreenButton_OnClick(object sender, RoutedEventArgs e)
    {
        AdminModeBar.Visibility = Visibility.Collapsed;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        PinBox.Focus();
    }

    private void OpenLogsButton_OnClick(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_desktopLogDirectory);
        var startInfo = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
        startInfo.ArgumentList.Add(_desktopLogDirectory);
        Process.Start(startInfo);
    }

    private void ManageEmployeesButton_OnClick(object sender, RoutedEventArgs e)
    {
        var adminWindow = new AdminWindow(_administrationRepository) { Owner = this };
        adminWindow.ShowDialog();
        PinBox.Focus();
    }

    private void AdminGuideButton_OnClick(object sender, RoutedEventArgs e)
    {
        var guidePath = Path.Combine(AppContext.BaseDirectory, "SubLim3-Innovations-Timekeeper-Admin-Guide.pdf");
        if (File.Exists(guidePath))
            Process.Start(new ProcessStartInfo(guidePath) { UseShellExecute = true });
        else
            MessageBox.Show("The administrator guide could not be found.", "SubLim3 Innovations Timekeeper");
    }

    private async Task SubmitAsync()
    {
        if (!SubmitButton.IsEnabled) return;
        SubmitButton.IsEnabled = false;
        var pin = PinBox.Password;
        PinBox.Clear();

        try
        {
            var result = await _clockService.PunchAsync(pin, Environment.MachineName);
            if (result.Success && result.Employee is not null && result.Punch is not null)
            {
                StatusCard.Background = new SolidColorBrush(Color.FromRgb(224, 245, 233));
                StatusTitle.Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52));
                StatusTitle.Text = result.Message;
                StatusDetail.Text = $"{result.Employee.DisplayName} • {result.Punch.OccurredAtUtc.ToLocalTime():h:mm tt}";
                if (!string.IsNullOrWhiteSpace(result.Warning))
                    StatusDetail.Text += $"\n{result.Warning}";
            }
            else
            {
                ShowError(result.Message);
            }
        }
        catch (Exception)
        {
            ShowError("The punch could not be recorded. Please contact an administrator.");
        }
        finally
        {
            SubmitButton.IsEnabled = true;
            PinBox.Focus();
        }
    }

    private void ShowError(string message)
    {
        StatusCard.Background = new SolidColorBrush(Color.FromRgb(254, 235, 235));
        StatusTitle.Foreground = new SolidColorBrush(Color.FromRgb(176, 35, 35));
        StatusTitle.Text = "Not recorded";
        StatusDetail.Text = message;
    }
}
