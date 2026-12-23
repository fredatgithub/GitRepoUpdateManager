using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace GitUpdateManager
{
  [DataContract]
  public class RepositoryItem : INotifyPropertyChanged
  {
    private bool _updateSelected;
    private bool _cloneSelected;

    [DataMember]
    public string Name { get; set; }
    [DataMember]
    public string Owner { get; set; }
    [DataMember]
    public string CloneUrl { get; set; }
    [DataMember]
    public bool IsPrivate { get; set; }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public string LocalPath { get; private set; }

    public string FullName
    {
      get { return Owner + "/" + Name; }
    }

    public string Visibility
    {
      get { return IsPrivate ? "Privé" : "Public"; }
    }

    [DataMember]
    public bool UpdateSelected
    {
      get { return _updateSelected; }
      set
      {
        if (_updateSelected != value)
        {
          _updateSelected = value;
          OnPropertyChanged();
        }
      }
    }

    [DataMember]
    public bool CloneSelected
    {
      get { return _cloneSelected; }
      set
      {
        if (_cloneSelected != value)
        {
          _cloneSelected = value;
          OnPropertyChanged();
        }
      }
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public void UpdateLocalPath(string repositoryRoot)
    {
      string separator = System.IO.Path.DirectorySeparatorChar.ToString();
      string root = (repositoryRoot ?? String.Empty).TrimEnd(
        System.IO.Path.DirectorySeparatorChar,
        System.IO.Path.AltDirectorySeparatorChar);

      if (root.Length == 0 && !String.IsNullOrWhiteSpace(repositoryRoot) &&
          System.IO.Path.IsPathRooted(repositoryRoot))
      {
        root = separator;
      }

      string localPath = String.IsNullOrWhiteSpace(repositoryRoot)
        ? String.Empty
        : root + (root.Length == 0 || root.EndsWith(separator, StringComparison.Ordinal)
          ? String.Empty
          : separator) + Owner + separator + Name;

      if (LocalPath != localPath)
      {
        LocalPath = localPath;
        OnPropertyChanged(nameof(LocalPath));
      }
    }

    private void OnPropertyChanged([CallerMemberName] string propertyName = null)
    {
      PropertyChangedEventHandler handler = PropertyChanged;
      if (handler != null)
      {
        handler(this, new PropertyChangedEventArgs(propertyName));
      }
    }
  }

  [DataContract]
  internal class GitHubRepositoryDto
  {
    [DataMember(Name = "name")]
    public string Name { get; set; }

    [DataMember(Name = "clone_url")]
    public string CloneUrl { get; set; }

    [DataMember(Name = "private")]
    public bool IsPrivate { get; set; }

    [DataMember(Name = "owner")]
    public GitHubOwnerDto Owner { get; set; }
  }

  [DataContract]
  internal class GitHubOwnerDto
  {
    [DataMember(Name = "login")]
    public string Login { get; set; }
  }
}
