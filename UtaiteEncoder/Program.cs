using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace UtaiteEncoder;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
            .StartWithClassicDesktopLifetime(args);
}

internal sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Resources["SystemAccentColor"] = Color.Parse("#E8752A");
        Resources["SystemAccentColorLight1"] = Color.Parse("#F08A45");
        Resources["SystemAccentColorDark1"] = Color.Parse("#C85F1D");
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes
            .IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}

internal sealed class Settings
{
    public string Video { get; set; } = "";
    public string Wav { get; set; } = "";
    public string OutDir { get; set; } = "";
    public bool Yt { get; set; } = true;
    public bool Up { get; set; } = true;
    public bool Nico { get; set; } = true;
    public bool X { get; set; }
    public bool Triple { get; set; }
    public int CenterSaturation { get; set; } = 100;
    public int SideSaturation { get; set; } = 45;
    public bool Loud { get; set; } = true;
    public bool Hw { get; set; } = true;
    public int Offset { get; set; }
}

internal sealed class MainWindow : Window
{
    private readonly TextBox _videoBox = new(), _wavBox = new(), _outBox = new(), _log = new();
    private readonly CheckBox _yt = new(), _up = new(), _nico = new(), _x = new(),
        _triple = new(), _loud = new(), _hw = new();
    private readonly NumericUpDown _offset = new(), _centerSaturation = new(), _sideSaturation = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _detectBtn = new(), _previewBtn = new(), _runBtn = new(), _cancelBtn = new(), _openBtn = new();
    private bool _busy;
    private bool _cancelRequested;
    private bool _settingsSaveWarned;
    private Process? _activeProcess;
    private readonly string _ffmpeg, _ffprobe, _settingsPath;
    private static readonly bool IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
    private static readonly bool IsMac = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
    private static readonly string[] ImageExt = { ".png", ".jpg", ".jpeg" };
    private static readonly string[] AudioExt = { ".wav", ".flac", ".aiff", ".aif" };
    private static readonly string[] VideoExt = { ".mp4", ".mov", ".mkv", ".avi", ".webm" };

