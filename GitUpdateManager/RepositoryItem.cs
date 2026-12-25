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
    private bool _updateSucceeded;
    private bool _canUpdate;
    private bool _canClone;
    private bool _forkUpdateSelected;

    [DataMember]
    public string Name { get; set; }
    [DataMember]
    public string Owner { get; set; }
    [DataMember]
    public string CloneUrl { get; set; }
    [DataMember]
    public bool IsPrivate { get; set; }
    [DataMember]
    public int? SizeKilobytes { get; set; }
    [DataMember]
    public bool IsFork { get; set; }
    [DataMember]
    public string UpstreamCloneUrl { get; set; }
    [DataMember]
    public string DefaultBranch { get; set; }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public string LocalPath { get; private set; }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public bool CanUpdate
    {
      get { return _canUpdate; }
      private set
      {
        if (_canUpdate != value)
        {
          _canUpdate = value;
          OnPropertyChanged();
        }
      }
    }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public bool CanClone
    {
      get { return _canClone; }
      private set
      {
        if (_canClone != value)
        {
          _canClone = value;
          OnPropertyChanged();
        }
      }
    }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public bool CanUpdateFork
    {
      get { return IsFork && CanUpdate; }
    }

    public string FullName
    {
      get { return Owner + "/" + Name; }
    }

    public string Visibility
    {
      get { return UiText.Get(IsPrivate ? "GitHubPrivate" : "GitHubPublic"); }
    }

    public void NotifyLocalizationChanged()
    {
      OnPropertyChanged(nameof(Visibility));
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
          if (!value)
          {
            UpdateSucceeded = false;
          }
        }
      }
    }

    [DataMember]
    public bool UpdateSucceeded
    {
      get { return _updateSucceeded; }
      set
      {
        if (_updateSucceeded != value)
        {
          _updateSucceeded = value;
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

    [DataMember]
    public bool ForkUpdateSelected
    {
      get { return _forkUpdateSelected; }
      set
      {
        if (_forkUpdateSelected != value)
        {
          _forkUpdateSelected = value;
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

      bool directoryExists =
        !String.IsNullOrEmpty(LocalPath) && System.IO.Directory.Exists(LocalPath);
      bool isGitRepository = directoryExists &&
        (System.IO.Directory.Exists(System.IO.Path.Combine(LocalPath, ".git")) ||
         System.IO.File.Exists(System.IO.Path.Combine(LocalPath, ".git")));
      CanClone = !directoryExists &&
        !String.IsNullOrEmpty(LocalPath) && !System.IO.File.Exists(LocalPath);
      CanUpdate = isGitRepository;
      OnPropertyChanged(nameof(CanUpdateFork));

      if (!CanClone && CloneSelected)
      {
        CloneSelected = false;
      }
      if (!CanUpdate && UpdateSelected)
      {
        UpdateSelected = false;
      }
      if (!CanUpdate && ForkUpdateSelected)
      {
        ForkUpdateSelected = false;
      }
      if (!CanUpdate)
      {
        UpdateSucceeded = false;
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

    [DataMember(Name = "size")]
    public int? SizeKilobytes { get; set; }

    [DataMember(Name = "fork")]
    public bool IsFork { get; set; }

    [DataMember(Name = "parent")]
    public GitHubParentRepositoryDto Parent { get; set; }

    [DataMember(Name = "owner")]
    public GitHubOwnerDto Owner { get; set; }
  }

  [DataContract]
  internal class GitHubParentRepositoryDto
  {
    [DataMember(Name = "clone_url")]
    public string CloneUrl { get; set; }

    [DataMember(Name = "default_branch")]
    public string DefaultBranch { get; set; }
  }

  [DataContract]
  internal class GitHubOwnerDto
  {
    [DataMember(Name = "login")]
    public string Login { get; set; }
  }
}
