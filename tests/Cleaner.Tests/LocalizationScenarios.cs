using System.Text;
using System.Text.RegularExpressions;
using Cleaner.Core;

internal static class LocalizationScenarios
{
    public static async Task Run(Func<string, Func<Task>, Task> check, DeviceInfo usb)
    {
        string original = L.Language;
        try
        {
            await check("Every supported language has a complete nonempty embedded catalog", () =>
            {
                var expected = L.GetCatalog("en").Keys.Order().ToArray();
                Assert(L.Languages.Count == 5 && expected.Length >= 100);
                foreach (string language in L.Languages)
                {
                    var catalog = L.GetCatalog(language);
                    Assert(catalog.Keys.Order().SequenceEqual(expected));
                    Assert(catalog.Values.All(s => !string.IsNullOrWhiteSpace(s)));
                }
                return Task.CompletedTask;
            });

            await check("All translated parameterized messages preserve placeholders and format successfully", () =>
            {
                foreach (var (key, english) in L.GetCatalog("en"))
                {
                    var expected = Placeholders(english);
                    int count = CompositeFormat.Parse(english).MinimumArgumentCount;
                    foreach (string language in L.Languages)
                    {
                        L.SetLanguage(language);
                        string translated = L.GetCatalog(language)[key];
                        Assert(Placeholders(translated).SequenceEqual(expected));
                        Assert(CompositeFormat.Parse(translated).MinimumArgumentCount == count);
                        object?[] args = Enumerable.Range(0, count).Select(i => (object?)$"ARG_{i}").ToArray();
                        string result = L.T(key, args);
                        for (int i = 0; i < count; i++) Assert(result.Contains($"ARG_{i}", StringComparison.Ordinal));
                    }
                }
                return Task.CompletedTask;
            });

            await check("Language normalization handles regional and unsupported Windows locales", () =>
            {
                Assert(L.Normalize("fr-FR") == "fr" && L.Normalize("DE_de") == "de");
                Assert(L.Normalize("es-MX") == "es" && L.Normalize("uk-UA") == "uk");
                Assert(L.Normalize("ja-JP") == "en" && L.Normalize(null) == "en");
                L.SetLanguage("fr-FR");
                Assert(L.Language == "fr" && L.T("Scan") == "Analyser");
                return Task.CompletedTask;
            });

            await check("Switching languages changes UI and safety text without changing eligibility or instance IDs", () =>
            {
                var disabled = usb with { InstanceId = @"USB\TEST\DISABLED", ConfigFlags = 1 };
                var active = usb with { InstanceId = @"USB\TEST\ACTIVE", IsPresent = true };
                var other = usb with { InstanceId = @"PCI\TEST\REPLACED" };
                DeviceInfo[] snapshot = [usb, disabled, active, other];
                var scanTexts = new HashSet<string>();
                var disabledTexts = new HashSet<string>();
                foreach (string language in L.Languages)
                {
                    L.SetLanguage(language);
                    scanTexts.Add(L.T("Scan"));
                    var report = ScanReport.Assess(snapshot);
                    Assert(report.Count(a => a.Eligibility.Allowed) == 1);
                    Assert(report.Single(a => a.Eligibility.Allowed).Device.InstanceId == usb.InstanceId);
                    Assert(!DevicePolicy.Check(active, snapshot).Allowed);
                    Assert(!DevicePolicy.Check(disabled, snapshot, CleanupScope.AllDisconnected).Allowed);
                    Assert(DevicePolicy.Check(other, snapshot, CleanupScope.AllDisconnected).Allowed);
                    disabledTexts.Add(DevicePolicy.Check(disabled, snapshot).Reason);
                }
                Assert(scanTexts.Count == 5 && disabledTexts.Count == 5);
                return Task.CompletedTask;
            });

            await check("Localized messages preserve literal device data including braces and quotes", () =>
            {
                const string id = "USB\\VID_TEST\\{0}\"&SERIAL";
                foreach (string language in L.Languages)
                {
                    L.SetLanguage(language);
                    Assert(L.T("UsbId", id).Contains(id, StringComparison.Ordinal));
                    Assert(L.T("ReasonChild", id, "{1}").Contains(id, StringComparison.Ordinal));
                }
                return Task.CompletedTask;
            });

            await check("Removal and audit results follow the selected language across asynchronous state checks", async () =>
            {
                foreach (string language in L.Languages)
                {
                    L.SetLanguage(language);
                    var backend = new FakeBackend([usb], []);
                    var audit = new MemoryAudit();
                    var result = await new CleanupService(backend, audit).RemoveSelectedAsync([usb]);
                    Assert(result.Single().Status == RemovalStatus.Removed);
                    Assert(result.Single().Message == L.GetCatalog(language)["RecordRemoved"]);
                    Assert(backend.Removed.SequenceEqual([usb.InstanceId]));
                    Assert(audit.Entries.Last().Message.Contains(L.T("RecordRemoved"), StringComparison.Ordinal));
                }
            });

            await check("Confirmation catalogs include explicit translated cancel and removal actions", () =>
            {
                var cancels = new HashSet<string>();
                foreach (string language in L.Languages)
                {
                    L.SetLanguage(language);
                    Assert(!string.IsNullOrWhiteSpace(L.T("ConfirmWarning")));
                    Assert(L.T("ConfirmCount", 17).Contains("17", StringComparison.Ordinal));
                    Assert(L.T("Cancel") != L.T("ConfirmRemove"));
                    cancels.Add(L.T("Cancel"));
                }
                Assert(cancels.Count == 5);
                return Task.CompletedTask;
            });
        }
        finally { L.SetLanguage(original); }
    }

    private static string[] Placeholders(string value) => Regex.Matches(value, @"\{(\d+)(?:[,:][^}]*)?\}")
        .Select(m => m.Groups[1].Value).Order().ToArray();

    private static void Assert(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Localization assertion failed.");
    }
}