    public MainWindow()
    {
        _ffmpeg = FindTool("ffmpeg") ?? "";
        _ffprobe = FindTool("ffprobe") ?? "";
        _settingsPath = Path.Combine(AppContext.BaseDirectory, "UtaiteEncoder.settings.json");

        Title = "歌ってみた投稿用エンコーダー";
        try
        {
            using var stream = System.Reflection.Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("UtaiteEncoder.logo.png");
            if (stream is not null) Icon = new Avalonia.Controls.WindowIcon(stream);
        }
        catch { }
        Width = 680; Height = 780;
        Background = new SolidColorBrush(Color.Parse("#FFF7ED"));
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) => e.DragEffects = DragDropEffects.Copy);
        AddHandler(DragDrop.DropEvent, OnDrop);

        var root = new StackPanel { Margin = new Thickness(18), Spacing = 8 };
        root.Children.Add(new TextBlock
        {
            Text = "歌ってみた投稿用エンコーダー",
            FontSize = 17, FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#4A3220"))
        });
        root.Children.Add(new TextBlock
        {
            Text = "動画とWAVを選んで、投稿用に書き出そう",
            FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#8A7360")),
            Margin = new Thickness(0, 0, 0, 4)
        });
        root.Children.Add(Row("動画/画像", _videoBox, async () => await PickFileAsync(_videoBox,
            new FilePickerFileType("動画/画像")
            { Patterns = new[] { "*.mp4", "*.mov", "*.mkv", "*.avi", "*.webm", "*.png", "*.jpg", "*.jpeg" } })));
        root.Children.Add(Row("音声WAV", _wavBox, async () => await PickFileAsync(_wavBox,
            new FilePickerFileType("音声") { Patterns = new[] { "*.wav", "*.flac", "*.aiff" } })));
        _outBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            IsWindows ? "Videos" : "Movies");
        root.Children.Add(Row("出力フォルダ", _outBox, PickFolderAsync));

        root.Children.Add(new TextBlock
        {
            Text = "動画とWAVをまとめてこの画面にドラッグ&ドロップしてもOK",
            Foreground = Brushes.Gray, Margin = new Thickness(96, 0, 0, 0)
        });

        AddCheck(root, _yt, "YouTube用 MP4 (H.264 / AAC 384kbps 48kHz)");
        AddCheck(root, _up, "  1440pにアップスケール（YouTube向け）");
        AddCheck(root, _nico, "ニコニコ用 MKV (H.264 / FLAC無圧縮 → 高音質生成条件)");
        AddCheck(root, _x, "X用 MP4 (最大1080p / H.264 / AAC 192kbps 48kHz)");
        _x.IsChecked = false;
        AddCheck(root, _triple, "縦3段レイアウト（同じ映像を上下・中央に並べる）");
        _triple.IsChecked = false;
        var saturationRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Margin = new Thickness(120, 0, 0, 0)
        };
        saturationRow.Children.Add(new TextBlock
        {
            Text = "彩度  上下", VerticalAlignment = VerticalAlignment.Center
        });
        _sideSaturation.Minimum = 0; _sideSaturation.Maximum = 200;
        _sideSaturation.Increment = 5; _sideSaturation.Width = 130;
        _sideSaturation.FormatString = "0";
        _sideSaturation.Value = 45;
        saturationRow.Children.Add(_sideSaturation);
        saturationRow.Children.Add(new TextBlock
        {
            Text = "%  中央", VerticalAlignment = VerticalAlignment.Center
        });
        _centerSaturation.Minimum = 0; _centerSaturation.Maximum = 200;
        _centerSaturation.Increment = 5; _centerSaturation.Width = 130;
        _centerSaturation.FormatString = "0";
        _centerSaturation.Value = 100;
        saturationRow.Children.Add(_centerSaturation);
        saturationRow.Children.Add(new TextBlock
        {
            Text = "%", VerticalAlignment = VerticalAlignment.Center
        });
        root.Children.Add(saturationRow);
        AddCheck(root, _loud, "ラウドネスを -14 LUFS / -1.5 dBTP に正規化");
        AddCheck(root, _hw, IsWindows
            ? "CUDA (NVENC) で高速エンコード (画質優先ならOFFでCPU)"
            : IsMac
                ? "VideoToolboxで高速エンコード (画質優先ならOFFでCPU)"
                : "ハードウェアエンコード (画質優先ならOFFでCPU)");

        var offsetRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Margin = new Thickness(96, 4, 0, 0)
        };
        offsetRow.Children.Add(new TextBlock
        {
            Text = "頭出し調整 (ms) 正=遅らせる 負=切る",
            VerticalAlignment = VerticalAlignment.Center
        });
        _offset.Minimum = -60000; _offset.Maximum = 60000; _offset.Increment = 10;
        _offset.Width = 110; _offset.Value = 0;
        offsetRow.Children.Add(_offset);
        _detectBtn.Content = "自動検出";
        _detectBtn.Click += async (_, _) => await DetectAsync();
        offsetRow.Children.Add(_detectBtn);
        root.Children.Add(offsetRow);

        _progress.Minimum = 0; _progress.Maximum = 100; _progress.Height = 8;
        _progress.Foreground = new SolidColorBrush(Color.Parse("#2AA198"));
        root.Children.Add(_progress);

        _log.IsReadOnly = true; _log.AcceptsReturn = true; _log.Height = 110;
        _log.FontFamily = new FontFamily("Consolas, Menlo, monospace");
        _log.FontSize = 12;
        _log.Background = Brushes.White;
        _log.CornerRadius = new CornerRadius(8);
        _log.Foreground = new SolidColorBrush(Color.Parse("#555555"));
        _log.TextWrapping = TextWrapping.Wrap;
        root.Children.Add(_log);

        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _previewBtn.Content = "確認用15秒プレビュー";
        _previewBtn.Padding = new Thickness(14, 8);
        _previewBtn.CornerRadius = new CornerRadius(10);
        _previewBtn.Click += async (_, _) => await EncodeAsync(true);
        _runBtn.Content = "エンコード開始";
        _runBtn.Background = new SolidColorBrush(Color.Parse("#E67E22"));
        _runBtn.CornerRadius = new CornerRadius(10);
        _runBtn.Foreground = Brushes.White;
        _runBtn.FontWeight = FontWeight.Bold;
        _runBtn.Padding = new Thickness(22, 8);
        _runBtn.Click += async (_, _) => await EncodeAsync(false);
        _cancelBtn.Content = "キャンセル";
        _cancelBtn.Padding = new Thickness(14, 8);
        _cancelBtn.CornerRadius = new CornerRadius(10);
        _cancelBtn.IsEnabled = false;
        _cancelBtn.Click += (_, _) => RequestCancel();
        _openBtn.Content = "出力フォルダを開く";
        _openBtn.Padding = new Thickness(14, 8);
        _openBtn.CornerRadius = new CornerRadius(10);
        _openBtn.Click += (_, _) => OpenFolder(_outBox.Text ?? "");
        btnRow.Children.Add(_previewBtn);
        btnRow.Children.Add(_runBtn);
        btnRow.Children.Add(_cancelBtn);
        btnRow.Children.Add(_openBtn);
        root.Children.Add(btnRow);

        Content = root;
        LoadSettings();
        Closing += (_, e) =>
        {
            SaveSettings();
            if (!_busy) return;
            e.Cancel = true;
            RequestCancel();
            Log("処理をキャンセルしています。終わってから閉じてください");
        };
        Opened += async (_, _) =>
        {
            if (_ffmpeg == "" || _ffprobe == "")
            {
                await ShowMessageAsync("ffmpeg が見つかりません。\n\n"
                    + (IsWindows ? "PowerShellで: winget install Gyan.FFmpeg"
                       : IsMac ? "ターミナルで: brew install ffmpeg"
                       : "ffmpeg をインストールしてください"));
                Close();
            }
        };
    }

    private StackPanel Row(string label, TextBox box, Func<Task> onBrowse)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(new TextBlock
        {
            Text = label, Width = 90, VerticalAlignment = VerticalAlignment.Center
        });
        box.Width = 430;
        row.Children.Add(box);
        var b = new Button { Content = "参照" };
        b.Click += async (_, _) => await onBrowse();
        row.Children.Add(b);
        return row;
    }

    private static void AddCheck(StackPanel root, CheckBox c, string text)
    {
        c.Content = text; c.IsChecked = true;
        c.Margin = new Thickness(96, 0, 0, 0);
        root.Children.Add(c);
    }

    private async Task PickFileAsync(TextBox box, FilePickerFileType type)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new[] { type, FilePickerFileTypes.All }
        });
        if (files.Count > 0) box.Text = files[0].Path.LocalPath;
    }

    private async Task PickFolderAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions { AllowMultiple = false });
        if (folders.Count > 0) _outBox.Text = folders[0].Path.LocalPath;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles();
        if (files is null) return;
        foreach (var f in files)
        {
            var path = f.Path.LocalPath;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (AudioExt.Contains(ext)) _wavBox.Text = path;
            else if (VideoExt.Contains(ext) || ImageExt.Contains(ext)) _videoBox.Text = path;
            else if (Directory.Exists(path)) _outBox.Text = path;
        }
    }

    private void Log(string msg) =>
        Dispatcher.UIThread.Post(() =>
        {
            _log.Text = (_log.Text ?? "") + msg + "\n";
            _log.CaretIndex = _log.Text.Length;
        });

    private async Task<bool> ShowConfirmAsync(string message)
    {
        var tcs = new TaskCompletionSource<bool>();
        var dlg = new Window
        {
            Title = "確認", Width = 460, Height = 220,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var panel = new StackPanel { Margin = new Thickness(16), Spacing = 14 };
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var yes = new Button { Content = "はい" };
        var no = new Button { Content = "いいえ" };
        yes.Click += (_, _) => { tcs.TrySetResult(true); dlg.Close(); };
        no.Click += (_, _) => { tcs.TrySetResult(false); dlg.Close(); };
        row.Children.Add(yes); row.Children.Add(no);
        panel.Children.Add(row);
        dlg.Content = panel;
        dlg.Closed += (_, _) => tcs.TrySetResult(false);
        await dlg.ShowDialog(this);
        return await tcs.Task;
    }

    private async Task ShowMessageAsync(string message)
    {
        var dlg = new Window
        {
            Title = "UtaiteEncoder", Width = 460, Height = 200,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var panel = new StackPanel { Margin = new Thickness(16), Spacing = 14 };
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        var ok = new Button
        {
            Content = "OK", HorizontalAlignment = HorizontalAlignment.Right
        };
        ok.Click += (_, _) => dlg.Close();
        panel.Children.Add(ok);
        dlg.Content = panel;
        await dlg.ShowDialog(this);
    }

    private static void OpenFolder(string path)
    {
        if (!Directory.Exists(path)) return;
        if (IsWindows)
            Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
        else if (IsMac)
            Process.Start("open", path);
        else
            Process.Start("xdg-open", path);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _detectBtn.IsEnabled = !busy;
        _previewBtn.IsEnabled = !busy;
        _runBtn.IsEnabled = !busy;
        _cancelBtn.IsEnabled = busy;
        if (!busy) _cancelRequested = false;
    }

    private void RequestCancel()
    {
        if (!_busy || _cancelRequested) return;
        _cancelRequested = true;
        Log("キャンセルしています...");
        try { _activeProcess?.Kill(entireProcessTree: true); }
        catch (Exception ex) { Log($"キャンセル処理でエラー: {ex.Message}"); }
    }

    private void SaveSettings()
    {
        var s = new Settings
        {
            Video = _videoBox.Text ?? "", Wav = _wavBox.Text ?? "", OutDir = _outBox.Text ?? "",
            Yt = _yt.IsChecked == true, Up = _up.IsChecked == true,
            Nico = _nico.IsChecked == true, X = _x.IsChecked == true,
            Triple = _triple.IsChecked == true,
            CenterSaturation = (int)(_centerSaturation.Value ?? 100),
            SideSaturation = (int)(_sideSaturation.Value ?? 45),
            Loud = _loud.IsChecked == true,
            Hw = _hw.IsChecked == true, Offset = (int)(_offset.Value ?? 0)
        };
        try
        {
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(s), Encoding.UTF8);
            _settingsSaveWarned = false;
        }
        catch (Exception ex)
        {
            if (_settingsSaveWarned) return;
            _settingsSaveWarned = true;
            Log($"設定を保存できませんでした: {ex.Message}");
        }
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return;
            var s = JsonSerializer.Deserialize<Settings>(
                File.ReadAllText(_settingsPath, Encoding.UTF8));
            if (s is null) return;
            if (s.Video != "") _videoBox.Text = s.Video;
            if (s.Wav != "") _wavBox.Text = s.Wav;
            if (s.OutDir != "") _outBox.Text = s.OutDir;
            _yt.IsChecked = s.Yt; _up.IsChecked = s.Up; _nico.IsChecked = s.Nico;
            _x.IsChecked = s.X; _triple.IsChecked = s.Triple;
            _centerSaturation.Value = Math.Clamp(s.CenterSaturation, 0, 200);
            _sideSaturation.Value = Math.Clamp(s.SideSaturation, 0, 200);
            _loud.IsChecked = s.Loud; _hw.IsChecked = s.Hw;
            _offset.Value = Math.Clamp(s.Offset, -60000, 60000);
        }
        catch (Exception ex)
        {
            Log($"設定を読み込めなかったため初期値で開始します: {ex.Message}");
        }
    }

    private static string? FindTool(string name)
    {
        var exe = IsWindows ? name + ".exe" : name;
        var candidates = new List<string>
        {
            // Prefer the bundled, version-pinned tool over anything on PATH.
            Path.Combine(AppContext.BaseDirectory, exe),
            "/opt/homebrew/bin/" + name,
            "/usr/local/bin/" + name,
            "/usr/bin/" + name
        };
        if (IsWindows)
        {
            candidates.Add(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WinGet", "Links", exe));
            candidates.Add(Path.Combine(@"C:\Program Files\ffmpeg\bin", exe));
        }
        var known = candidates.FirstOrDefault(File.Exists);
        if (known is not null) return known;

        foreach (var p in (Environment.GetEnvironmentVariable("PATH") ?? "")
                     .Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            var cand = Path.Combine(p.Trim(), exe);
            if (File.Exists(cand)) return cand;
        }
        return null;
    }

    private async Task<string> ProbeAsync(string file, string entries, string stream)
    {
        var psi = new ProcessStartInfo(_ffprobe)
        {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
        };
        foreach (var a in new[] { "-v", "error", "-select_streams", stream,
                                  "-show_entries", entries, "-of", "csv=p=0", "--", file })
            psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi)!;
        _activeProcess = proc;
        try
        {
            var outText = await proc.StandardOutput.ReadToEndAsync();
            await proc.WaitForExitAsync();
            return outText.Trim().Split('\n').FirstOrDefault()?.Trim() ?? "";
        }
        finally { if (ReferenceEquals(_activeProcess, proc)) _activeProcess = null; }
    }

    private async Task<(int Width, int Height)> ProbeDimensionsAsync(string file)
    {
        var raw = await ProbeAsync(file, "stream=width,height", "v:0");
        var parts = raw.Split(',');
        if (parts.Length != 2
            || !int.TryParse(parts[0], out var width)
            || !int.TryParse(parts[1], out var height))
            return (0, 0);

        var rotationRaw = await ProbeAsync(file, "stream_side_data=rotation", "v:0");
        if (int.TryParse(rotationRaw, out var rotation)
            && Math.Abs(rotation % 180) == 90)
            return (height, width);
        return (width, height);
    }

    private async Task<double> DurationAsync(string file)
    {
        var psi = new ProcessStartInfo(_ffprobe)
        {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
        };
        foreach (var a in new[] { "-v", "error", "-show_entries", "format=duration",
                                  "-of", "csv=p=0", "--", file })
            psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi)!;
        _activeProcess = proc;
        string outText;
        try
        {
            outText = await proc.StandardOutput.ReadToEndAsync();
            await proc.WaitForExitAsync();
        }
        finally { if (ReferenceEquals(_activeProcess, proc)) _activeProcess = null; }
        return double.TryParse(outText.Trim(), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    private static bool IsImage(string file) =>
        ImageExt.Contains(Path.GetExtension(file).ToLowerInvariant());

    private async Task<float[]> ReadRawAudioAsync(string file, int seconds)
    {
        var tmp = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".f32");
        var psi = new ProcessStartInfo(_ffmpeg)
        {
            UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true
        };
        foreach (var a in new[] { "-y", "-v", "error", "-i", file, "-t", seconds.ToString(),
                                  "-vn", "-ac", "1", "-ar", "8000",
                                  "-af", "highpass=f=80,lowpass=f=3800", "-f", "f32le", tmp })
            psi.ArgumentList.Add(a);
        try
        {
            using (var proc = Process.Start(psi)!)
            {
                _activeProcess = proc;
                try
                {
                    await proc.StandardError.ReadToEndAsync();
                    await proc.WaitForExitAsync();
                }
                finally { if (ReferenceEquals(_activeProcess, proc)) _activeProcess = null; }
            }
            if (!File.Exists(tmp)) return Array.Empty<float>();
            var bytes = await File.ReadAllBytesAsync(tmp);
            var samples = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, samples, 0, samples.Length * 4);
            return samples;
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); }
            catch (Exception ex) { Log($"一時ファイルを削除できませんでした: {ex.Message}"); }
        }
    }

    private async Task DetectAsync()
    {
        if (_busy) { Log("別の処理が実行中です"); return; }
        var video = (_videoBox.Text ?? "").Trim('"');
        var wav = (_wavBox.Text ?? "").Trim('"');
        if (!File.Exists(video) || !File.Exists(wav)) { Log("動画とWAVを選んでください"); return; }
        if (IsImage(video)) { Log("静止画には音声がないため自動検出できません"); return; }
        SetBusy(true);
        try
        {
            Log("頭出しを検出中 (動画の音声とWAVを照合)...");
            var x = await ReadRawAudioAsync(video, 180);
            if (_cancelRequested) { Log("検出をキャンセルしました"); return; }
            var y = await ReadRawAudioAsync(wav, 180);
            if (_cancelRequested) { Log("検出をキャンセルしました"); return; }
            if (x.Length < 8000 || y.Length < 8000)
            {
                Log("音声を取り出せませんでした (動画に音声トラックはありますか?)");
                return;
            }
            var (lag, score) = await Task.Run(() => XCorr.FindLag(x, y, 8000 * 30, () => _cancelRequested));
            if (_cancelRequested) { Log("検出をキャンセルしました"); return; }
            var lagMs = (int)Math.Round(lag / 8.0);
            Log($"検出: ズレ {lagMs} ms / 一致度 {score:F3}");
            if (score < 0.05)
            {
                Log("一致度が低く信頼できません。伴奏が同じ音源か確認してください (値は変更しません)");
            }
            else
            {
                _offset.Value = Math.Clamp(lagMs, -60000, 60000);
                Log(lagMs > 0 ? $"→ 音声を {lagMs}ms 遅らせると合います。欄にセットしました"
                    : lagMs < 0 ? $"→ 音声の頭を {-lagMs}ms 切ると合います。欄にセットしました"
                    : "→ 頭は揃っています");
                SaveSettings();
            }
        }
        catch (OperationCanceledException) { Log("検出をキャンセルしました"); }
        catch (Exception ex) { Log($"検出エラー: {ex.Message}"); }
        finally { SetBusy(false); }
    }

    private async Task<(int ExitCode, List<string> Tail)> RunFfmpegAsync(
        List<string> args, double durationSec)
    {
        var psi = new ProcessStartInfo(_ffmpeg)
        {
            UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi)!;
        _activeProcess = proc;
        try
        {
        var tail = new List<string>();
        string? line;
        while ((line = await proc.StandardError.ReadLineAsync()) is not null)
        {
            tail.Add(line);
            if (tail.Count > 15) tail.RemoveAt(0);
            var m = Regex.Match(line, @"time=(\d+):(\d+):([\d.]+)");
            if (m.Success && durationSec > 0)
            {
                var sec = int.Parse(m.Groups[1].Value) * 3600
                        + int.Parse(m.Groups[2].Value) * 60
                        + double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                var pct = Math.Clamp(sec / durationSec * 100, 0, 100);
                Dispatcher.UIThread.Post(() => _progress.Value = pct);
            }
        }
        await proc.WaitForExitAsync();
        return (proc.ExitCode, tail);
        }
        finally { if (ReferenceEquals(_activeProcess, proc)) _activeProcess = null; }
    }

    private string BuildTripleFilter(int width, int height)
    {
        var sideHeight = height / 3 / 2 * 2;
        var centerHeight = height - sideHeight * 2;
        var sideSaturation = ((double)(_sideSaturation.Value ?? 45) / 100)
            .ToString("0.00", CultureInfo.InvariantCulture);
        var centerSaturation = ((double)(_centerSaturation.Value ?? 100) / 100)
            .ToString("0.00", CultureInfo.InvariantCulture);
        string Panel(string input, int panelHeight, string saturation, string output) =>
            $"[{input}]scale={width}:{panelHeight}:force_original_aspect_ratio=increase:flags=lanczos,"
            + $"crop={width}:{panelHeight},eq=saturation={saturation}[{output}]";
        return "[0:v]split=3[top][center][bottom];"
            + Panel("top", sideHeight, sideSaturation, "topv") + ";"
            + Panel("center", centerHeight, centerSaturation, "centerv") + ";"
            + Panel("bottom", sideHeight, sideSaturation, "bottomv") + ";"
            + "[topv][centerv][bottomv]vstack=inputs=3,format=yuv420p[vout]";
    }

    private void AddVideoFilter(List<string> args, string vf, int tripleWidth, int tripleHeight)
    {
        if (_triple.IsChecked == true)
        {
            args.AddRange(new[] { "-filter_complex", BuildTripleFilter(tripleWidth, tripleHeight),
                "-map", "[vout]", "-map", "1:a:0" });
        }
        else
        {
            args.AddRange(new[] { "-map", "0:v:0", "-map", "1:a:0", "-vf", vf });
        }
    }

    private async Task EncodeAsync(bool preview)
    {
        if (_busy) { Log("別の処理が実行中です"); return; }
        var video = (_videoBox.Text ?? "").Trim('"');
        var wav = (_wavBox.Text ?? "").Trim('"');
        var outDir = (_outBox.Text ?? "").Trim('"');
        if (!File.Exists(video) || !File.Exists(wav)) { Log("動画/画像とWAVを選んでください"); return; }
        if (string.IsNullOrWhiteSpace(outDir)) { Log("出力フォルダを選んでください"); return; }
        SetBusy(true);
        try
        {
            Directory.CreateDirectory(outDir);
            SaveSettings();
            var isImage = IsImage(video);
            var wavDur = await DurationAsync(wav);
            if (_cancelRequested) { Log("エンコードをキャンセルしました"); return; }
            var fps = 30.0;
            if (!isImage)
            {
                var raw = await ProbeAsync(video, "stream=r_frame_rate", "v:0");
                var parts = raw.Split('/');
                if (parts.Length == 2 && double.TryParse(parts[1], out var den) && den != 0
                    && double.TryParse(parts[0], out var num))
                    fps = num / den;
            }
            var (srcWidth, srcHeight) = await ProbeDimensionsAsync(video);
            if (_cancelRequested) { Log("エンコードをキャンセルしました"); return; }
            var isPortrait = srcHeight > srcWidth;
            var isSquare = srcWidth > 0 && srcWidth == srcHeight;
            var srcRate = 48000;
            var rateRaw = await ProbeAsync(wav, "stream=sample_rate", "a:0");
            if (_cancelRequested) { Log("エンコードをキャンセルしました"); return; }
            if (int.TryParse(rateRaw, out var r)) srcRate = r;
            var baseName = Path.GetFileNameWithoutExtension(wav);
            var orientation = isPortrait ? "縦" : isSquare ? "正方形" : "横";
            Log($"素材: {srcWidth}x{srcHeight} ({orientation}) / fps={fps:F2} / 音声 {srcRate}Hz / 長さ {wavDur:F1}秒"
                + (isImage ? " / 静止画モード" : ""));

            var loudPart = "";
            if (_loud.IsChecked == true && !preview)
            {
                Log("ラウドネス測定中...");
                var psi = new ProcessStartInfo(_ffmpeg)
                {
                    UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true
                };
                foreach (var a in new[] { "-i", wav, "-vn", "-af",
                    "loudnorm=I=-14:TP=-1.5:LRA=11:print_format=json", "-f", "null", "-" })
                    psi.ArgumentList.Add(a);
                using var proc = Process.Start(psi)!;
                _activeProcess = proc;
                string err;
                try
                {
                    err = await proc.StandardError.ReadToEndAsync();
                    await proc.WaitForExitAsync();
                }
                finally { if (ReferenceEquals(_activeProcess, proc)) _activeProcess = null; }
                string? Get(string k)
                {
                    var m = Regex.Match(err, $"\"{k}\"\\s*:\\s*\"([-\\d.]+)\"");
                    return m.Success ? m.Groups[1].Value : null;
                }
                var ii = Get("input_i");
                if (ii is not null)
                {
                    Log($"測定: {ii} LUFS → -14 LUFSへ");
                    loudPart = "loudnorm=I=-14:TP=-1.5:LRA=11:"
                        + $"measured_I={ii}:measured_TP={Get("input_tp")}:"
                        + $"measured_LRA={Get("input_lra")}:measured_thresh={Get("input_thresh")}:"
                        + $"offset={Get("target_offset")}:linear=true,";
                }
                else Log("測定に失敗したため正規化なしで続行します");
                if (_cancelRequested) { Log("エンコードをキャンセルしました"); return; }
            }

            var offsetMs = (int)(_offset.Value ?? 0);
            var offsetPart = offsetMs > 0 ? $"adelay={offsetMs}|{offsetMs},"
                : offsetMs < 0 ? "atrim=start="
                    + (-offsetMs / 1000.0).ToString(CultureInfo.InvariantCulture)
                    + ",asetpts=PTS-STARTPTS,"
                : "";
            var audioBase = offsetPart + loudPart;

            List<string> vc;
            if (_hw.IsChecked == true && IsWindows)
            {
                vc = new() { "-c:v", "h264_nvenc", "-profile:v", "high", "-preset", "p7",
                    "-tune", "hq", "-rc", "vbr", "-cq", preview ? "23" : "18", "-b:v", "0",
                    "-multipass", "fullres", "-spatial-aq", "1", "-temporal-aq", "1",
                    "-rc-lookahead", "32", "-bf", "2" };
            }
            else if (_hw.IsChecked == true && IsMac)
            {
                vc = new() { "-c:v", "h264_videotoolbox", "-profile:v", "high",
                    "-q:v", preview ? "70" : "65", "-bf", "2" };
            }
            else
            {
                vc = new() { "-c:v", "libx264", "-profile:v", "high", "-preset", "slow",
                    "-crf", preview ? "23" : "16", "-bf", "2" };
                if (isImage) { vc.Add("-tune"); vc.Add("stillimage"); }
            }

            var cpuVc = new List<string> { "-c:v", "libx264", "-profile:v", "high",
                "-preset", "slow", "-crf", preview ? "23" : "16", "-bf", "2" };
            if (isImage) { cpuVc.Add("-tune"); cpuVc.Add("stillimage"); }
            var useHw = _hw.IsChecked == true && (IsWindows || IsMac);

            var jobs = new List<(string Name, string Out, string Kind)>();
            if (preview)
                jobs.Add(("プレビュー", Path.Combine(outDir, baseName + "_preview.mp4"), "preview"));
            else
            {
                if (_yt.IsChecked == true)
                    jobs.Add(("YouTube用", Path.Combine(outDir, baseName + "_youtube.mp4"), "youtube"));
                if (_nico.IsChecked == true)
                    jobs.Add(("ニコニコ用", Path.Combine(outDir, baseName + "_niconico.mkv"), "niconico"));
                if (_x.IsChecked == true)
                    jobs.Add(("X用", Path.Combine(outDir, baseName + "_x.mp4"), "x"));
            }
            if (jobs.Count == 0) { Log("出力先が選ばれていません"); return; }

            var inputPaths = new[] { Path.GetFullPath(video), Path.GetFullPath(wav) };
            var inputCollision = jobs
                .Where(j => inputPaths.Contains(Path.GetFullPath(j.Out), StringComparer.OrdinalIgnoreCase))
                .Select(j => j.Out).ToList();
            if (inputCollision.Count > 0)
            {
                Log("出力先が入力ファイルと同じため中止しました: " + string.Join(", ", inputCollision));
                Log("出力フォルダを変更するか、入力ファイル名を変更してください");
                return;
            }

            var existing = jobs.Where(j => File.Exists(j.Out)).Select(j => j.Out).ToList();
            if (existing.Count > 0)
            {
                var ok = await ShowConfirmAsync(
                    "次のファイルを上書きします。よろしいですか?\n\n" + string.Join("\n", existing));
                if (!ok) { Log("キャンセルしました"); return; }
            }

            var gop = Math.Max(1, (int)Math.Round(fps / 2));
            var dur = preview ? Math.Min(15, wavDur) : wavDur;

            foreach (var (name, outPath, kind) in jobs)
            {
                if (_cancelRequested) { Log("エンコードをキャンセルしました"); return; }
                var tempPath = Path.Combine(outDir,
                    Path.GetFileNameWithoutExtension(outPath) + ".tmp-" + Guid.NewGuid().ToString("N")
                    + Path.GetExtension(outPath));
                for (var attempt = 0; attempt < 2; attempt++)
                {
                var vcCurrent = attempt == 0 ? vc : cpuVc;
                _progress.Value = 0;
                var args = new List<string> { "-y" };
                if (isImage) { args.AddRange(new[] { "-loop", "1", "-framerate", "30" }); }
                args.AddRange(new[] { "-i", video, "-i", wav });
                if (preview) { args.AddRange(new[] { "-t", "15" }); }

                if (kind == "youtube")
                {
                    string vf;
                    var (ytWidth, ytHeight) = _triple.IsChecked == true
                        ? _up.IsChecked == true ? (1440, 2560) : (1080, 1920)
                        : _up.IsChecked == true
                            ? isPortrait ? (1440, 2560) : isSquare ? (1440, 1440) : (2560, 1440)
                            : isPortrait ? (1080, 1920) : isSquare ? (1080, 1080) : (1920, 1080);
                    if (isImage || _up.IsChecked == true)
                    {
                        vf = $"scale={ytWidth}:{ytHeight}:force_original_aspect_ratio=decrease:flags=lanczos,"
                           + $"pad={ytWidth}:{ytHeight}:(ow-iw)/2:(oh-ih)/2,format=yuv420p";
                    }
                    else
                    {
                        vf = "crop=trunc(iw/2)*2:trunc(ih/2)*2,format=yuv420p";
                    }
                    AddVideoFilter(args, vf, ytWidth, ytHeight);
                    args.AddRange(vcCurrent);
                    args.AddRange(new[] { "-g", gop.ToString(), "-keyint_min", gop.ToString(),
                        "-sc_threshold", "0", "-color_primaries", "bt709", "-color_trc", "bt709",
                        "-colorspace", "bt709", "-af", audioBase + "aresample=48000",
                        "-c:a", "aac", "-b:a", "384k", "-ar", "48000", "-ac", "2",
                        "-movflags", "+faststart" });
                }
                else if (kind == "niconico")
                {
                    var (nicoWidth, nicoHeight) = _triple.IsChecked == true || isPortrait
                        ? (1080, 1920)
                        : isSquare ? (1080, 1080) : (1920, 1080);
                    var vf = isImage
                        ? $"scale={nicoWidth}:{nicoHeight}:force_original_aspect_ratio=decrease:flags=lanczos,"
                          + $"pad={nicoWidth}:{nicoHeight}:(ow-iw)/2:(oh-ih)/2,format=yuv420p"
                        : $"scale='min({nicoWidth},iw)':'min({nicoHeight},ih)':force_original_aspect_ratio=decrease:flags=lanczos,"
                          + "scale=trunc(iw/2)*2:trunc(ih/2)*2,format=yuv420p";
                    var rate = srcRate >= 88200 ? srcRate : 48000;
                    if (rate >= 88200)
                        Log($"ニコニコ: {rate}Hz素材のため高音質576kbps生成条件で出します");
                    AddVideoFilter(args, vf, nicoWidth, nicoHeight);
                    args.AddRange(vcCurrent);
                    args.AddRange(new[] { "-g", Math.Round(fps * 5).ToString(CultureInfo.InvariantCulture),
                        "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709",
                        "-af", audioBase + $"aresample={rate}",
                        "-c:a", "flac", "-ar", rate.ToString(), "-ac", "2" });
                }
                else if (kind == "x")
                {
                    var (xWidth, xHeight) = _triple.IsChecked == true || isPortrait
                        ? (1080, 1920)
                        : isSquare ? (1080, 1080) : (1920, 1080);
                    var vf = isImage
                        ? $"scale={xWidth}:{xHeight}:force_original_aspect_ratio=decrease:flags=lanczos,"
                          + $"pad={xWidth}:{xHeight}:(ow-iw)/2:(oh-ih)/2,format=yuv420p"
                        : $"scale='min({xWidth},iw)':'min({xHeight},ih)':force_original_aspect_ratio=decrease:flags=lanczos,"
                          + "scale=trunc(iw/2)*2:trunc(ih/2)*2,format=yuv420p";
                    AddVideoFilter(args, vf, xWidth, xHeight);
                    args.AddRange(vcCurrent);
                    var xGop = Math.Max(1, (int)Math.Round(Math.Min(fps, 60) * 2));
                    args.AddRange(new[] { "-r", Math.Min(fps, 60).ToString(CultureInfo.InvariantCulture),
                        "-maxrate", "20M", "-bufsize", "40M",
                        "-g", xGop.ToString(), "-keyint_min", xGop.ToString(),
                        "-sc_threshold", "0", "-color_primaries", "bt709", "-color_trc", "bt709",
                        "-colorspace", "bt709", "-af", audioBase + "aresample=48000",
                        "-c:a", "aac", "-profile:a", "aac_low", "-b:a", "192k",
                        "-ar", "48000", "-ac", "2", "-movflags", "+faststart" });
                    if (wavDur > 140)
                        Log("X用: 140秒を超えています。アカウント種別によっては投稿時に長さ制限があります");
                }
                else
                {
                    var (previewWidth, previewHeight) = _triple.IsChecked == true || isPortrait
                        ? (720, 1280)
                        : isSquare ? (720, 720) : (1280, 720);
                    var vf = isImage
                        ? $"scale={previewWidth}:{previewHeight}:force_original_aspect_ratio=decrease:flags=lanczos,"
                          + $"pad={previewWidth}:{previewHeight}:(ow-iw)/2:(oh-ih)/2,format=yuv420p"
                        : $"scale='min({previewWidth},iw)':'min({previewHeight},ih)':force_original_aspect_ratio=decrease:flags=lanczos,"
                          + "scale=trunc(iw/2)*2:trunc(ih/2)*2,format=yuv420p";
                    AddVideoFilter(args, vf, previewWidth, previewHeight);
                    args.AddRange(vcCurrent);
                    args.AddRange(new[] { "-af", audioBase + "aresample=48000",
                        "-c:a", "aac", "-b:a", "192k", "-ar", "48000", "-ac", "2",
                        "-movflags", "+faststart" });
                }

                if (isImage && !preview)
                    args.AddRange(new[] { "-t", wavDur.ToString(CultureInfo.InvariantCulture) });
                else
                    args.Add("-shortest");
                args.Add(tempPath);

                Log($"{name}を書き出し中: {outPath}");
                var (exitCode, tail) = await RunFfmpegAsync(args, dur);
                if (_cancelRequested)
                {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                    Log($"{name}をキャンセルしました");
                    return;
                }
                if (exitCode == 0 && File.Exists(tempPath))
                {
                    File.Move(tempPath, outPath, true);
                    _progress.Value = 100;
                    Log($"{name} 完了");
                    if (preview)
                        Process.Start(new ProcessStartInfo(outPath) { UseShellExecute = true });
                    break;
                }

                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                if (attempt == 0 && useHw)
                {
                    Log($"{name}: 高速エンコードに失敗したため、CPUエンコードで再試行します");
                    continue;
                }
                Log($"{name} 失敗 (exit {exitCode})。ffmpegの末尾ログ:");
                foreach (var line in tail) Log("  " + line);
                break;
                }
            }
            Log("すべて完了しました。");
        }
        catch (Exception ex) { Log($"エラー: {ex.Message}"); }
        finally { SetBusy(false); }
    }
}

