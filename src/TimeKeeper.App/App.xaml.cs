using System.IO;
using System.Windows;
using TimeKeeper.Core;
using TimeKeeper.Infrastructure;

namespace TimeKeeper.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var dataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SubLim3 Innovations",
                "Timekeeper");
            var repository = new SqliteTimeKeeperRepository(Path.Combine(dataDirectory, "timekeeper.db"));
            await repository.InitializeAsync();

            var desktopLogDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "Timecard");
            var historicalLogDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SubLim3 Innovations",
                "Timekeeper",
                "History");
            var logWriter = new FilePunchLogWriter([desktopLogDirectory, historicalLogDirectory]);
            await logWriter.RemoveExpiredLogsAsync();

            var window = new MainWindow(new TimeClockService(repository, logWriter), repository, desktopLogDirectory);
            MainWindow = window;
            window.Show();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"TimeKeeper could not start.\n\n{exception.Message}",
                "SubLim3 Innovations Timekeeper",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
