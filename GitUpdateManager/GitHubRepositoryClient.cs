using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;

namespace GitUpdateManager
{
  internal sealed class GitHubRepositoryClient : IDisposable
  {
    private const int PageSize = 100;
    private readonly HttpClient _httpClient;

    public GitHubRepositoryClient(string token)
    {
      _httpClient = new HttpClient();
      _httpClient.BaseAddress = new Uri("https://api.github.com/");
      _httpClient.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", token);
      _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("GitRepoUpdateManager/1.0");
      _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
      _httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
    }

    public async Task TestTokenAsync()
    {
      using (HttpResponseMessage response = await _httpClient.GetAsync("user"))
      {
        if (!response.IsSuccessStatusCode)
        {
          string content = await response.Content.ReadAsStringAsync();
          throw new InvalidOperationException(
            UiText.Format(
              "GitHubResponseFormat",
              (int)response.StatusCode,
              response.ReasonPhrase,
              content));
        }
      }
    }

    internal async Task<GitHubParentRepositoryDto> GetRepositoryParentAsync(
      string owner, string repositoryName)
    {
      string uri = "repos/" + Uri.EscapeDataString(owner) + "/" +
        Uri.EscapeDataString(repositoryName);
      using (HttpResponseMessage response = await _httpClient.GetAsync(uri))
      {
        string content = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
          throw new InvalidOperationException(
            UiText.Format(
              "GitHubResponseFormat",
              (int)response.StatusCode,
              response.ReasonPhrase,
              content));
        }

        GitHubRepositoryDto repository;
        using (MemoryStream stream = new MemoryStream(
          System.Text.Encoding.UTF8.GetBytes(content)))
        {
          DataContractJsonSerializer serializer =
            new DataContractJsonSerializer(typeof(GitHubRepositoryDto));
          repository =
            (GitHubRepositoryDto)serializer.ReadObject(stream);
        }

        if (repository == null)
        {
          throw new InvalidDataException(
            UiText.Get("GitHubRepositoryIncomplete"));
        }

        return repository.Parent;
      }
    }

    public async Task<List<RepositoryItem>> GetRepositoriesAsync()
    {
      List<RepositoryItem> repositories = new List<RepositoryItem>();
      int page = 1;

      while (true)
      {
        string uri = "user/repos?per_page=" + PageSize + "&page=" + page;
        using (HttpResponseMessage response = await _httpClient.GetAsync(uri))
        {
          string content = await response.Content.ReadAsStringAsync();
          if (!response.IsSuccessStatusCode)
          {
            throw new InvalidOperationException(
              UiText.Format(
                "GitHubResponseFormat",
                (int)response.StatusCode,
                response.ReasonPhrase,
                content));
          }

          List<GitHubRepositoryDto> pageRepositories;
          using (MemoryStream stream = new MemoryStream(
            System.Text.Encoding.UTF8.GetBytes(content)))
          {
            DataContractJsonSerializer serializer =
              new DataContractJsonSerializer(typeof(List<GitHubRepositoryDto>));
            pageRepositories =
              (List<GitHubRepositoryDto>)serializer.ReadObject(stream);
          }

          if (pageRepositories == null)
          {
            throw new InvalidDataException(
              UiText.Get("GitHubRepositoriesInvalid"));
          }

          foreach (GitHubRepositoryDto repository in pageRepositories)
          {
            if (repository.Owner == null ||
                String.IsNullOrWhiteSpace(repository.Owner.Login) ||
                String.IsNullOrWhiteSpace(repository.Name) ||
                String.IsNullOrWhiteSpace(repository.CloneUrl))
            {
              throw new InvalidDataException(
                UiText.Get("GitHubRepositoryIncomplete"));
            }

            repositories.Add(new RepositoryItem
            {
              Owner = repository.Owner.Login,
              Name = repository.Name,
              CloneUrl = repository.CloneUrl,
              IsPrivate = repository.IsPrivate,
              SizeKilobytes = repository.SizeKilobytes,
              IsFork = repository.IsFork,
              UpstreamCloneUrl = repository.Parent == null
                ? null
                : repository.Parent.CloneUrl,
              DefaultBranch = repository.Parent == null
                ? null
                : repository.Parent.DefaultBranch
            });
          }

          if (pageRepositories.Count < PageSize)
          {
            return repositories;
          }
        }

        page++;
      }
    }

    public void Dispose()
    {
      _httpClient.Dispose();
    }
  }
}
