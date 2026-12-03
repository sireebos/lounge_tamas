using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using RestaurantManager.Data;
using RestaurantManager.Models;
using RestaurantManager.Services.Infrastructure;

namespace RestaurantManager.Services;

public enum UpdateCheckStatus
{
    UpToDate,
    UpdateAvailable,
    NotPublishedOrPrivate,
    NetworkError,
    InvalidResponse
}

public class UpdateInfo
{
    public string LatestVersion { get; set; } = "";
    public string CurrentVersion { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public string ReleaseNotes { get; set; } = "";
    public bool IsMandatory { get; set; }
    public bool IsUpdateAvailable { get; set; }
    public string SourceUrl { get; set; } = "";
    public string AssetName { get; set; } = "";
    public long AssetSizeBytes { get; set; }

    public bool HasDirectInstaller => UpdateService.IsDirectInstallerUrl(DownloadUrl);
}

public class UpdateCheckResult
{
    public UpdateCheckStatus Status { get; set; }
    public string Message { get; set; } = "";
    public UpdateInfo? Update { get; set; }
    public string CheckedUrl { get; set; } = "";
    public string CurrentVersion { get; set; } = "";
}

public interface IUpdateService
{
    Task<UpdateInfo?> CheckForUpdateAsync(string? updateCheckUrl = null);
    Task<UpdateCheckResult> CheckForUpdateDetailedAsync(string? updateCheckUrl = null, CancellationToken cancellationToken = default);
    Task<string?> DownloadInstallerAsync(string downloadUrl, string version, IProgress<int>? progress = null, CancellationToken cancellationToken = default);
    bool LaunchInstallerAndExit(string installerPath, bool silent = false);
    Version GetCurrentVersion();
    string GetCurrentVersionString();
}

public class UpdateService : IUpdateService
{
    public const string DefaultUpdateUrl = BrandingSettings.DefaultGitHubUpdateUrl;
    public const string FallbackRawVersionUrl = "https://raw.githubusercontent.com/sireebos/lounge_tamas/main/version.json";
    public const string ReleasesPageUrl = "https://github.com/sireebos/lounge_tamas/releases";

    private static readonly HttpClient _httpClient = CreateHttpClient();
    private readonly ILoggerService? _logger;

    public UpdateService(ILoggerService? logger = null)
    {
        _logger = logger;
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
        var versionStr = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "2.3.3";
        client.DefaultRequestHeaders.UserAgent.Clear();
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("TamasLoungePOS", versionStr));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    public Version GetCurrentVersion()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return NormalizeVersion(v ?? new Version(2, 3, 3, 0));
    }

    public string GetCurrentVersionString()
    {
        var v = GetCurrentVersion();
        return $"{v.Major}.{v.Minor}.{v.Build}";
    }

