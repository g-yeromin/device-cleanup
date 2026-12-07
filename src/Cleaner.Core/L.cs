using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;

namespace Cleaner.Core;

public static class L
{
    public static IReadOnlyList<string> Languages { get; } = Array.AsReadOnly(new[] { "uk", "en", "fr", "de", "es" });
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Catalogs = LoadCatalogs();
    private static string _language = Normalize(CultureInfo.CurrentUICulture.Name);
    public static string Language => Volatile.Read(ref _language);

    public static string Normalize(string? language)
    {
        string code = (language ?? "").Replace('_', '-').Split('-')[0].ToLowerInvariant();
        return Languages.Contains(code) ? code : "en";
    }

    public static void SetLanguage(string? language)
    {
        string code = Normalize(language);
        var culture = CultureInfo.GetCultureInfo(code);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Volatile.Write(ref _language, code);
    }

    public static IReadOnlyDictionary<string, string> GetCatalog(string language) => Catalogs[Normalize(language)];

    public static string T(string key, params object?[] args)
    {
        string language = Language;
        string template = Catalogs[language].TryGetValue(key, out string? value) ? value
            : Catalogs["en"].GetValueOrDefault(key, key);
        return args.Length == 0 ? template : string.Format(CultureInfo.GetCultureInfo(language), template, args);
    }

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> LoadCatalogs()
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (string code in Languages)
        {
            using var stream = typeof(L).Assembly.GetManifestResourceStream($"DeviceCleanup.Localization.{code}.json")
                ?? throw new InvalidOperationException($"Missing localization resource: {code}");
            var strings = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                ?? throw new InvalidOperationException($"Invalid localization resource: {code}");
            result.Add(code, new ReadOnlyDictionary<string, string>(strings));
        }
        return new ReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>(result);
    }
}
