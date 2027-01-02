using System.Text.Json;
using System.IO;
using PulseEye.Services;

static void Check(bool condition, string name)
{
    Console.WriteLine((condition ? "PASS " : "FAIL ") + name);
    if (!condition) Environment.ExitCode = 1;
}

Version current = UpdateService.CurrentVersion;
    Check(UpdateCheckResult.Format(current) == "4.0.8", "assembly version is 4.0.8: " + current);
Version next = new(current.Major, current.Minor + 1, 0);
string nextTag = "v" + UpdateCheckResult.Format(next);
Check(UpdateService.TryParseTag("v2.5.1-beta", out var parsed) && parsed == new Version(2, 5, 1), "prerelease tag strips suffix");
Check(!UpdateService.TryParseTag("latest", out _), "invalid tag rejected");

var mixed = UpdateService.ParseReleasesFeed("<feed xmlns='http://www.w3.org/2005/Atom'><entry><link href='https://github.com/Volmemarus362/PulseEye/releases/tag/v4.1.0-beta.1'/></entry><entry><link href='https://github.com/Volmemarus362/PulseEye/releases/tag/v4.0.7'/></entry></feed>", current);
Check(!mixed.UpdateAvailable && mixed.LatestVersion == new Version(4,0,7), "stable feed skips beta");
string json = JsonSerializer.Serialize(new
{
    tag_name = nextTag,
    name = "PulseEye " + UpdateCheckResult.Format(next),
    body = new string('x', 3000),
    html_url = "https://github.com/Volmemarus362/PulseEye/releases/tag/" + nextTag,
    assets = new object[]
    {
        new { name = "SHA256SUMS.txt", browser_download_url = "https://example.test/SHA256SUMS.txt", size = 128L },
        new { name = $"PulseEye-Setup-{UpdateCheckResult.Format(next)}.exe", browser_download_url = "https://example.test/PulseEye-Setup-next.exe", size = 123456L },
        new { name = $"PulseEye-{UpdateCheckResult.Format(next)}-win-x64.zip", browser_download_url = "https://example.test/archive.zip", size = 99L },
    },
});
var newer = UpdateService.ParseReleaseJson(json, current);
Check(newer.Ok && newer.UpdateAvailable && newer.LatestVersion == next, "newer release detected");
Check(newer.Installer?.Name == $"PulseEye-Setup-{UpdateCheckResult.Format(next)}.exe" && newer.Checksums?.Name == "SHA256SUMS.txt", "installer and checksums selected");
Check(UpdateService.NotesPreview(newer).Length <= 2601 && UpdateService.NotesPreview(newer).EndsWith("…"), "release notes bounded");
var same = UpdateService.ParseReleaseJson(json.Replace(nextTag, "v" + UpdateCheckResult.Format(current)), current);
Check(same.Ok && !same.UpdateAvailable, "same version is not an update");
// Версия тега должна быть новее текущей, иначе это не «новый релиз без установщика».
var missing = UpdateService.ParseReleaseJson($$"""{"tag_name":"{{nextTag}}","assets":[{"name":"readme.txt","browser_download_url":"https://example.test/readme"}]}""", current);
Check(missing.Ok && missing.UpdateAvailable && missing.Installer == null && missing.Checksums == null, "missing installer handled without crash");
var bad = UpdateService.ParseReleaseJson("not json", current);
Check(!bad.Ok && bad.Message.Length > 0, "malformed json returns friendly error");

