using System.Windows;
using System.Windows.Threading;

namespace GitUpdateManager
{
  /// <summary>
  /// Logique d'interaction pour App.xaml
  /// </summary>
  public partial class App: Application
  {
    protected override async void OnStartup(StartupEventArgs e)
    {
      base.OnStartup(e);

      WaitingWindow startupWindow =
        new WaitingWindow(UiText.Get("StartupLoadingMessage"))
        {
          WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
      startupWindow.Show();

      await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

      MainWindow mainWindow = new MainWindow(startupWindow);
      MainWindow = mainWindow;
      mainWindow.Show();
      startupWindow.Activate();
    }
  }
}
