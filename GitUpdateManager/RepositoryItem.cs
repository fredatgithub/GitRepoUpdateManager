using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace GitUpdateManager
{
  [DataContract]
  public class RepositoryItem : INotifyPropertyChanged
  {
    private bool _updateSelected;
    private bool _cloneSelected;
    private DateTime? _lastUpdateSucceededAtUtc;
    private bool _canUpdate;
    private bool _canClone;
    private bool _forkUpdateSelected;
    private int? _upstreamBehindCount;
    private string _upstreamStatusError;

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
    [DataMember]
    public string UpstreamOwner { get; set; }
    [DataMember]
    public string UpstreamName { get; set; }
    [DataMember]
    public string UpstreamDefaultBranch { get; set; }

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
      get { return IsFork && _upstreamBehindCount.GetValueOrDefault() > 0; }
    }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public bool IsBehindUpstream
    {
      get { return _upstreamBehindCount.GetValueOrDefault() > 0; }
    }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public string UpstreamStatus
    {
      get
      {
        if (!IsFork || !_upstreamBehindCount.HasValue)
        {
          return UiText.Get("UpstreamStatusUnknown");
        }
        return _upstreamBehindCount.Value == 0
          ? UiText.Get("UpstreamStatusCurrent")
          : UiText.Format(
            "UpstreamStatusBehindFormat", _upstreamBehindCount.Value);
      }
    }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public string UpstreamStatusError
    {
      get { return _upstreamStatusError; }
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
      OnPropertyChanged(nameof(UpstreamStatus));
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
    public DateTime? LastUpdateSucceededAtUtc
    {
      get { return _lastUpdateSucceededAtUtc; }
      set
      {
        if (_lastUpdateSucceededAtUtc != value)
        {
          _lastUpdateSucceededAtUtc = value;
          OnPropertyChanged(nameof(UpdateSucceeded));
        }
      }
    }

    [IgnoreDataMember]
    [System.Xml.Serialization.XmlIgnore]
    public bool UpdateSucceeded
    {
      get
      {
        return _lastUpdateSucceededAtUtc.HasValue &&
          _lastUpdateSucceededAtUtc.Value.ToLocalTime().Date == DateTime.Today;
      }
      set
      {
        LastUpdateSucceededAtUtc = value ? DateTime.UtcNow : (DateTime?)null;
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
      string separator = Path.DirectorySeparatorChar.ToString();
      string root = (repositoryRoot ?? String.Empty).TrimEnd(
        Path.DirectorySeparatorChar,
        Path.AltDirectorySeparatorChar);

      if (root.Length == 0 && !String.IsNullOrWhiteSpace(repositoryRoot) &&
          Path.IsPathRooted(repositoryRoot))
      {
        root = separator;
      }

      string localPath = String.IsNullOrWhiteSpace(repositoryRoot)
        ? String.Empty
        : root + (root.Length == 0 || root.EndsWith(separator, StringComparison.Ordinal)
          ? String.Empty
          : separator) + Name;

      if (LocalPath != localPath)
      {
        LocalPath = localPath;
        OnPropertyChanged(nameof(LocalPath));
      }

      bool directoryExists =
        !String.IsNullOrEmpty(LocalPath) && Directory.Exists(LocalPath);
      bool isGitRepository = directoryExists &&
        (Directory.Exists(Path.Combine(LocalPath, ".git")) ||
         File.Exists(Path.Combine(LocalPath, ".git")));
      CanClone = !directoryExists &&
        !String.IsNullOrEmpty(LocalPath) && !File.Exists(LocalPath);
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
    }

    public void SetUpstreamStatus(int behindCount)
    {
      if (behindCount < 0)
      {
        throw new ArgumentOutOfRangeException(nameof(behindCount));
      }

      _upstreamBehindCount = behindCount;
      _upstreamStatusError = null;
      OnPropertyChanged(nameof(UpstreamStatus));
      OnPropertyChanged(nameof(UpstreamStatusError));
      OnPropertyChanged(nameof(IsBehindUpstream));
      OnPropertyChanged(nameof(CanUpdateFork));
      if (!CanUpdateFork)
      {
        ForkUpdateSelected = false;
      }
    }

    public void SetUpstreamStatusUnavailable(string error)
    {
      _upstreamBehindCount = null;
      _upstreamStatusError = error;
      OnPropertyChanged(nameof(UpstreamStatus));
      OnPropertyChanged(nameof(UpstreamStatusError));
      OnPropertyChanged(nameof(IsBehindUpstream));
      OnPropertyChanged(nameof(CanUpdateFork));
      ForkUpdateSelected = false;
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

    [DataMember(Name = "default_branch")]
    public string DefaultBranch { get; set; }

    [DataMember(Name = "parent")]
    public GitHubParentRepositoryDto Parent { get; set; }

    [DataMember(Name = "owner")]
    public GitHubOwnerDto Owner { get; set; }
  }

  [DataContract]
  internal class GitHubParentRepositoryDto
  {
    [DataMember(Name = "name")]
    public string Name { get; set; }

    [DataMember(Name = "clone_url")]
    public string CloneUrl { get; set; }

    [DataMember(Name = "default_branch")]
    public string DefaultBranch { get; set; }

    [DataMember(Name = "owner")]
    public GitHubOwnerDto Owner { get; set; }
  }

  [DataContract]
  internal class GitHubOwnerDto
  {
    [DataMember(Name = "login")]
    public string Login { get; set; }
  }

  [DataContract]
  internal class GitHubCompareDto
  {
    [DataMember(Name = "behind_by")]
    public int? BehindBy { get; set; }
  }

  [DataContract]
  internal class GitHubMergeUpstreamRequestDto
  {
    [DataMember(Name = "branch")]
    public string Branch { get; set; }
  }
}
