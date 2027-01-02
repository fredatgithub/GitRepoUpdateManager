using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace GitUpdateManager
{
  public partial class MainWindow : Window
  {
    private enum RepositorySelectionAction
    {
      SelectUpdate,
      DeselectUpdate,
      SelectUpstreamUpdate,
      DeselectUpstreamUpdate,
      SelectClone,
      DeselectClone
    }

    private readonly System.Collections.ObjectModel.ObservableCollection<RepositoryItem>
      _repositories =
        new System.Collections.ObjectModel.ObservableCollection<RepositoryItem>();
    private readonly ICollectionView _repositoryView;
    private MenuItem _selectUpdateMenuItem;
    private MenuItem _deselectUpdateMenuItem;
    private MenuItem _selectUpstreamUpdateMenuItem;
    private MenuItem _deselectUpstreamUpdateMenuItem;
    private MenuItem _selectCloneMenuItem;
    private MenuItem _deselectCloneMenuItem;
    private readonly TextBlock[] _selectionColumnLabels = new TextBlock[3];
    private readonly Button[] _selectionColumnButtons = new Button[3];
    private readonly string _logFilePath = Path.Combine(
      AppDomain.CurrentDomain.BaseDirectory,
      "LogGitRepoUpdateManager-" +
        DateTime.Now.ToString("yyyy_MM_dd-HH_mm_ss", CultureInfo.InvariantCulture) +
        ".log");
    private string _windowTitleWithoutRepositoryCount;
    private string _token;
    private bool _initializingLanguage = true;
    private bool _logFileWriteErrorReported;
    private readonly WaitingWindow _startupLoadingWindow;

    public MainWindow() : this(null)
    {
    }

    internal MainWindow(WaitingWindow startupLoadingWindow)
    {
      _startupLoadingWindow = startupLoadingWindow;
      InitializeComponent();
      InitializeSelectionColumnHeaders();
      InitializeRepositoryContextMenu();
      _windowTitleWithoutRepositoryCount =
        Title + " - v" + typeof(MainWindow).Assembly.GetName().Version;
      Title = _windowTitleWithoutRepositoryCount;
      _repositoryView = CollectionViewSource.GetDefaultView(_repositories);
      _repositoryView.Filter = RepositoryMatchesFilter;
      RepositoriesGrid.ItemsSource = _repositoryView;
      _repositories.CollectionChanged += RepositoriesCollectionChanged;
      Closing += MainWindowClosing;
      Loaded += MainWindowLoaded;

      string language = "fr";
      try
      {
        RepositorySettings settings = RepositorySettingsStore.Load();
        language = settings.Language;
        RestoreWindowBounds(settings);
        RepositoryPathBox.Text = String.IsNullOrWhiteSpace(settings.RepositoryPath)
          ? RepositorySettingsStore.DefaultRepositoryPath
          : settings.RepositoryPath;
        List<RepositoryItem> cachedRepositories = RepositoryCacheStore.Exists
          ? RepositoryCacheStore.Load()
          : new List<RepositoryItem>(
            settings.Repositories ?? new RepositoryItem[0]);
        foreach (RepositoryItem repository in cachedRepositories)
        {
          _repositories.Add(repository);
        }

        if (!RepositoryCacheStore.Exists && cachedRepositories.Count > 0)
        {
          RepositoryCacheStore.Save(cachedRepositories);
        }

        UpdateLocalPaths();

        _token = RepositorySettingsStore.LoadToken();
        if (!String.IsNullOrEmpty(_token))
        {
          TokenBox.Password = _token;
        }
      }
      catch (Exception exception)
      {
        WriteLog(
          UiText.Format("SettingsLoadErrorFormat", exception.Message), true);
        MessageBox.Show(this,
          UiText.Format("SettingsLoadErrorFormat", exception.Message),
          UiText.Get("SettingsLoadErrorTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Error);
      }

      if (!UiText.IsSupportedLanguage(language))
      {
        language = "fr";
      }
      LanguageComboBox.SelectedValue = language;
      UiText.SetLanguage(language);
      ApplyLocalization();
      _initializingLanguage = false;
      WriteLog(UiText.Get("LogSessionStarted"));
    }

    private void LanguageSelectionChanged(object sender, RoutedEventArgs e)
    {
      if (_initializingLanguage || LanguageComboBox.SelectedValue == null)
      {
        return;
      }

      string language = LanguageComboBox.SelectedValue.ToString();
      if (!UiText.IsSupportedLanguage(language))
      {
        return;
      }

      UiText.SetLanguage(language);
      ApplyLocalization();
      foreach (RepositoryItem repository in _repositories)
      {
        repository.NotifyLocalizationChanged();
      }
    }

    private void ApplyLocalization()
    {
      LanguageLabel.Text = UiText.Get("LanguageLabel");
      GitHubTab.Header = UiText.Get("GitHubTab");
      RepositoriesTab.Header = UiText.Get("RepositoriesTab");
      LogTab.Header = UiText.Get("LogTab");
      TokenSectionTitle.Text = UiText.Get("TokenTitle");
      TokenDescription.Text = UiText.Get("TokenDescription");
      TestTokenButton.Content = UiText.Get("SaveTestToken");
      LoadRepositoriesButton.Content = UiText.Get("LoadRepositories");
      RepositoryFolderLabel.Text = UiText.Get("RepositoryFolder");
      BrowsePathButton.Content = UiText.Get("Browse");
      RepositoryFilterBox.ToolTip = UiText.Get("RepositoryFilterHint");
      FilterRepositoriesButton.Content = UiText.Get("RepositoryFilterButton");
      ClearRepositoryFilterButton.Content = UiText.Get("ClearRepositoryFilterButton");
      UpdateSelectionColumnHeaders();
      RepositoriesGrid.Columns[3].Header = UiText.Get("RepositoryColumn");
      RepositoriesGrid.Columns[4].Header = UiText.Get("VisibilityColumn");
      RepositoriesGrid.Columns[5].Header = UiText.Get("RepositorySizeColumn");
      RepositoriesGrid.Columns[6].Header = UiText.Get("LocalPathColumn");
      _selectUpdateMenuItem.Header = UiText.Get("SelectForUpdate");
      _deselectUpdateMenuItem.Header = UiText.Get("DeselectForUpdate");
      _selectUpstreamUpdateMenuItem.Header =
        UiText.Get("SelectForUpstreamUpdate");
      _deselectUpstreamUpdateMenuItem.Header =
        UiText.Get("DeselectForUpstreamUpdate");
      _selectCloneMenuItem.Header = UiText.Get("SelectForClone");
      _deselectCloneMenuItem.Header = UiText.Get("DeselectForClone");
      RefreshRepositoriesButton.Content = UiText.Get("Refresh");
      UpdateForksButton.Content = UiText.Get("UpdateForksSelected");
      UpdateForksButton.ToolTip = UiText.Get("UpdateForksTooltip");
      CloneRepositoriesButton.Content = UiText.Get("CloneSelected");
      UpdateRepositoriesButton.Content = UiText.Get("UpdateSelected");
      UpdateRepositoryCount();
      StatusText.Text = String.Empty;
    }

    private void InitializeRepositoryContextMenu()
    {
      _selectUpdateMenuItem =
        CreateRepositorySelectionMenuItem(RepositorySelectionAction.SelectUpdate);
      _deselectUpdateMenuItem =
        CreateRepositorySelectionMenuItem(RepositorySelectionAction.DeselectUpdate);
      _selectUpstreamUpdateMenuItem =
        CreateRepositorySelectionMenuItem(
          RepositorySelectionAction.SelectUpstreamUpdate);
      _deselectUpstreamUpdateMenuItem =
        CreateRepositorySelectionMenuItem(
          RepositorySelectionAction.DeselectUpstreamUpdate);
      _selectCloneMenuItem =
        CreateRepositorySelectionMenuItem(RepositorySelectionAction.SelectClone);
      _deselectCloneMenuItem =
        CreateRepositorySelectionMenuItem(RepositorySelectionAction.DeselectClone);

      ContextMenu contextMenu = new ContextMenu();
      contextMenu.Items.Add(_selectUpdateMenuItem);
      contextMenu.Items.Add(_deselectUpdateMenuItem);
      contextMenu.Items.Add(new Separator());
      contextMenu.Items.Add(_selectUpstreamUpdateMenuItem);
      contextMenu.Items.Add(_deselectUpstreamUpdateMenuItem);
      contextMenu.Items.Add(new Separator());
      contextMenu.Items.Add(_selectCloneMenuItem);
      contextMenu.Items.Add(_deselectCloneMenuItem);
      RepositoriesGrid.ContextMenu = contextMenu;
    }

    private MenuItem CreateRepositorySelectionMenuItem(
      RepositorySelectionAction action)
    {
      MenuItem menuItem = new MenuItem { Tag = action };
      menuItem.Click += RepositorySelectionMenuItemClick;
      return menuItem;
    }

    private void RepositorySelectionMenuItemClick(
      object sender, RoutedEventArgs e)
    {
      RepositorySelectionAction action =
        (RepositorySelectionAction)((MenuItem)sender).Tag;
      foreach (RepositoryItem repository in
        RepositoriesGrid.SelectedItems.Cast<RepositoryItem>())
      {
        switch (action)
        {
          case RepositorySelectionAction.SelectUpdate:
            if (repository.CanUpdate && !repository.UpdateSucceeded)
            {
              repository.UpdateSelected = true;
            }
            break;
          case RepositorySelectionAction.DeselectUpdate:
            repository.UpdateSelected = false;
            break;
          case RepositorySelectionAction.SelectUpstreamUpdate:
            if (repository.CanUpdateFork)
            {
              repository.ForkUpdateSelected = true;
            }
            break;
          case RepositorySelectionAction.DeselectUpstreamUpdate:
            repository.ForkUpdateSelected = false;
            break;
          case RepositorySelectionAction.SelectClone:
            if (repository.CanClone)
            {
              repository.CloneSelected = true;
            }
            break;
          case RepositorySelectionAction.DeselectClone:
            repository.CloneSelected = false;
            break;
        }
      }
    }

    private void InitializeSelectionColumnHeaders()
    {
      RepositorySelectionAction[] actions =
      {
        RepositorySelectionAction.SelectUpdate,
        RepositorySelectionAction.SelectUpstreamUpdate,
        RepositorySelectionAction.SelectClone
      };

      for (int index = 0; index < actions.Length; index++)
      {
        StackPanel header = new StackPanel();
        _selectionColumnButtons[index] = new Button
        {
          Tag = actions[index],
          Padding = new Thickness(4, 1, 4, 1),
          HorizontalAlignment = HorizontalAlignment.Left
        };
        _selectionColumnButtons[index].Click += ToggleAllRepositoriesClick;
        _selectionColumnLabels[index] = new TextBlock
        {
          Margin = new Thickness(0, 3, 0, 0)
        };
        header.Children.Add(_selectionColumnButtons[index]);
        header.Children.Add(_selectionColumnLabels[index]);
        RepositoriesGrid.Columns[index].Header = header;
      }
    }

    private void ToggleAllRepositoriesClick(object sender, RoutedEventArgs e)
    {
      RepositorySelectionAction action =
        (RepositorySelectionAction)((Button)sender).Tag;
      List<RepositoryItem> eligibleRepositories;
      Func<RepositoryItem, bool> isSelected;
      Action<RepositoryItem, bool> setSelected;

      switch (action)
      {
        case RepositorySelectionAction.SelectUpdate:
          eligibleRepositories = _repositories
            .Where(repository => repository.CanUpdate &&
              !repository.UpdateSucceeded).ToList();
          isSelected = repository => repository.UpdateSelected;
          setSelected = (repository, selected) =>
            repository.UpdateSelected = selected;
          break;
        case RepositorySelectionAction.SelectUpstreamUpdate:
          eligibleRepositories = _repositories
            .Where(repository => repository.CanUpdateFork).ToList();
          isSelected = repository => repository.ForkUpdateSelected;
          setSelected = (repository, selected) =>
            repository.ForkUpdateSelected = selected;
          break;
        case RepositorySelectionAction.SelectClone:
          eligibleRepositories = _repositories
            .Where(repository => repository.CanClone).ToList();
          isSelected = repository => repository.CloneSelected;
          setSelected = (repository, selected) =>
            repository.CloneSelected = selected;
          break;
        default:
          throw new InvalidOperationException(
            "Unsupported repository selection action.");
      }

      bool selectAll = eligibleRepositories.Any(repository =>
        !isSelected(repository));
      foreach (RepositoryItem repository in eligibleRepositories)
      {
        setSelected(repository, selectAll);
      }
    }

    private void WriteLog(string message, bool isError = false)
    {
      string level = UiText.Get(isError ? "LogLevelError" : "LogLevelInfo");
      string timestamp = DateTime.Now.ToString("G", UiText.Culture);
      string singleLineMessage = message
        .Replace("\r", " ")
        .Replace("\n", " ");
      string entry = String.Format(
        UiText.Culture, "[{0}] [{1}] {2}", timestamp, level, singleLineMessage);
      AppendLogEntry(entry);

      try
      {
        File.AppendAllText(
          _logFilePath, entry + Environment.NewLine, new UTF8Encoding(false));
        _logFileWriteErrorReported = false;
      }
      catch (IOException exception)
      {
        ReportLogFileWriteError(exception);
      }
      catch (UnauthorizedAccessException exception)
      {
        ReportLogFileWriteError(exception);
      }
      catch (System.Security.SecurityException exception)
      {
        ReportLogFileWriteError(exception);
      }
    }

    private void AppendLogEntry(string entry)
    {
      LogTextBox.AppendText(entry + Environment.NewLine);
      LogTextBox.ScrollToEnd();
    }

    private void ReportLogFileWriteError(Exception exception)
    {
      string timestamp = DateTime.Now.ToString("G", UiText.Culture);
      string entry = String.Format(
        UiText.Culture,
        "[{0}] [{1}] {2}",
        timestamp,
        UiText.Get("LogLevelError"),
        UiText.Format(
          "LogFileWriteFailedFormat", _logFilePath, exception.Message));
      AppendLogEntry(entry);

      if (_logFileWriteErrorReported)
      {
        return;
      }

      _logFileWriteErrorReported = true;
      MessageBox.Show(
        this,
        UiText.Format("LogFileWriteFailedFormat", _logFilePath, exception.Message),
        UiText.Get("LogFileWriteFailedTitle"),
        MessageBoxButton.OK,
        MessageBoxImage.Error);
    }

    private void RepositoryPathChanged(object sender, RoutedEventArgs e)
    {
      UpdateLocalPaths();
    }

    private bool RepositoryMatchesFilter(object item)
    {
      RepositoryItem repository = item as RepositoryItem;
      if (repository == null)
      {
        return false;
      }

      string filterText = RepositoryFilterBox.Text.Trim();
      return String.IsNullOrWhiteSpace(filterText) ||
        repository.FullName.IndexOf(
          filterText, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void FilterRepositoriesClick(object sender, RoutedEventArgs e)
    {
      _repositoryView.Refresh();
    }

    private void ClearRepositoryFilterClick(object sender, RoutedEventArgs e)
    {
      RepositoryFilterBox.Clear();
      _repositoryView.Refresh();
    }

    private void RepositoriesCollectionChanged(
      object sender, NotifyCollectionChangedEventArgs e)
    {
      if (e.OldItems != null)
      {
        foreach (RepositoryItem repository in e.OldItems)
        {
          repository.PropertyChanged -= RepositoryPropertyChanged;
        }
      }

      if (e.NewItems != null)
      {
        foreach (RepositoryItem repository in e.NewItems)
        {
          repository.PropertyChanged += RepositoryPropertyChanged;
        }
      }

      UpdateRepositoryCount();
      UpdateSelectionColumnHeaders();
      UpdateRepositoryActionButtons();
    }

    private void UpdateRepositoryCount()
    {
      int repositoryCount = _repositories.Count;
      RepositoryCountLabel.Text = UiText.Format(
        "RepositoryCountFormat", repositoryCount);
      Title = UiText.Format(
        "WindowTitleRepositoryCountFormat",
        _windowTitleWithoutRepositoryCount,
        repositoryCount);
    }

    private void RepositoryPropertyChanged(
      object sender, PropertyChangedEventArgs e)
    {
      if (e.PropertyName == nameof(RepositoryItem.UpdateSelected) ||
          e.PropertyName == nameof(RepositoryItem.ForkUpdateSelected) ||
          e.PropertyName == nameof(RepositoryItem.CloneSelected) ||
          e.PropertyName == nameof(RepositoryItem.CanUpdate) ||
          e.PropertyName == nameof(RepositoryItem.CanUpdateFork) ||
          e.PropertyName == nameof(RepositoryItem.CanClone) ||
          e.PropertyName == nameof(RepositoryItem.UpdateSucceeded))
      {
        UpdateSelectionColumnHeaders();
      }
      UpdateRepositoryActionButtons();
    }

    private void UpdateSelectionColumnHeaders()
    {
      UpdateSelectionColumnHeader(
        0,
        "UpdateColumn",
        repository => repository.CanUpdate && !repository.UpdateSucceeded,
        repository => repository.UpdateSelected);
      UpdateSelectionColumnHeader(
        1,
        "ForkUpdateColumn",
        repository => repository.CanUpdateFork,
        repository => repository.ForkUpdateSelected);
      UpdateSelectionColumnHeader(
        2,
        "CloneColumn",
        repository => repository.CanClone,
        repository => repository.CloneSelected);
    }

    private void UpdateSelectionColumnHeader(
      int columnIndex,
      string headerTextKey,
      Func<RepositoryItem, bool> isEligible,
      Func<RepositoryItem, bool> isSelected)
    {
      int selectedCount = _repositories.Count(isSelected);
      List<RepositoryItem> eligibleRepositories =
        _repositories.Where(isEligible).ToList();

      _selectionColumnLabels[columnIndex].Text = String.Format(
        UiText.Culture,
        "{0} ({1})",
        UiText.Get(headerTextKey),
        selectedCount);
      bool shouldSelectAll = eligibleRepositories.Count == 0 ||
        eligibleRepositories.Any(repository => !isSelected(repository));
      _selectionColumnButtons[columnIndex].Content =
        UiText.Get(shouldSelectAll ? "SelectAllButton" : "DeselectAllButton");
      _selectionColumnButtons[columnIndex].IsEnabled =
        eligibleRepositories.Count > 0;
    }

    private void UpdateRepositoryActionButtons()
    {
      CloneRepositoriesButton.IsEnabled = _repositories.Any(
        repository => repository.CloneSelected && repository.CanClone);
      UpdateRepositoriesButton.IsEnabled = _repositories.Any(
        repository => repository.UpdateSelected && repository.CanUpdate);
      UpdateForksButton.IsEnabled = _repositories.Any(
        repository => repository.ForkUpdateSelected && repository.CanUpdateFork);
    }

    private void RepositoriesGridMouseDoubleClick(
      object sender, MouseButtonEventArgs e)
    {
      System.Windows.Controls.DataGridRow row =
        System.Windows.Controls.ItemsControl.ContainerFromElement(
          RepositoriesGrid, e.OriginalSource as DependencyObject)
          as System.Windows.Controls.DataGridRow;
      if (row == null)
      {
        return;
      }

      RepositoryItem repository = row.Item as RepositoryItem;
      if (repository == null || !Directory.Exists(repository.LocalPath))
      {
        return;
      }

      try
      {
        Process.Start(new ProcessStartInfo
        {
          FileName = "explorer.exe",
          Arguments = QuoteArgument(repository.LocalPath),
          UseShellExecute = true
        });
      }
      catch (Exception exception)
      {
        WriteLog(
          UiText.Format(
            "OpenRepositoryFailedFormat", repository.LocalPath, exception.Message),
          true);
        MessageBox.Show(
          this,
          UiText.Format(
            "OpenRepositoryFailedFormat", repository.LocalPath, exception.Message),
          UiText.Get("OpenRepositoryFailedTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Error);
      }
      e.Handled = true;
    }

    private void UpdateLocalPaths()
    {
      foreach (RepositoryItem repository in _repositories)
      {
        repository.UpdateLocalPath(RepositoryPathBox.Text);
      }
    }

    private async void MainWindowLoaded(object sender, RoutedEventArgs e)
    {
      try
      {
        if (!String.IsNullOrWhiteSpace(_token))
        {
          await TestTokenAsync(_token, _startupLoadingWindow == null);
        }
      }
      finally
      {
        if (_startupLoadingWindow != null && _startupLoadingWindow.IsVisible)
        {
          _startupLoadingWindow.Close();
        }
      }
    }

    private void MainWindowClosing(object sender, CancelEventArgs e)
    {
      try
      {
        RepositoriesGrid.CommitEdit(
          System.Windows.Controls.DataGridEditingUnit.Cell, true);
        RepositoriesGrid.CommitEdit(
          System.Windows.Controls.DataGridEditingUnit.Row, true);
        Rect bounds = WindowState == WindowState.Normal
          ? new Rect(Left, Top, Width, Height)
          : RestoreBounds;
        RepositoryCacheStore.Save(_repositories);
        RepositorySettingsStore.Save(new RepositorySettings
        {
          Language = LanguageComboBox.SelectedValue == null
            ? "fr"
            : LanguageComboBox.SelectedValue.ToString(),
          RepositoryPath = RepositoryPathBox.Text.Trim(),
          Repositories = new RepositoryItem[0],
          WindowWidth = bounds.Width,
          WindowHeight = bounds.Height,
          WindowLeft = bounds.Left,
          WindowTop = bounds.Top,
          SavedWindowState = WindowState == WindowState.Maximized
            ? WindowState.Maximized.ToString()
            : WindowState.Normal.ToString()
        });
        WriteLog(UiText.Get("LogSessionEnded"));
      }
      catch (Exception exception)
      {
        WriteLog(
          UiText.Format("SettingsSaveErrorFormat", exception.Message), true);
        e.Cancel = true;
        MessageBox.Show(
          this,
          UiText.Format("SettingsSaveErrorFormat", exception.Message),
          UiText.Get("SettingsSaveErrorTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Error);
      }
    }

    private void RestoreWindowBounds(RepositorySettings settings)
    {
      bool hasSavedSize =
        IsValidDimension(settings.WindowWidth, MinWidth) &&
        IsValidDimension(settings.WindowHeight, MinHeight);
      if (hasSavedSize)
      {
        Width = settings.WindowWidth;
        Height = settings.WindowHeight;

        if (IsFinite(settings.WindowLeft))
        {
          Left = settings.WindowLeft;
        }
        if (IsFinite(settings.WindowTop))
        {
          Top = settings.WindowTop;
        }
      }
      if (hasSavedSize &&
          settings.SavedWindowState == WindowState.Maximized.ToString())
      {
        WindowState = WindowState.Maximized;
      }
    }

    private static bool IsValidDimension(double value, double minimum)
    {
      return IsFinite(value) && value >= minimum;
    }

    private static bool IsFinite(double value)
    {
      return !Double.IsNaN(value) && !Double.IsInfinity(value);
    }

    private async void SaveTokenAndTestClick(object sender, RoutedEventArgs e)
    {
      string token = TokenBox.Password.Trim();
      if (String.IsNullOrWhiteSpace(token))
      {
        WriteLog(UiText.Get("LogTokenRequired"), true);
        MessageBox.Show(
          this, UiText.Get("TokenRequired"), UiText.Get("TokenRequiredTitle"),
          MessageBoxButton.OK, MessageBoxImage.Warning);
        return;
      }

      try
      {
        RepositorySettingsStore.SaveToken(token);
        _token = token;
        WriteLog(UiText.Get("LogTokenSaved"));
      }
      catch (Exception exception)
      {
        WriteLog(
          UiText.Format("TokenSaveErrorFormat", exception.Message), true);
        MessageBox.Show(
          this,
          UiText.Format("TokenSaveErrorFormat", exception.Message),
          UiText.Get("TokenSaveErrorTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Error);
        return;
      }

      await TestTokenAsync(token);
    }

    private async Task TestTokenAsync(string token, bool showWaitingWindow = true)
    {
      ResetTokenTestStatus();
      string operation = UiText.Get("LogTokenTestOperation");
      WriteLog(UiText.Format("LogOperationStartedFormat", operation));
      try
      {
        Func<Task> testToken = async delegate
        {
          using (GitHubRepositoryClient client =
            new GitHubRepositoryClient(token))
          {
            await client.TestTokenAsync();
          }
        };
        if (showWaitingWindow)
        {
          await RunWithWaitingAsync(
            UiText.Get("TokenTestWait"),
            delegate(WaitingWindow waitingWindow) { return testToken(); });
        }
        else
        {
          await testToken();
        }
        TestTokenButton.Background = Brushes.ForestGreen;
        TestTokenButton.Foreground = Brushes.White;
        StatusText.Text = UiText.Get("TokenValidStatus");
        WriteLog(UiText.Format("LogOperationSucceededFormat", operation));
      }
      catch (Exception exception)
      {
        StatusText.Text = UiText.Get("TokenTestFailedStatus");
        WriteLog(
          UiText.Format("LogOperationFailedFormat", operation, exception.Message),
          true);
        MessageBox.Show(
          this,
          UiText.Format("TokenTestFailedFormat", exception.Message),
          UiText.Get("TokenTestFailedTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Error);
      }
    }

    private void TokenChanged(object sender, RoutedEventArgs e)
    {
      ResetTokenTestStatus();
      StatusText.Text = String.Empty;
    }

    private void ResetTokenTestStatus()
    {
      TestTokenButton.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
      TestTokenButton.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
    }

    private async void RefreshRepositoriesClick(object sender, RoutedEventArgs e)
    {
      await RefreshRepositoriesAsync();
    }

    private async Task RefreshRepositoriesAsync()
    {
      string operation = UiText.Get("LogLoadOperation");
      WriteLog(UiText.Format("LogOperationStartedFormat", operation));
      string token = TokenBox.Password.Trim();
      if (String.IsNullOrWhiteSpace(token))
      {
        StatusText.Text = UiText.Get("TokenNeededForLoadStatus");
        WriteLog(UiText.Get("LogTokenRequired"), true);
        return;
      }

      List<string> upstreamCheckFailures = new List<string>();
      try
      {
        await RunWithWaitingAsync(
          UiText.Get("LoadRepositoriesWait"),
          async delegate(WaitingWindow waitingWindow)
          {
            List<RepositoryItem> loadedRepositories;
            using (GitHubRepositoryClient client =
              new GitHubRepositoryClient(token))
            {
              loadedRepositories = await client.GetRepositoriesAsync();
              foreach (RepositoryItem repository in loadedRepositories.Where(
                item => item.IsFork))
              {
                try
                {
                  int behindCount =
                    await client.GetUpstreamBehindCountAsync(repository);
                  repository.SetUpstreamStatus(behindCount);
                }
                catch (HttpRequestException exception)
                {
                  RecordUpstreamCheckFailure(
                    repository, exception, upstreamCheckFailures);
                }
                catch (InvalidOperationException exception)
                {
                  RecordUpstreamCheckFailure(
                    repository, exception, upstreamCheckFailures);
                }
                catch (InvalidDataException exception)
                {
                  RecordUpstreamCheckFailure(
                    repository, exception, upstreamCheckFailures);
                }
                catch (System.Runtime.Serialization.SerializationException exception)
                {
                  RecordUpstreamCheckFailure(
                    repository, exception, upstreamCheckFailures);
                }
                catch (TaskCanceledException exception)
                {
                  RecordUpstreamCheckFailure(
                    repository, exception, upstreamCheckFailures);
                }
              }
            }

            Dictionary<string, RepositoryItem> previousSelections =
              _repositories.ToDictionary(
                repository => repository.FullName,
                StringComparer.OrdinalIgnoreCase);

            foreach (RepositoryItem repository in loadedRepositories)
            {
              RepositoryItem previous;
              if (previousSelections.TryGetValue(repository.FullName, out previous))
              {
                repository.UpdateSelected = previous.UpdateSelected;
                repository.CloneSelected = previous.CloneSelected;
                repository.ForkUpdateSelected =
                  previous.ForkUpdateSelected && repository.CanUpdateFork;
                repository.UpdateSucceeded = previous.UpdateSucceeded;
              }
            }

            RepositoryCacheStore.Save(loadedRepositories);
            foreach (RepositoryItem repository in _repositories)
            {
              repository.PropertyChanged -= RepositoryPropertyChanged;
            }
            _repositories.Clear();
            foreach (RepositoryItem repository in loadedRepositories)
            {
              _repositories.Add(repository);
            }
            UpdateLocalPaths();
            int repositoryCount = _repositories.Count;
            string repositoriesLoadedFormat = UiText.Pluralize(
              repositoryCount,
              UiText.Get("RepositoriesLoadedSingularFormat"),
              UiText.Get("RepositoriesLoadedPluralFormat"));
            StatusText.Text = String.Format(
              UiText.Culture, repositoriesLoadedFormat, repositoryCount);
            if (upstreamCheckFailures.Count > 0)
            {
              StatusText.Text += " " + UiText.Format(
                "UpstreamCheckFailuresFormat", upstreamCheckFailures.Count);
            }
            WriteLog(StatusText.Text);
            WriteLog(UiText.Format("LogOperationSucceededFormat", operation));
            MainTabs.SelectedIndex = 1;
          });
      }
      catch (Exception exception)
      {
        StatusText.Text = UiText.Get("LoadRepositoriesFailedStatus");
        WriteLog(
          UiText.Format("LogOperationFailedFormat", operation, exception.Message),
          true);
        MessageBox.Show(
          this,
          UiText.Format("LoadRepositoriesFailedFormat", exception.Message),
          UiText.Get("LoadRepositoriesFailedTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Error);
      }
    }

    private void RecordUpstreamCheckFailure(
      RepositoryItem repository,
      Exception exception,
      IList<string> upstreamCheckFailures)
    {
      repository.SetUpstreamStatusUnavailable(exception.Message);
      upstreamCheckFailures.Add(repository.FullName);
      WriteLog(
        UiText.Format(
          "UpstreamCheckFailedFormat", repository.FullName, exception.Message),
        true);
    }

    private void BrowsePathClick(object sender, RoutedEventArgs e)
    {
      using (System.Windows.Forms.FolderBrowserDialog dialog =
        new System.Windows.Forms.FolderBrowserDialog())
      {
        dialog.Description = UiText.Get("BrowseDescription");
        dialog.SelectedPath = Directory.Exists(RepositoryPathBox.Text)
          ? RepositoryPathBox.Text
          : RepositorySettingsStore.DefaultRepositoryPath;
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
          RepositoryPathBox.Text = dialog.SelectedPath;
        }
      }
    }

    private async void UpdateRepositoriesClick(object sender, RoutedEventArgs e)
    {
      await ProcessSelectedRepositoriesAsync(false);
    }

    private async void CloneRepositoriesClick(object sender, RoutedEventArgs e)
    {
      await ProcessSelectedRepositoriesAsync(true);
    }

    private async void UpdateForksClick(object sender, RoutedEventArgs e)
    {
      await ProcessSelectedRepositoriesAsync(false, true);
    }

    private async Task ProcessSelectedRepositoriesAsync(
      bool clone, bool updateForks = false)
    {
      RepositoriesGrid.CommitEdit(
        System.Windows.Controls.DataGridEditingUnit.Cell, true);
      RepositoriesGrid.CommitEdit(
        System.Windows.Controls.DataGridEditingUnit.Row, true);

      List<RepositoryItem> selected = _repositories
        .Where(repository => clone
          ? repository.CloneSelected && repository.CanClone
          : updateForks
            ? repository.ForkUpdateSelected && repository.CanUpdateFork
            : repository.UpdateSelected && repository.CanUpdate)
        .ToList();

      if (selected.Count == 0)
      {
        WriteLog(UiText.Get(clone
          ? "SelectCloneRepository"
          : updateForks
            ? "SelectForkUpdateRepository"
            : "SelectUpdateRepository"), true);
        MessageBox.Show(
          this,
          clone
            ? UiText.Get("SelectCloneRepository")
            : updateForks
              ? UiText.Get("SelectForkUpdateRepository")
              : UiText.Get("SelectUpdateRepository"),
          UiText.Get("NoSelectionTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Information);
        return;
      }

      _token = TokenBox.Password.Trim();
      if (String.IsNullOrWhiteSpace(_token))
      {
        WriteLog(UiText.Get("LogTokenRequired"), true);
        MessageBox.Show(
          this, UiText.Get("TokenNeededForGit"),
          UiText.Get("TokenRequiredTitle"), MessageBoxButton.OK,
          MessageBoxImage.Warning);
        return;
      }

      string rootPath = null;
      if (!updateForks || selected.Any(repository => repository.CanUpdate))
      {
        try
        {
          rootPath = Path.GetFullPath(RepositoryPathBox.Text.Trim());
          if (String.IsNullOrWhiteSpace(RepositoryPathBox.Text))
          {
            throw new ArgumentException(UiText.Get("RepositoryFolderRequired"));
          }
        }
        catch (Exception exception)
        {
          WriteLog(
            UiText.Format("RepositoryPathInvalidLogFormat", exception.Message),
            true);
          MessageBox.Show(
            this, UiText.Format("InvalidRepositoryFolderFormat", exception.Message),
            UiText.Get("InvalidRepositoryFolderTitle"),
            MessageBoxButton.OK, MessageBoxImage.Warning);
          return;
        }
      }

      List<string> failures = new List<string>();
      int completed = 0;

      if (!clone)
      {
        foreach (RepositoryItem repository in selected)
        {
          repository.UpdateSucceeded = false;
        }
      }

      string operation = UiText.Get(clone
        ? "LogCloneOperation"
        : updateForks
          ? "LogForkUpdateOperation"
          : "LogUpdateOperation");
      WriteLog(UiText.Format("LogOperationStartedFormat", operation));

      using (GitHubRepositoryClient githubClient =
        new GitHubRepositoryClient(_token))
      {
        await RunWithWaitingAsync(
          clone ? UiText.Get("CloneRepositoriesWait") :
            updateForks
              ? UiText.Get("UpdateForksWait")
              : UiText.Get("UpdateRepositoriesWait"),
          async delegate(WaitingWindow waitingWindow)
          {
            for (int index = 0; index < selected.Count; index++)
            {
              RepositoryItem repository = selected[index];
              waitingWindow.UpdateProgress(
                index + 1, selected.Count, repository.FullName);
              string destination;
              try
              {
                WriteLog(UiText.Format(
                  "LogRepositoryOperationStartedFormat",
                  repository.FullName,
                  operation));
                if (clone)
                {
                  destination = GetRepositoryPath(rootPath, repository);
                  if (Directory.Exists(destination) ||
                      File.Exists(destination))
                  {
                    throw new IOException(
                      UiText.Format("CloneDestinationExistsFormat", destination));
                  }

                  Directory.CreateDirectory(Path.GetDirectoryName(destination));
                  await RunGitAsync(
                    "clone -- " + QuoteArgument(repository.CloneUrl) + " " +
                    QuoteArgument(destination),
                    Path.GetDirectoryName(destination),
                    _token);
                }
                else if (updateForks && !repository.CanUpdate)
                {
                  await githubClient.MergeUpstreamAsync(
                    repository.Owner,
                    repository.Name,
                    repository.UpstreamDefaultBranch);
                  repository.SetUpstreamStatus(0);
                }
                else
                {
                  destination = GetRepositoryPath(rootPath, repository);
                  if (!Directory.Exists(destination) ||
                      (!Directory.Exists(Path.Combine(destination, ".git")) &&
                       !File.Exists(Path.Combine(destination, ".git"))))
                  {
                    throw new DirectoryNotFoundException(
                      UiText.Format("LocalRepositoryMissingFormat", destination));
                  }

                  if (repository.IsFork)
                  {
                    if (String.IsNullOrWhiteSpace(repository.UpstreamCloneUrl) ||
                        (updateForks &&
                         (String.IsNullOrWhiteSpace(repository.DefaultBranch) ||
                          String.IsNullOrWhiteSpace(
                            repository.UpstreamDefaultBranch))))
                    {
                      GitHubParentRepositoryDto parent =
                        await githubClient.GetRepositoryParentAsync(
                          repository.Owner, repository.Name);
                      if (parent != null)
                      {
                        repository.UpstreamCloneUrl = parent.CloneUrl;
                        repository.UpstreamOwner = parent.Owner == null
                          ? null
                          : parent.Owner.Login;
                        repository.UpstreamName = parent.Name;
                        repository.UpstreamDefaultBranch = parent.DefaultBranch;
                      }
                    }

                    if (String.IsNullOrWhiteSpace(repository.UpstreamCloneUrl))
                    {
                      throw new InvalidOperationException(
                        UiText.Get("ForkUpstreamUrlMissing"));
                    }
                    if (updateForks &&
                        (String.IsNullOrWhiteSpace(repository.DefaultBranch) ||
                         String.IsNullOrWhiteSpace(
                           repository.UpstreamDefaultBranch)))
                    {
                      throw new InvalidOperationException(
                        UiText.Get("ForkDefaultBranchMissing"));
                    }

                    await EnsureUpstreamRemoteAsync(
                      repository, destination, _token);
                    await RunGitAsync("fetch upstream", destination, _token);
                  }

                  if (updateForks)
                  {
                    await UpdateForkFromUpstreamAsync(
                      repository, destination, _token);
                    repository.SetUpstreamStatus(0);
                  }
                  else
                  {
                    await RunGitAsync("pull --ff-only", destination, _token);
                  }
                  repository.UpdateSelected = false;
                  repository.UpdateSucceeded = true;
                }
                completed++;
                WriteLog(UiText.Format(
                  "LogRepositoryOperationSucceededFormat",
                  repository.FullName,
                  operation));
              }
              catch (Exception exception)
              {
                failures.Add(repository.FullName + " : " + exception.Message);
                WriteLog(UiText.Format(
                  "LogRepositoryOperationFailedFormat",
                  repository.FullName,
                  operation,
                  exception.Message), true);
              }
            }
          });
      }

      UpdateLocalPaths();
      string repositoryLabel = UiText.Pluralize(
        completed,
        UiText.Get("RepositorySingular"),
        UiText.Get("RepositoryPlural"));
      string operationLabel = UiText.Pluralize(
        completed,
        UiText.Get(clone ? "CloneOperationSingular" :
          updateForks ? "ForkUpdateOperationSingular" : "UpdateOperationSingular"),
        UiText.Get(clone ? "CloneOperationPlural" :
          updateForks ? "ForkUpdateOperationPlural" : "UpdateOperationPlural"));
      StatusText.Text = UiText.Format(
        "OperationStatusFormat", completed, repositoryLabel, operationLabel);
      WriteLog(UiText.Format(
        "LogOperationSummaryFormat", completed, failures.Count),
        failures.Count > 0);

      if (failures.Count > 0)
      {
        MessageBox.Show(
          this,
          UiText.Format(
            "OperationFailuresFormat",
            completed,
            failures.Count,
            String.Join(Environment.NewLine + Environment.NewLine, failures)),
          UiText.Get("OperationFailuresTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Warning);
      }
      else
      {
        MessageBox.Show(
          this,
          UiText.Format(
            "OperationSuccessFormat",
            completed,
            repositoryLabel,
            operationLabel),
          UiText.Get("OperationSuccessTitle"),
          MessageBoxButton.OK,
          MessageBoxImage.Information);
      }
    }

    private async Task EnsureUpstreamRemoteAsync(
      RepositoryItem repository, string workingDirectory, string token)
    {
      if (String.IsNullOrWhiteSpace(repository.UpstreamCloneUrl))
      {
        throw new InvalidOperationException(
          UiText.Get("ForkUpstreamUrlMissing"));
      }

      string remotes = await RunGitAsync("remote", workingDirectory, token);
      bool hasUpstream = remotes.Split(new[] { '\r', '\n' },
        StringSplitOptions.RemoveEmptyEntries).Any(
          remote => String.Equals(
            remote.Trim(), "upstream", StringComparison.Ordinal));
      await RunGitAsync(
        (hasUpstream ? "remote set-url upstream " : "remote add upstream ") +
          QuoteArgument(repository.UpstreamCloneUrl),
        workingDirectory, token);
    }

    private async Task UpdateForkFromUpstreamAsync(
      RepositoryItem repository, string workingDirectory, string token)
    {
      if (String.IsNullOrWhiteSpace(repository.DefaultBranch))
      {
        throw new InvalidOperationException(
          UiText.Get("ForkDefaultBranchMissing"));
      }

      string status = await RunGitAsync(
        "status --porcelain", workingDirectory, token);
      if (!String.IsNullOrWhiteSpace(status))
      {
        throw new InvalidOperationException(
          UiText.Get("ForkWorkingTreeNotClean"));
      }

      string currentBranch = (await RunGitAsync(
        "branch --show-current", workingDirectory, token)).Trim();
      if (!String.Equals(
        currentBranch, repository.DefaultBranch, StringComparison.Ordinal))
      {
        throw new InvalidOperationException(
          UiText.Format(
            "ForkWrongBranchFormat",
            repository.DefaultBranch,
            String.IsNullOrEmpty(currentBranch)
              ? UiText.Get("ForkDetachedHead")
              : currentBranch));
      }

      await RunGitAsync(
        "merge --no-edit " +
          QuoteArgument("upstream/" + repository.UpstreamDefaultBranch),
        workingDirectory, token);
      await RunGitAsync(
        "push origin " +
          QuoteArgument("HEAD:" + repository.DefaultBranch),
        workingDirectory, token);
    }

    private static string GetRepositoryPath(
      string rootPath, RepositoryItem repository)
    {
      string destination = Path.GetFullPath(
        Path.Combine(rootPath, repository.Name));
      string rootPrefix = rootPath.TrimEnd(
        Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
        Path.DirectorySeparatorChar;
      if (!destination.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
      {
        throw new InvalidOperationException(
          UiText.Get("RepositoryOutsideRoot"));
      }
      return destination;
    }

    private async Task<string> RunGitAsync(
      string arguments, string workingDirectory, string token)
    {
      WriteLog(UiText.Format("LogGitCommandFormat", arguments));
      ProcessStartInfo startInfo = new ProcessStartInfo
      {
        FileName = "git",
        Arguments = arguments,
        WorkingDirectory = workingDirectory,
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true
      };

      AddGitHubAuthentication(startInfo, token);

      using (Process process = new Process { StartInfo = startInfo })
      {
        if (!process.Start())
        {
          string startError = UiText.Get("GitStartFailed");
          WriteLog(
            UiText.Format("LogGitCommandFailedFormat", arguments, startError),
            true);
          throw new InvalidOperationException(startError);
        }

        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        await Task.Run(delegate { process.WaitForExit(); });
        string output = (await standardOutput) + (await standardError);
        if (process.ExitCode != 0)
        {
          string error = UiText.Format(
            "GitExitCodeFormat", process.ExitCode, output.Trim());
          WriteLog(
            UiText.Format("LogGitCommandFailedFormat", arguments, error), true);
          throw new InvalidOperationException(error);
        }

        if (String.IsNullOrWhiteSpace(output))
        {
          WriteLog(UiText.Format("LogGitCommandSucceededFormat", arguments));
        }
        else
        {
          WriteLog(UiText.Format("LogGitOutputFormat", output.Trim()));
        }
        return output;
      }
    }

    private static void AddGitHubAuthentication(
      ProcessStartInfo startInfo, string token)
    {
      System.Collections.Specialized.StringDictionary variables =
        startInfo.EnvironmentVariables;
      int count = 0;
      string configuredCount = variables["GIT_CONFIG_COUNT"];
      if (!String.IsNullOrEmpty(configuredCount) &&
          !Int32.TryParse(configuredCount, out count))
      {
        throw new InvalidOperationException(
          UiText.Get("GitConfigCountInvalid"));
      }

      string credentials = Convert.ToBase64String(
        Encoding.UTF8.GetBytes("x-access-token:" + token));
      variables["GIT_CONFIG_KEY_" + count] =
        "http.https://github.com/.extraheader";
      variables["GIT_CONFIG_VALUE_" + count] =
        "AUTHORIZATION: basic " + credentials;
      variables["GIT_CONFIG_COUNT"] = (count + 1).ToString();
    }

    private static string QuoteArgument(string argument)
    {
      StringBuilder quoted = new StringBuilder("\"");
      int backslashes = 0;
      foreach (char character in argument)
      {
        if (character == '\\')
        {
          backslashes++;
        }
        else if (character == '"')
        {
          quoted.Append('\\', backslashes * 2 + 1);
          quoted.Append(character);
          backslashes = 0;
        }
        else
        {
          quoted.Append('\\', backslashes);
          quoted.Append(character);
          backslashes = 0;
        }
      }

      quoted.Append('\\', backslashes * 2);
      quoted.Append('"');
      return quoted.ToString();
    }

    private async Task RunWithWaitingAsync(
      string message, Func<WaitingWindow, Task> operation)
    {
      WaitingWindow waitingWindow = new WaitingWindow(message) { Owner = this };
      IsEnabled = false;
      try
      {
        waitingWindow.Show();
        await operation(waitingWindow);
      }
      finally
      {
        if (waitingWindow.IsVisible)
        {
          waitingWindow.Close();
        }
        IsEnabled = true;
      }
    }
  }
}
