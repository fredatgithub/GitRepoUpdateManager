using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Serialization;

namespace GitUpdateManager
{
  [XmlRoot("RepositorySettings")]
  public class RepositorySettings
  {
    public string Language { get; set; }
    public string RepositoryPath { get; set; }
    public RepositoryItem[] Repositories { get; set; }
    public double WindowWidth { get; set; }
    public double WindowHeight { get; set; }
    public double WindowLeft { get; set; }
    public double WindowTop { get; set; }
    public string SavedWindowState { get; set; }
  }

  internal static class RepositorySettingsStore
  {
    private static readonly string ApplicationDirectory =
      AppDomain.CurrentDomain.BaseDirectory;

    public static string DefaultRepositoryPath
    {
      get
      {
        return Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
          "GitRepositories");
      }
    }

    public static RepositorySettings Load()
    {
      string path = Path.Combine(ApplicationDirectory, "repositories.xml");
      if (!File.Exists(path))
      {
        return new RepositorySettings
        {
          Language = "fr",
          RepositoryPath = DefaultRepositoryPath,
          Repositories = new RepositoryItem[0]
        };
      }

      XmlSerializer serializer = new XmlSerializer(typeof(RepositorySettings));
      using (FileStream stream = File.OpenRead(path))
      {
        return (RepositorySettings)serializer.Deserialize(stream);
      }
    }

    public static void Save(RepositorySettings settings)
    {
      string path = Path.Combine(ApplicationDirectory, "repositories.xml");
      XmlSerializer serializer = new XmlSerializer(typeof(RepositorySettings));
      using (FileStream stream = File.Create(path))
      {
        serializer.Serialize(stream, settings);
      }
    }

    public static string LoadToken()
    {
      string path = Path.Combine(ApplicationDirectory, "tokent.txt");
      if (!File.Exists(path))
      {
        return null;
      }

      byte[] encrypted = Convert.FromBase64String(File.ReadAllText(path, Encoding.UTF8));
      byte[] token = ProtectedData.Unprotect(
        encrypted, null, DataProtectionScope.CurrentUser);
      return Encoding.UTF8.GetString(token);
    }

    public static void SaveToken(string token)
    {
      byte[] clearText = Encoding.UTF8.GetBytes(token);
      byte[] encrypted = ProtectedData.Protect(
        clearText, null, DataProtectionScope.CurrentUser);
      string path = Path.Combine(ApplicationDirectory, "tokent.txt");
      File.WriteAllText(path, Convert.ToBase64String(encrypted), Encoding.UTF8);
    }
  }
}
