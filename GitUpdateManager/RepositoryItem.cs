using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace GitUpdateManager
{
  public class RepositoryItem : INotifyPropertyChanged
  {
    private bool _updateSelected;
    private bool _cloneSelected;

    public string Name { get; set; }
    public string Owner { get; set; }
    public string CloneUrl { get; set; }
    public bool IsPrivate { get; set; }

    public string FullName
    {
      get { return Owner + "/" + Name; }
    }

    public string Visibility
    {
      get { return IsPrivate ? "Privé" : "Public"; }
    }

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
