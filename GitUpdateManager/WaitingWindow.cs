using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GitUpdateManager
{
  internal sealed class WaitingWindow : Window
  {
    private readonly TextBlock _progressText;
    private readonly ProgressBar _progressBar;

    public WaitingWindow(string message)
    {
      Title = UiText.Get("PleaseWait");
      Width = 360;
      SizeToContent = SizeToContent.Height;
      ResizeMode = ResizeMode.NoResize;
      WindowStyle = WindowStyle.None;
      ShowInTaskbar = false;
      WindowStartupLocation = WindowStartupLocation.CenterOwner;

      StackPanel content = new StackPanel { Margin = new Thickness(20) };
      content.Children.Add(new TextBlock
      {
        Text = message,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 14)
      });

      _progressText = new TextBlock
      {
        Margin = new Thickness(0, 0, 0, 10),
        TextWrapping = TextWrapping.Wrap,
        Visibility = Visibility.Collapsed
      };

      content.Children.Add(_progressText);
      _progressBar = new ProgressBar
      {
        IsIndeterminate = true,
        Height = 18
      };

      content.Children.Add(_progressBar);
      Content = new Border
      {
        BorderBrush = Brushes.Black,
        BorderThickness = new Thickness(1),
        Child = content
      };
    }

    public void UpdateProgress(int current, int total, string repositoryName)
    {
      _progressText.Text = UiText.Format("RepositoryProgressFormat", current, total, repositoryName);
      _progressText.Visibility = Visibility.Visible;
      _progressBar.IsIndeterminate = false;
      _progressBar.Maximum = total;
      _progressBar.Value = current;
    }
  }
}
