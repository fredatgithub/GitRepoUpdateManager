using System;
using System.Globalization;
using System.Resources;

namespace GitUpdateManager
{
  internal static class UiText
  {
    private static CultureInfo _culture = CultureInfo.GetCultureInfo("fr");

    public static CultureInfo Culture
    {
      get { return _culture; }
    }

    public static bool IsSupportedLanguage(string language)
    {
      return language == "fr" || language == "en" ||
        language == "es" || language == "de";
    }

    public static void SetLanguage(string language)
    {
      if (!IsSupportedLanguage(language))
      {
        throw new ArgumentException("Unsupported UI language.", nameof(language));
      }
      _culture = CultureInfo.GetCultureInfo(language);
    }

    public static string Get(string key)
    {
      string value = Properties.Resources.ResourceManager.GetString(key, _culture);
      if (value == null)
      {
        throw new MissingManifestResourceException(
          "Missing UI resource: " + key + " (" + _culture.Name + ").");
      }
      return value;
    }

    public static string Format(string key, params object[] arguments)
    {
      return String.Format(_culture, Get(key), arguments);
    }

    public static string Pluralize(int count, string singular, string plural)
    {
      return count == 1 ? singular : plural;
    }
  }
}