    public static bool IsDirectInstallerUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return false;
        return uri.AbsolutePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeConfiguredUpdateUrl(string? updateCheckUrl)
    {
        if (string.IsNullOrWhiteSpace(updateCheckUrl))
            return DefaultUpdateUrl;

        var trimmed = updateCheckUrl.Trim();
        if (trimmed.Contains("tanzahost.com", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("48bb09c778e714e8182597986240d5e9", StringComparison.OrdinalIgnoreCase))
        {
            return DefaultUpdateUrl;
        }
        return trimmed;
    }

    public async Task<UpdateInfo?> CheckForUpdateAsync(string? updateCheckUrl = null)
    {
        var result = await CheckForUpdateDetailedAsync(updateCheckUrl);
        return result.Status == UpdateCheckStatus.UpdateAvailable ? result.Update : null;
    }

    public async Task<UpdateCheckResult> CheckForUpdateDetailedAsync(string? updateCheckUrl = null, CancellationToken cancellationToken = default)
    {
        var current = GetCurrentVersion();
        var currentStr = GetCurrentVersionString();
        var primaryUrl = NormalizeConfiguredUpdateUrl(updateCheckUrl);
        var candidateUrls = BuildCandidateUrls(primaryUrl);

        HttpStatusCode? lastHttpError = null;
        string? lastNetworkError = null;
        bool hadInvalidPayload = false;

        foreach (var candidateUrl in candidateUrls)
        {
            if (!Uri.TryCreate(candidateUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                continue;
            }

            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(15));

                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cts.Token);

                if (response.StatusCode == HttpStatusCode.NotFound ||
                    response.StatusCode == HttpStatusCode.Unauthorized ||
                    response.StatusCode == HttpStatusCode.Forbidden)
                {
                    lastHttpError = response.StatusCode;
                    _logger?.LogInformation("Update check at {Url} returned HTTP {Status}; trying fallback if available.", candidateUrl, (int)response.StatusCode);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    lastHttpError = response.StatusCode;
                    continue;
                }

                var json = await response.Content.ReadAsStringAsync(cts.Token);
                var parsed = ParseUpdatePayload(json, current, candidateUrl);
                if (parsed == null)
                {
                    hadInvalidPayload = true;
                    _logger?.LogWarning("Update payload from {Url} did not contain recognizable version metadata.", candidateUrl);
                    continue;
                }

                if (parsed.IsUpdateAvailable)
                {
                    return new UpdateCheckResult
                    {
                        Status = UpdateCheckStatus.UpdateAvailable,
                        Update = parsed,
                        CheckedUrl = candidateUrl,
                        CurrentVersion = currentStr,
                        Message = $"Update available: v{parsed.LatestVersion} (installed: v{currentStr})."
                    };
                }

                return new UpdateCheckResult
                {
                    Status = UpdateCheckStatus.UpToDate,
                    Update = parsed,
                    CheckedUrl = candidateUrl,
                    CurrentVersion = currentStr,
                    Message = $"Tamas Lounge POS is up to date (v{currentStr})."
                };
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                lastNetworkError = "Request timed out while contacting GitHub.";
                _logger?.LogWarning("Update check timed out for {Url}", candidateUrl);
            }
            catch (HttpRequestException ex)
            {
                lastNetworkError = ex.Message;
                _logger?.LogWarning("Update check failed for {Url}: {Message}", candidateUrl, ex.Message);
            }
            catch (Exception ex)
            {
                lastNetworkError = ex.Message;
                _logger?.LogWarning(ex, "Unexpected error during update check for {Url}", candidateUrl);
            }
        }

        if (lastHttpError == HttpStatusCode.NotFound ||
            lastHttpError == HttpStatusCode.Unauthorized ||
            lastHttpError == HttpStatusCode.Forbidden)
        {
            return new UpdateCheckResult
            {
                Status = UpdateCheckStatus.NotPublishedOrPrivate,
                CheckedUrl = primaryUrl,
                CurrentVersion = currentStr,
                Message = "No published public GitHub Release or version.json was found yet (HTTP " +
                          $"{(int)lastHttpError.Value}). Publish a Release on GitHub (and verify repo visibility is Public) to receive updates."
            };
        }

        if (hadInvalidPayload)
        {
            return new UpdateCheckResult
            {
                Status = UpdateCheckStatus.InvalidResponse,
                CheckedUrl = primaryUrl,
                CurrentVersion = currentStr,
                Message = "Update feed returned an unrecognized format. Expected GitHub Releases JSON or version.json."
            };
        }

