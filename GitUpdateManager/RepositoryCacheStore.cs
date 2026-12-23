using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;

namespace GitUpdateManager
{
  internal static class RepositoryCacheStore
  {
    private static readonly string CachePath = Path.Combine(
      AppDomain.CurrentDomain.BaseDirectory, "repositories.json");

    public static bool Exists
    {
      get { return File.Exists(CachePath); }
    }

    public static List<RepositoryItem> Load()
    {
      if (!Exists)
      {
        return new List<RepositoryItem>();
      }

      DataContractJsonSerializer serializer =
        new DataContractJsonSerializer(typeof(List<RepositoryItem>));
      using (FileStream stream = File.OpenRead(CachePath))
      {
        List<RepositoryItem> repositories =
          (List<RepositoryItem>)serializer.ReadObject(stream);
        if (repositories == null)
        {
          throw new InvalidDataException(
            "Le fichier repositories.json ne contient pas une liste de dépôts.");
        }
        return repositories;
      }
    }

    public static void Save(IEnumerable<RepositoryItem> repositories)
    {
      DataContractJsonSerializer serializer =
        new DataContractJsonSerializer(typeof(List<RepositoryItem>));
      List<RepositoryItem> repositoryList = new List<RepositoryItem>(repositories);
      using (FileStream stream = File.Create(CachePath))
      {
        serializer.WriteObject(stream, repositoryList);
      }
    }
  }
}