internal static class XCorr
{
    private static void Fft(double[] re, double[] im, bool inverse, Func<bool>? isCancelled = null)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            if (isCancelled?.Invoke() == true) throw new OperationCanceledException();
            double ang = 2 * Math.PI / len * (inverse ? 1 : -1);
            double wr = Math.Cos(ang), wi = Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                double cwr = 1, cwi = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = i + k + len / 2;
                    double vr = re[b] * cwr - im[b] * cwi;
                    double vi = re[b] * cwi + im[b] * cwr;
                    re[b] = re[a] - vr; im[b] = im[a] - vi;
                    re[a] += vr; im[a] += vi;
                    double nwr = cwr * wr - cwi * wi;
                    cwi = cwr * wi + cwi * wr; cwr = nwr;
                }
            }
        }
        if (inverse)
            for (int i = 0; i < n; i++) { re[i] /= n; im[i] /= n; }
    }

    public static (int Lag, double Score) FindLag(float[] x, float[] y, int maxLag, Func<bool>? isCancelled = null)
    {
        if (x.Length == 0 || y.Length == 0) return (0, 0);
        maxLag = Math.Clamp(maxLag, 0, Math.Max(x.Length, y.Length));
        int n = 1;
        while (n < x.Length + y.Length) n <<= 1;
        var xr = new double[n]; var xi = new double[n];
        var yr = new double[n]; var yi = new double[n];
        double ex = 0, ey = 0;
        for (int i = 0; i < x.Length; i++) { xr[i] = x[i]; ex += (double)x[i] * x[i]; }
        for (int i = 0; i < y.Length; i++) { yr[i] = y[i]; ey += (double)y[i] * y[i]; }
        Fft(xr, xi, false, isCancelled); Fft(yr, yi, false, isCancelled);
        for (int i = 0; i < n; i++)
        {
            double r = xr[i] * yr[i] + xi[i] * yi[i];
            double im = xi[i] * yr[i] - xr[i] * yi[i];
            xr[i] = r; xi[i] = im;
        }
        Fft(xr, xi, true, isCancelled);
        int bestLag = 0; double best = double.MinValue;
        for (int lag = -maxLag; lag <= maxLag; lag++)
        {
            int idx = lag >= 0 ? lag : n + lag;
            if (xr[idx] > best) { best = xr[idx]; bestLag = lag; }
        }
        double score = ex > 0 && ey > 0 ? best / Math.Sqrt(ex * ey) : 0;
        return (bestLag, score);
    }
}