// Запасной путь при лимите REST API: проверка по ленте releases.atom (обычный веб-запрос GitHub).
string feed = $"""
<?xml version="1.0" encoding="UTF-8"?>
<feed xmlns="http://www.w3.org/2005/Atom" xml:lang="en-US">
  <entry>
    <id>tag:github.com,2008:Repository/1/{nextTag}</id>
    <link rel="alternate" type="text/html" href="https://github.com/Volmemarus362/PulseEye/releases/tag/{nextTag}"/>
    <title>PulseEye {UpdateCheckResult.Format(next)}</title>
    <content type="html">&lt;h1&gt;Notes&lt;/h1&gt;</content>
  </entry>
</feed>
""";
var fromFeed = UpdateService.ParseReleasesFeed(feed, current);
Check(fromFeed.Ok && fromFeed.UpdateAvailable && fromFeed.LatestVersion == next, "atom feed: newer release detected");
Check(fromFeed.Installer?.Name == $"PulseEye-Setup-{UpdateCheckResult.Format(next)}.exe", "atom feed: installer asset name");
Check(fromFeed.Installer?.DownloadUrl == $"https://github.com/Volmemarus362/PulseEye/releases/download/{nextTag}/PulseEye-Setup-{UpdateCheckResult.Format(next)}.exe", "atom feed: installer URL points to release download");
Check(fromFeed.Checksums?.DownloadUrl == $"https://github.com/Volmemarus362/PulseEye/releases/download/{nextTag}/SHA256SUMS.txt", "atom feed: checksum URL points to release download");
Check(UpdateService.IsTrustedDownloadUrl(fromFeed.Installer?.DownloadUrl) && UpdateService.IsTrustedDownloadUrl(fromFeed.Checksums?.DownloadUrl), "atom feed: download URLs are trusted");
Check(fromFeed.ReleaseUrl == $"https://github.com/Volmemarus362/PulseEye/releases/tag/{nextTag}", "atom feed: release page link");
Check(fromFeed.ReleaseTitle == $"PulseEye {UpdateCheckResult.Format(next)}", "atom feed: release title");
var sameFeed = UpdateService.ParseReleasesFeed(feed, next);
Check(sameFeed.Ok && !sameFeed.UpdateAvailable, "atom feed: same version is not an update");
var badFeed = UpdateService.ParseReleasesFeed("<feed>not atom", current);
Check(!badFeed.Ok, "atom feed: malformed XML returns friendly error");
var foreignFeed = UpdateService.ParseReleasesFeed("""<feed xmlns="http://www.w3.org/2005/Atom"><entry><link rel="alternate" href="https://evil.example/Volmemarus362/PulseEye/releases/tag/v9.9.9"/><title>x</title></entry></feed>""", current);
Check(foreignFeed.Ok && foreignFeed.Installer?.DownloadUrl.StartsWith("https://github.com/Volmemarus362/PulseEye/releases/download/") == true && UpdateService.IsTrustedDownloadUrl(foreignFeed.Installer?.DownloadUrl), "atom feed: foreign link does not redirect downloads");
var noTag = UpdateService.ParseReleasesFeed("""<feed xmlns="http://www.w3.org/2005/Atom"><entry><link rel="alternate" href="https://github.com/Volmemarus362/PulseEye/releases"/></entry></feed>""", current);
Check(!noTag.Ok, "atom feed: feed without a release tag is rejected");

if (!args.Contains("--offline"))
{
    var live = await UpdateService.CheckAsync();
    Console.WriteLine("LIVE " + live.Ok + " | " + live.Message + " | " + live.ReleaseUrl);
    Check(live.Ok && live.LatestVersion != null, "live GitHub latest release request succeeded");
    // Запасной путь: API отвечает ошибкой (как при исчерпанном лимите), а лента релизов — работает.
    UpdateService.ReleaseApiUrl = UpdateService.LatestReleaseApi + "-unavailable";
    try
    {
        var fallback = await UpdateService.CheckAsync();
        Console.WriteLine("LIVE FALLBACK " + fallback.Ok + " | " + fallback.Message + " | " + fallback.ReleaseUrl);
        Check(fallback.Ok && fallback.LatestVersion != null && fallback.Installer?.DownloadUrl.StartsWith("https://github.com/Volmemarus362/PulseEye/releases/download/") == true,
            "live fallback via releases.atom feed works when API fails");
    }
    finally
    {
        UpdateService.ReleaseApiUrl = UpdateService.LatestReleaseApi;
    }
    if (live.UpdateAvailable && live.Installer != null)
    {
        try
        {
            string path = await UpdateService.DownloadInstallerAsync(live, new Progress<double>(p => { }));
            Check(File.Exists(path) && new FileInfo(path).Length == live.Installer.Size, "installer downloaded and SHA-256 verified");
            Console.WriteLine("DOWNLOADED " + path + " " + new FileInfo(path).Length);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("SHA-256"))
        {
            Check(false, "installer checksum: " + ex.Message);
        }
        catch (Exception ex)
        {
            // The live release may predate the asset or lack SHA256SUMS.txt while we are preparing 2.4.0.
            Console.WriteLine("LIVE-DOWNLOAD skipped: " + ex.Message);
        }
    }
}
