using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using BitchManager.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>
/// GitHub release auto-updater. The Mac app checks kookly/BitchManager for a .app bundle; the Windows
/// build checks this port's repository for a release with a Windows .exe, then swaps the running exe and relaunches.
/// </summary>
public sealed partial class BitchBoyEngine
{
    public const string UpdateRepo = "kingof9x/BitchManager";

    [ObservableProperty] private bool _isCheckingForUpdates;
    [ObservableProperty] private bool _updateAvailable;
    [ObservableProperty] private GitHubReleaseInfo? _latestRelease;
    [ObservableProperty] private bool _showUpdateModal;
    [ObservableProperty] private bool _isDownloadingUpdate;
    [ObservableProperty] private double _updateDownloadProgress;
    [ObservableProperty] private string _updateStatusMessage = "";
    [ObservableProperty] private string? _updateError;
    [ObservableProperty] private DateTime? _lastUpdateCheckDate;
    [ObservableProperty] private bool _showUpToDateNotice;
    [ObservableProperty] private string _updateCheckResultNotice = "";
    private CancellationTokenSource? _downloadCts;

    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        h.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
        h.DefaultRequestHeaders.Add("User-Agent", "BitchManagerWindows/3.0.0");
        return h;
    }

    public static bool IsVersionNewer(string candidate, string current)
    {
        static int[] Parts(string v) => v.Trim('v', 'V', ' ', '\t', '\r', '\n').Split('.')
            .Select(p => int.TryParse(p, out var n) ? (int?)n : null).Where(n => n != null).Select(n => n!.Value).ToArray();
        var c = Parts(candidate);
        var cur = Parts(current);
        for (var i = 0; i < Math.Max(c.Length, cur.Length); i++)
        {
            var a = i < c.Length ? c[i] : 0;
            var b = i < cur.Length ? cur[i] : 0;
            if (a > b) return true;
            if (a < b) return false;
        }
        return false;
    }

    public async void CheckForUpdates(bool silent = false, bool showModalIfCurrent = false)
    {
        if (IsCheckingForUpdates) return;
        IsCheckingForUpdates = true;
        UpdateError = null;
        try
        {
            using var resp = await Http.GetAsync($"https://api.github.com/repos/{UpdateRepo}/releases/latest");
            LastUpdateCheckDate = DateTime.Now;
            if ((int)resp.StatusCode == 404)
            {
                UpdateAvailable = false;
                if (showModalIfCurrent || !silent)
                {
                    UpdateCheckResultNotice = $"Connected to GitHub! You're on v{CurrentAppVersion}. No Windows release published yet on {UpdateRepo}.";
                    ShowUpToDateNotice = true;
                }
                return;
            }
            if (!resp.IsSuccessStatusCode)
            {
                if (!silent)
                {
                    UpdateCheckResultNotice = $"GitHub returned status code {(int)resp.StatusCode}.";
                    ShowUpToDateNotice = true;
                }
                return;
            }
            var json = await resp.Content.ReadAsStringAsync();
            var release = JsonSerializer.Deserialize<GitHubReleaseInfo>(json);
            if (release == null) throw new JsonException();
            LatestRelease = release;
            if (IsVersionNewer(release.TagName, CurrentAppVersion))
            {
                UpdateAvailable = true;
                ShowUpdateModal = true;
                Play(SoundEffect.HardwareConnected);
            }
            else
            {
                UpdateAvailable = false;
                if (showModalIfCurrent || !silent)
                {
                    UpdateCheckResultNotice = $"BitchManager v{CurrentAppVersion} is currently the latest version!";
                    ShowUpToDateNotice = true;
                }
            }
        }
        catch (JsonException)
        {
            if (!silent)
            {
                UpdateCheckResultNotice = "Failed to parse GitHub release info.";
                ShowUpToDateNotice = true;
            }
        }
        catch (Exception ex)
        {
            LastUpdateCheckDate = DateTime.Now;
            if (!silent)
            {
                UpdateError = $"Network notice: {ex.Message}";
                UpdateCheckResultNotice = $"GitHub check: {ex.Message}";
                ShowUpToDateNotice = true;
            }
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    public void SimulateGitHubUpdateForTesting()
    {
        LatestRelease = new GitHubReleaseInfo
        {
            Id = 999999,
            TagName = "v3.0.0",
            Name = "BitchManager v3.0.0 // Mapping & Show Control Release",
            Body = "### BitchManager v3.0.0 Release Notes\n" +
                   "- **Right-Click Mapping Editor**: View and edit any key, fader, or knob's mapping, LED feedback, and action assignment.\n" +
                   "- **Show Control Engines**: Per-key OSC, MIDI Show Control, Art-Net 4, and sACN (E1.31) output.\n" +
                   "- **Undo / Redo & Copy / Paste**: Full undo history plus copy, paste, and duplicate for control configs and LED colors.\n" +
                   "- **Hardware MIDI Isolation**: Per-section mute switches, quick scenario profiles, and live packet counters.\n" +
                   "- **Creator Card**: Click the TAYLOR FOSSEN badge to say hi (and buy me a coffee ).",
            HtmlURL = $"https://github.com/{UpdateRepo}/releases",
            PublishedAt = "2026-10-24T12:00:00Z",
            Assets = new() { new GitHubReleaseAsset { Id = 101, Name = "BitchManager.exe", BrowserDownloadURL = $"https://github.com/{UpdateRepo}/releases", Size = 14_850_000 } },
        };
        UpdateAvailable = true;
        ShowUpdateModal = true;
        Play(SoundEffect.HardwareConnected);
    }

    public void CancelUpdateDownload()
    {
        _downloadCts?.Cancel();
        _downloadCts = null;
        IsDownloadingUpdate = false;
        UpdateStatusMessage = "";
        UpdateDownloadProgress = 0.0;
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    public async void InstallUpdateFromGitHub()
    {
        var release = LatestRelease;
        if (release == null) return;
        if (release.Id == 999999)
        {
            IsDownloadingUpdate = true;
            UpdateError = null;
            UpdateDownloadProgress = 0.05;
            UpdateStatusMessage = "Testing update UI: Simulating package download...";
            for (var step = 1; step <= 10; step++)
            {
                await Task.Delay(220);
                if (!IsDownloadingUpdate) return;
                UpdateDownloadProgress = Math.Min(1.0, step * 0.12);
                if (step < 5) UpdateStatusMessage = $"Simulating download of BitchManager.exe ({(int)(UpdateDownloadProgress * 100)}%)...";
                else if (step < 8) UpdateStatusMessage = "Simulating package verification...";
                else
                {
                    UpdateDownloadProgress = 1.0;
                    UpdateStatusMessage = "Simulation complete! Real GitHub update will auto-restart the app.";
                    await Task.Delay(1600);
                    IsDownloadingUpdate = false;
                    ShowUpdateModal = false;
                    UpdateCheckResultNotice = "Update simulation completed successfully!";
                    ShowUpToDateNotice = true;
                    return;
                }
            }
            return;
        }

        var asset = release.BestAsset;
        if (asset == null || !asset.BrowserDownloadURL.StartsWith("http"))
        {
            OpenUrl(release.HtmlURL);
            return;
        }

        IsDownloadingUpdate = true;
        UpdateError = null;
        UpdateDownloadProgress = 0.05;
        UpdateStatusMessage = $"Connecting to GitHub & downloading {asset.Name}...";
        var tempBase = Path.Combine(Path.GetTempPath(), $"BitchManager_Update_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempBase);
        var assetFile = Path.GetFileName(asset.Name);
        var dest = Path.Combine(tempBase, string.IsNullOrWhiteSpace(assetFile) ? "BitchManager_update.bin" : assetFile);
        _downloadCts = new CancellationTokenSource();
        try
        {
            using var dl = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            dl.DefaultRequestHeaders.Add("User-Agent", "BitchManagerWindows/3.0.0");
            using var resp = await dl.GetAsync(asset.BrowserDownloadURL, HttpCompletionOption.ResponseHeadersRead, _downloadCts.Token);
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? asset.Size;
            await using (var src = await resp.Content.ReadAsStreamAsync(_downloadCts.Token))
            await using (var fs = File.Create(dest))
            {
                var buf = new byte[81920];
                long got = 0;
                int n;
                while ((n = await src.ReadAsync(buf, _downloadCts.Token)) > 0)
                {
                    await fs.WriteAsync(buf.AsMemory(0, n), _downloadCts.Token);
                    got += n;
                    if (total > 0) UpdateDownloadProgress = 0.05 + 0.65 * got / total;
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            IsDownloadingUpdate = false;
            UpdateError = $"Download failed: {ex.Message}";
            UpdateStatusMessage = "";
            return;
        }

        UpdateDownloadProgress = 0.70;
        string? newExe = null;
        if (dest.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) newExe = dest;
        else if (dest.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            UpdateStatusMessage = "Extracting update package...";
            var outDir = Path.Combine(tempBase, "Extracted");
            try
            {
                await Task.Run(() => System.IO.Compression.ZipFile.ExtractToDirectory(dest, outDir));
                newExe = Directory.EnumerateFiles(outDir, "BitchManager*.exe", SearchOption.AllDirectories).FirstOrDefault();
            }
            catch { }
        }
        var currentExe = Environment.ProcessPath;
        // Never swap a host that isn't this app's own exe (e.g. dotnet.exe when run as "dotnet BitchManager.dll").
        if (currentExe != null && !Path.GetFileName(currentExe).StartsWith("BitchManager", StringComparison.OrdinalIgnoreCase))
            currentExe = null;
        if (newExe == null || currentExe == null)
        {
            IsDownloadingUpdate = false;
            OpenUrl(release.HtmlURL);
            UpdateError = "The release asset did not contain an installable BitchManager.exe. Opening GitHub release page.";
            return;
        }

        UpdateDownloadProgress = 0.95;
        UpdateStatusMessage = "Installing update & relaunching BitchManager...";
        var pid = Environment.ProcessId;
        var script = Path.Combine(tempBase, "bitchmanager_update.cmd");
        // Paths reach the script through environment variables, not its text: cmd reads .cmd files in the
        // OEM code page (non-ASCII user folders would break) and would expand any % in a literal path.
        try
        {
            File.WriteAllText(script,
                "@echo off\r\n" +
                ":wait\r\n" +
                "tasklist /FI \"PID eq %BM_PID%\" | find \"%BM_PID%\" >nul && (ping -n 2 127.0.0.1 >nul & goto wait)\r\n" +
                "set BM_TRIES=0\r\n" +
                ":copy\r\n" +
                "copy /Y \"%BM_NEW%\" \"%BM_TARGET%\" >nul && goto launch\r\n" +
                "set /a BM_TRIES+=1\r\n" +
                "if %BM_TRIES% LSS 10 (ping -n 2 127.0.0.1 >nul & goto copy)\r\n" +
                ":launch\r\n" +
                "start \"\" \"%BM_TARGET%\"\r\n" +
                "ping -n 3 127.0.0.1 >nul\r\n" +
                "rmdir /S /Q \"%BM_TEMP%\"\r\n",
                System.Text.Encoding.ASCII);
            var psi = new ProcessStartInfo("cmd.exe", $"/c \"\"{script}\"\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetTempPath(),
            };
            psi.Environment["BM_PID"] = pid.ToString();
            psi.Environment["BM_NEW"] = newExe;
            psi.Environment["BM_TARGET"] = currentExe;
            psi.Environment["BM_TEMP"] = tempBase;
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            IsDownloadingUpdate = false;
            UpdateStatusMessage = "";
            UpdateError = $"Could not start the updater: {ex.Message}";
            return;
        }
        After(300, () => System.Windows.Application.Current.Shutdown());
    }
}
