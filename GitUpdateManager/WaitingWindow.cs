using System.Windows;
using System.Windows.Controls;

namespace GitUpdateManager
{
  internal sealed class WaitingWindow : Window
  {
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
      content.Children.Add(new ProgressBar
      {
        IsIndeterminate = true,
        Height = 18
      });
      Content = content;
    }
  }
}