        return new UpdateCheckResult
        {
            Status = UpdateCheckStatus.NetworkError,
            CheckedUrl = primaryUrl,
            CurrentVersion = currentStr,
            Message = string.IsNullOrWhiteSpace(lastNetworkError)
                ? "Unable to reach the update server."
                : $"Could not check for updates: {lastNetworkError}"
        };
    }

    public static UpdateInfo? ParseUpdatePayload(string json, Version currentVersion, string sourceUrl = "")
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            var normalizedCurrent = NormalizeVersion(currentVersion);
            var currentStr = $"{normalizedCurrent.Major}.{normalizedCurrent.Minor}.{normalizedCurrent.Build}";

            // Format A: GitHub Releases API (/releases/latest)
            if (root.TryGetProperty("tag_name", out _))
            {
                if (root.TryGetProperty("draft", out var draftProp) && draftProp.ValueKind == JsonValueKind.True)
                    return null;

                var tagRaw = GetStringProperty(root, "tag_name");
                if (string.IsNullOrWhiteSpace(tagRaw))
                    tagRaw = GetStringProperty(root, "name");

                if (!TryParseVersion(tagRaw, out var latestVer))
                    return null;

                var notes = GetStringProperty(root, "body");
                if (string.IsNullOrWhiteSpace(notes))
                    notes = GetStringProperty(root, "name");

                var (downloadUrl, assetName, assetSize) = SelectBestGitHubAsset(root);
                if (string.IsNullOrWhiteSpace(downloadUrl))
                    downloadUrl = GetStringProperty(root, "html_url");

                var latestStr = $"{latestVer.Major}.{latestVer.Minor}.{latestVer.Build}";
                return new UpdateInfo
                {
                    LatestVersion = latestStr,
                    CurrentVersion = currentStr,
                    DownloadUrl = downloadUrl,
                    ReleaseNotes = notes,
                    IsMandatory = false,
                    IsUpdateAvailable = latestVer > normalizedCurrent,
                    SourceUrl = sourceUrl,
                    AssetName = assetName,
                    AssetSizeBytes = assetSize
                };
            }

            // Format B: version.json manifest
            if (root.TryGetProperty("version", out _))
            {
                var verRaw = GetStringProperty(root, "version");
                if (!TryParseVersion(verRaw, out var latestVer))
                    return null;

                var downloadUrl = GetStringProperty(root, "download_url");
                var releaseNotes = GetStringProperty(root, "release_notes");
                var isMandatory = root.TryGetProperty("is_mandatory", out var mandatoryProp) &&
                                  mandatoryProp.ValueKind == JsonValueKind.True;

                var latestStr = $"{latestVer.Major}.{latestVer.Minor}.{latestVer.Build}";
                var assetName = Path.GetFileName(Uri.TryCreate(downloadUrl, UriKind.Absolute, out var u) ? u.AbsolutePath : "");

                return new UpdateInfo
                {
                    LatestVersion = latestStr,
                    CurrentVersion = currentStr,
                    DownloadUrl = downloadUrl,
                    ReleaseNotes = releaseNotes,
                    IsMandatory = isMandatory,
                    IsUpdateAvailable = latestVer > normalizedCurrent,
                    SourceUrl = sourceUrl,
                    AssetName = assetName
                };
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task<string?> DownloadInstallerAsync(
        string downloadUrl,
        string version,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsDirectInstallerUrl(downloadUrl))
            throw new InvalidOperationException("Update URL does not point directly to a Windows setup .exe installer.");

        var updatesDir = Path.Combine(Path.GetTempPath(), "TamasLoungeUpdates");
        Directory.CreateDirectory(updatesDir);

        var safeVersion = string.Concat((version ?? "latest").Where(c => char.IsLetterOrDigit(c) || c == '.'));
        if (string.IsNullOrWhiteSpace(safeVersion)) safeVersion = "latest";

        var finalPath = Path.Combine(updatesDir, $"TamasLounge_Setup_v{safeVersion}.exe");
        var tempPath = Path.Combine(updatesDir, $"TamasLounge_Setup_v{safeVersion}_{Guid.NewGuid():N}.tmp");

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromMinutes(10));

            using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1L;
            long totalRead = 0;
            int lastReported = -1;

            await using (var remoteStream = await response.Content.ReadAsStreamAsync(cts.Token))
            await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
            {
                var buffer = new byte[65536];
                int bytesRead;
                while ((bytesRead = await remoteStream.ReadAsync(buffer, 0, buffer.Length, cts.Token)) > 0)
                {
                    await fileStream.WriteAsync(buffer, 0, bytesRead, cts.Token);
                    totalRead += bytesRead;

                    if (totalBytes > 0 && progress != null)
                    {
                        int pct = (int)Math.Clamp((totalRead * 100L) / totalBytes, 0, 100);
                        if (pct != lastReported)
                        {
                            lastReported = pct;
                            progress.Report(pct);
                        }
                    }
                }
            }

            if (!IsValidExecutableFile(tempPath))
                throw new InvalidDataException("Downloaded file is not a valid Windows executable installer.");

            File.Move(tempPath, finalPath, overwrite: true);
            progress?.Report(100);
            _logger?.LogInformation("Downloaded installer v{Version} ({Bytes} bytes) to {Path}", version, totalRead, finalPath);
            return finalPath;
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    public bool LaunchInstallerAndExit(string installerPath, bool silent = false)
    {
        if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath) || !IsValidExecutableFile(installerPath))
            return false;

        try
        {
            var dbPath = RestaurantDbContext.GetDefaultDbPath();
            if (File.Exists(dbPath))
            {
                var backupsDir = Path.Combine(Path.GetDirectoryName(dbPath)!, "Backups");
                Directory.CreateDirectory(backupsDir);
                var backupPath = Path.Combine(backupsDir, $"pre_update_v{GetCurrentVersionString()}_{DateTime.Now:yyyyMMdd_HHmmss}.db");
                DatabaseRecoveryService.CreateManualBackup(dbPath, backupPath, out _);
            }

            var args = silent
                ? "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS"
                : "/CLOSEAPPLICATIONS";

            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = args,
                UseShellExecute = true
            };
            System.Diagnostics.Process.Start(psi);

            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (Application.Current.MainWindow is MainWindow mw)
                    mw.SkipExitConfirmation = true;
                Application.Current.Shutdown();
            });
            return true;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to launch installer {Path}", installerPath);
            return false;
        }
    }

    private static List<string> BuildCandidateUrls(string primaryUrl)
    {
        var candidates = new List<string> { primaryUrl };

        if (Uri.TryCreate(primaryUrl, UriKind.Absolute, out var uri) &&
            uri.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase))
        {
            var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 4 && segments[0] == "repos")
            {
                var rawFallback = $"https://raw.githubusercontent.com/{segments[1]}/{segments[2]}/main/version.json";
                if (!candidates.Contains(rawFallback, StringComparer.OrdinalIgnoreCase))
                    candidates.Add(rawFallback);
            }
        }
        else if (!candidates.Contains(FallbackRawVersionUrl, StringComparer.OrdinalIgnoreCase) &&
                 primaryUrl.Equals(DefaultUpdateUrl, StringComparison.OrdinalIgnoreCase))
        {
            candidates.Add(FallbackRawVersionUrl);
        }

        return candidates;
    }

    private static (string Url, string Name, long Size) SelectBestGitHubAsset(JsonElement root)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return ("", "", 0);

        string fallbackExeUrl = "";
        string fallbackExeName = "";
        long fallbackExeSize = 0;

        foreach (var asset in assets.EnumerateArray())
        {
            var name = GetStringProperty(asset, "name");
            var url = GetStringProperty(asset, "browser_download_url");
            long size = asset.TryGetProperty("size", out var sProp) && sProp.TryGetInt64(out var sVal) ? sVal : 0;

            if (string.IsNullOrWhiteSpace(url) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                continue;

            if (name.Contains("setup", StringComparison.OrdinalIgnoreCase))
                return (url, name, size);

            if (string.IsNullOrEmpty(fallbackExeUrl))
            {
                fallbackExeUrl = url;
                fallbackExeName = name;
                fallbackExeSize = size;
            }
        }

        return (fallbackExeUrl, fallbackExeName, fallbackExeSize);
    }

    private static string GetStringProperty(JsonElement obj, string propertyName)
    {
        if (obj.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
            return prop.GetString()?.Trim() ?? "";
        return "";
    }

    public static bool TryParseVersion(string? rawVersion, out Version parsed)
    {
        parsed = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(rawVersion)) return false;

        var clean = rawVersion.Trim();
        if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            clean = clean[1..];

        var dashIdx = clean.IndexOfAny(new[] { '-', '+' });
        if (dashIdx >= 0) clean = clean[..dashIdx];

        var parts = clean.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2) clean += ".0";

        if (!Version.TryParse(clean, out var v)) return false;
        parsed = NormalizeVersion(v);
        return true;
    }

    private static Version NormalizeVersion(Version v) =>
        new Version(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));

    private static bool IsValidExecutableFile(string filePath)
    {
        var fi = new FileInfo(filePath);
        if (!fi.Exists || fi.Length < 1024) return false;
        Span<byte> header = stackalloc byte[2];
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return fs.Read(header) == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
    }
}
