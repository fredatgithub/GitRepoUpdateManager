using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace GitUpdateManager
{
  public partial class MainWindow : Window
  {
    private readonly System.Collections.ObjectModel.ObservableCollection<RepositoryItem>
      _repositories =
        new System.Collections.ObjectModel.ObservableCollection<RepositoryItem>();
    private string _token;

    public MainWindow()
    {
      InitializeComponent();
      Title = Title + " - v" + typeof(MainWindow).Assembly.GetName().Version;
      RepositoriesGrid.ItemsSource = _repositories;
      Closing += MainWindowClosing;
      Loaded += MainWindowLoaded;

      try
      {
        RepositorySettings settings = RepositorySettingsStore.Load();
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
        MessageBox.Show(
          this,
          "Impossible de charger les paramètres de l’application : " +
          exception.Message,
          "Erreur de chargement",
          MessageBoxButton.OK,
          MessageBoxImage.Error);
      }
    }

    private void RepositoryPathChanged(object sender, RoutedEventArgs e)
    {
      UpdateLocalPaths();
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
      if (!String.IsNullOrWhiteSpace(_token))
      {
        await TestTokenAsync(_token);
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
      }
      catch (Exception exception)
      {
        e.Cancel = true;
        MessageBox.Show(
          this,
          "Impossible d’enregistrer les paramètres : " + exception.Message,
          "Erreur d’enregistrement",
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
        MessageBox.Show(
          this, "Saisissez un jeton GitHub.", "Jeton manquant",
          MessageBoxButton.OK, MessageBoxImage.Warning);
        return;
      }

      try
      {
        RepositorySettingsStore.SaveToken(token);
        _token = token;
      }
      catch (Exception exception)
      {
        MessageBox.Show(
          this,
          "Impossible d’enregistrer le jeton chiffré : " + exception.Message,
          "Erreur d’enregistrement",
          MessageBoxButton.OK,
          MessageBoxImage.Error);
        return;
      }

      await TestTokenAsync(token);
    }

    private async Task TestTokenAsync(string token)
    {
      ResetTokenTestStatus();
      try
      {
        await RunWithWaitingAsync(
          "Vérification du jeton GitHub…",
          async delegate
          {
            using (GitHubRepositoryClient client =
              new GitHubRepositoryClient(token))
            {
              await client.TestTokenAsync();
            }
          });
        TestTokenButton.Background = Brushes.ForestGreen;
        TestTokenButton.Foreground = Brushes.White;
        StatusText.Text = "Le jeton est valide.";
      }
      catch (Exception exception)
      {
        StatusText.Text = "La vérification du jeton a échoué.";
        MessageBox.Show(
          this,
          "Le jeton n’a pas pu être validé : " + exception.Message,
          "Jeton invalide",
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
      string token = TokenBox.Password.Trim();
      if (String.IsNullOrWhiteSpace(token))
      {
        StatusText.Text = "Renseignez votre jeton dans l’onglet GitHub.";
        return;
      }

      try
      {
        await RunWithWaitingAsync(
          "Chargement des dépôts GitHub…",
          async delegate
          {
            List<RepositoryItem> loadedRepositories;
            using (GitHubRepositoryClient client =
              new GitHubRepositoryClient(token))
            {
              loadedRepositories = await client.GetRepositoriesAsync();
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
                repository.UpdateSucceeded = previous.UpdateSucceeded;
              }
            }

            RepositoryCacheStore.Save(loadedRepositories);
            _repositories.Clear();
            foreach (RepositoryItem repository in loadedRepositories)
            {
              _repositories.Add(repository);
            }
            UpdateLocalPaths();
            StatusText.Text = _repositories.Count + " dépôt(s) chargé(s).";
            MainTabs.SelectedIndex = 1;
          });
      }
      catch (Exception exception)
      {
        StatusText.Text = "Le chargement des dépôts a échoué.";
        MessageBox.Show(
          this,
          "Impossible de charger les dépôts GitHub : " + exception.Message,
          "Erreur GitHub",
          MessageBoxButton.OK,
          MessageBoxImage.Error);
      }
    }

    private void BrowsePathClick(object sender, RoutedEventArgs e)
    {
      using (System.Windows.Forms.FolderBrowserDialog dialog =
        new System.Windows.Forms.FolderBrowserDialog())
      {
        dialog.Description = "Choisissez le dossier où enregistrer les dépôts.";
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

    private async Task ProcessSelectedRepositoriesAsync(bool clone)
    {
      RepositoriesGrid.CommitEdit(
        System.Windows.Controls.DataGridEditingUnit.Cell, true);
      RepositoriesGrid.CommitEdit(
        System.Windows.Controls.DataGridEditingUnit.Row, true);

      List<RepositoryItem> selected = _repositories
        .Where(repository => clone
          ? repository.CloneSelected && repository.CanClone
          : repository.UpdateSelected && repository.CanUpdate)
        .ToList();

      if (selected.Count == 0)
      {
        MessageBox.Show(
          this,
          clone
            ? "Cochez au moins un dépôt dans la colonne « À cloner »."
            : "Cochez au moins un dépôt dans la colonne « À mettre à jour ».",
          "Aucun dépôt sélectionné",
          MessageBoxButton.OK,
          MessageBoxImage.Information);
        return;
      }

      _token = TokenBox.Password.Trim();
      if (String.IsNullOrWhiteSpace(_token))
      {
        MessageBox.Show(
          this, "Renseignez votre jeton GitHub dans le premier onglet.",
          "Jeton manquant", MessageBoxButton.OK, MessageBoxImage.Warning);
        return;
      }

      string rootPath;
      try
      {
        rootPath = Path.GetFullPath(RepositoryPathBox.Text.Trim());
        if (String.IsNullOrWhiteSpace(RepositoryPathBox.Text))
        {
          throw new ArgumentException("Le dossier des dépôts est obligatoire.");
        }
      }
      catch (Exception exception)
      {
        MessageBox.Show(
          this, "Le dossier des dépôts n’est pas valide : " + exception.Message,
          "Chemin invalide", MessageBoxButton.OK, MessageBoxImage.Warning);
        return;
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

      await RunWithWaitingAsync(
        clone ? "Clonage des dépôts sélectionnés…" :
          "Mise à jour des dépôts sélectionnés…",
        async delegate
        {
          foreach (RepositoryItem repository in selected)
          {
            string destination;
            try
            {
              destination = GetRepositoryPath(rootPath, repository);
              if (clone)
              {
                if (Directory.Exists(destination) ||
                    File.Exists(destination))
                {
                  throw new IOException(
                    "Le chemin de destination existe déjà : " + destination);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                await RunGitAsync(
                  "clone -- " + QuoteArgument(repository.CloneUrl) + " " +
                  QuoteArgument(destination),
                  Path.GetDirectoryName(destination),
                  _token);
              }
              else
              {
                if (!Directory.Exists(destination) ||
                    (!Directory.Exists(Path.Combine(destination, ".git")) &&
                     !File.Exists(Path.Combine(destination, ".git"))))
                {
                  throw new DirectoryNotFoundException(
                    "Le dépôt local est introuvable : " + destination);
                }

                await RunGitAsync("pull --ff-only", destination, _token);
                repository.UpdateSucceeded = true;
              }
              completed++;
            }
            catch (Exception exception)
            {
              failures.Add(repository.FullName + " : " + exception.Message);
            }
          }
        });

      UpdateLocalPaths();
      StatusText.Text = completed + " dépôt(s) " +
        (clone ? "cloné(s)" : "mis à jour") + ".";

      if (failures.Count > 0)
      {
        MessageBox.Show(
          this,
          completed + " opération(s) réussie(s), " + failures.Count +
          " en échec :\n\n" + String.Join("\n\n", failures),
          "Opérations terminées avec des erreurs",
          MessageBoxButton.OK,
          MessageBoxImage.Warning);
      }
      else
      {
        MessageBox.Show(
          this,
          completed + " dépôt(s) " +
          (clone ? "cloné(s)" : "mis à jour") + " avec succès.",
          "Opérations terminées",
          MessageBoxButton.OK,
          MessageBoxImage.Information);
      }
    }

    private static string GetRepositoryPath(
      string rootPath, RepositoryItem repository)
    {
      string destination = Path.GetFullPath(
        Path.Combine(rootPath, repository.Owner, repository.Name));
      string rootPrefix = rootPath.TrimEnd(
        Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
        Path.DirectorySeparatorChar;
      if (!destination.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
      {
        throw new InvalidOperationException(
          "Le chemin du dépôt sort du dossier de destination.");
      }
      return destination;
    }

    private static async Task RunGitAsync(
      string arguments, string workingDirectory, string token)
    {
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
          throw new InvalidOperationException("Git n’a pas pu démarrer.");
        }

        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        await Task.Run(delegate { process.WaitForExit(); });
        string output = (await standardOutput) + (await standardError);
        if (process.ExitCode != 0)
        {
          throw new InvalidOperationException(
            "Git a quitté avec le code " + process.ExitCode + ". " +
            output.Trim());
        }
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
          "La variable d’environnement GIT_CONFIG_COUNT n’est pas valide.");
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

    private async Task RunWithWaitingAsync(string message, Func<Task> operation)
    {
      WaitingWindow waitingWindow = new WaitingWindow(message) { Owner = this };
      IsEnabled = false;
      try
      {
        waitingWindow.Show();
        await operation();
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
