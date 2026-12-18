using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;

// Store 提出用スクリーンショット撮影ツール（FlaUI / UI Automation）。
// 使い方: symplystamp-screenshot-tool <SymplyStamp.exe のパス> <出力フォルダ> [サンプルフォルダ]
// 個人の PC 環境が映らないよう、CI ランナー上で中立なパスのダミーデータを生成し、
// 「ファイル名から日時抽出＋対象が変更待ち」と「適用後の変更前→変更後」の2枚を撮る。
// 対象の投入はアプリのコマンドライン引数（--from-name とファイルパス）で行う。
// 全て撮れれば exit 0、失敗で exit 1。

int failed = 0;
void Section(string name, Action body)
{
    try { body(); }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"  FAIL: section '{name}' threw: {ex.GetType().Name}: {ex.Message}");
    }
}

T? WaitFor<T>(Func<T?> probe, int seconds = 30) where T : class
{
    var deadline = DateTime.Now.AddSeconds(seconds);
    while (DateTime.Now < deadline)
    {
        var result = probe();
        if (result is not null) return result;
        Thread.Sleep(500);
    }
    return null;
}

AutomationElement? ButtonByName(AutomationElement root, string name) =>
    root.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
        .FirstOrDefault(b => b.Name == name);

// 状態ラベルなど、指定文字列を含む要素が現れるまで待つ
AutomationElement? WaitForText(Window window, string contains, int seconds = 30) =>
    WaitFor(() => window.FindAllDescendants()
        .FirstOrDefault(e => e.Name is not null && e.Name.Contains(contains)), seconds);

if (args.Length < 2)
{
    Console.WriteLine("usage: symplystamp-screenshot-tool <path to SymplyStamp.exe> <output dir> [samples dir]");
    return 2;
}
var exe = Path.GetFullPath(args[0]);
var outDir = Path.GetFullPath(args[1]);
var samplesDir = args.Length >= 3 ? args[2] : @"C:\SymplyStampSamples";
Directory.CreateDirectory(outDir);

// ---------- サンプルデータ生成（中立なパスにダミー内容だけを置く） ----------
if (Directory.Exists(samplesDir)) Directory.Delete(samplesDir, recursive: true);
Directory.CreateDirectory(samplesDir);

string MakeSample(string name, DateTime times)
{
    var path = Path.Combine(samplesDir, name);
    File.WriteAllText(path, "dummy sample file for screenshots\n");
    File.SetCreationTime(path, times);
    File.SetLastWriteTime(path, times);
    File.SetLastAccessTime(path, times);
    return path;
}

// 編集後を想定し、基準（2026/11/29 21:00:00）とは違う日時にしておく
var targets = new[]
{
    MakeSample("movie_edited.mp4", new DateTime(2026, 12, 15, 10, 30, 0)),
    MakeSample("movie_thumbnail.jpg", new DateTime(2026, 12, 15, 10, 31, 12)),
    MakeSample("movie_subtitles.srt", new DateTime(2026, 12, 16, 9, 5, 40)),
};
Console.WriteLine($"samples ready under {samplesDir}");

// ---------- 画面解像度（ランナーが小さい場合は 1600x900 等へ変更を試みる） ----------
{
    var (sw, sh) = DisplaySettings.Current();
    Console.WriteLine($"screen: {sw}x{sh}");
    if (sw > 0 && sw < 1280)
    {
        foreach (var (w, h) in new[] { (1600, 900), (1366, 768), (1280, 800) })
        {
            if (DisplaySettings.TrySet(w, h))
            {
                Thread.Sleep(2000);
                var (nw, nh) = DisplaySettings.Current();
                Console.WriteLine($"screen changed: {nw}x{nh}");
                if (nw >= 1280) break;
            }
        }
    }
}

// ---------- 撮影 ----------
using var automation = new UIA3Automation();

void SizeMainWindow(Window window)
{
    // Store の要件（1280x720 以上）を満たす大きさへ広げる
    try
    {
        var transform = window.Patterns.Transform.PatternOrDefault;
        if (transform is not null)
        {
            transform.Move(0, 0);
            transform.Resize(1280, 800);
        }
    }
    catch (Exception ex) { Console.WriteLine($"  diag: resize failed: {ex.Message}"); }
    Thread.Sleep(800);
    var rect = window.BoundingRectangle;
    Console.WriteLine($"  window size: {rect.Width}x{rect.Height}");
    if (rect.Width < 1280 || rect.Height < 720)
    {
        try { window.Patterns.Window.PatternOrDefault?.SetWindowVisualState(WindowVisualState.Maximized); } catch { /* ignore */ }
        Thread.Sleep(800);
        rect = window.BoundingRectangle;
        Console.WriteLine($"  window size (maximized): {rect.Width}x{rect.Height}");
    }
}

void Shot(AutomationElement target, string fileName)
{
    Thread.Sleep(700); // 描画の安定待ち
    var path = Path.Combine(outDir, fileName);
    Capture.Element(target).ToFile(path);
    Console.WriteLine($"  shot: {fileName} ({new FileInfo(path).Length:N0} bytes)");
}

var argLine = "--from-name 20261129_210000_movie.mp4 " +
              string.Join(" ", targets.Select(t => $"\"{t}\""));
var app = Application.Launch(new ProcessStartInfo(exe, argLine));
try
{
    var window = app.GetMainWindow(automation, TimeSpan.FromSeconds(30))
        ?? throw new InvalidOperationException("main window did not appear");
    SizeMainWindow(window);

    Section("extracted + waiting", () =>
    {
        var st = WaitForText(window, "一覧に追加");
        if (st is null) throw new InvalidOperationException("targets were not staged");
        Console.WriteLine($"  status: {st.Name}");
        Shot(window, "01-extracted-waiting.png");
    });

    Section("applied before/after", () =>
    {
        var apply = ButtonByName(window, "変更する")
            ?? throw new InvalidOperationException("apply button not found");
        apply.AsButton().Invoke();
        var st = WaitForText(window, "件変更");
        if (st is null) throw new InvalidOperationException("apply did not finish");
        Console.WriteLine($"  status: {st.Name}");
        Shot(window, "02-applied.png");
    });
}
finally
{
    try { app.Close(); } catch { /* ignore */ }
}

var expected = new[] { "01-extracted-waiting.png", "02-applied.png" };
foreach (var name in expected)
{
    var path = Path.Combine(outDir, name);
    if (!File.Exists(path) || new FileInfo(path).Length == 0)
    {
        failed++;
        Console.WriteLine($"  FAIL: missing output {name}");
    }
}
Console.WriteLine(failed == 0 ? "SCREENSHOTS DONE" : $"SCREENSHOTS INCOMPLETE ({failed})");
return failed == 0 ? 0 : 1;

// 画面解像度の取得・変更（GitHub ランナーの仮想ディスプレイ向け）。
// 変更できなければそのまま進み、ウィンドウ最大化で代替する。
internal static class DisplaySettings
{
    private const int EnumCurrentSettings = -1;
    private const int CdsUpdateRegistry = 0x00000001;
    private const int DispChangeSuccessful = 0;
    private const int DmPelsWidth = 0x00080000;
    private const int DmPelsHeight = 0x00100000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern bool EnumDisplaySettings(string? lpszDeviceName, int iModeNum, ref DevMode lpDevMode);

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern int ChangeDisplaySettingsEx(string? lpszDeviceName, ref DevMode lpDevMode, IntPtr hwnd, int dwflags, IntPtr lParam);

    private static DevMode NewDevMode() => new()
    {
        dmDeviceName = string.Empty,
        dmFormName = string.Empty,
        dmSize = (short)Marshal.SizeOf(typeof(DevMode)),
    };

    public static (int Width, int Height) Current()
    {
        var dm = NewDevMode();
        return EnumDisplaySettings(null, EnumCurrentSettings, ref dm)
            ? (dm.dmPelsWidth, dm.dmPelsHeight)
            : (0, 0);
    }

    public static bool TrySet(int width, int height)
    {
        var dm = NewDevMode();
        if (!EnumDisplaySettings(null, EnumCurrentSettings, ref dm)) return false;
        dm.dmPelsWidth = width;
        dm.dmPelsHeight = height;
        dm.dmFields = DmPelsWidth | DmPelsHeight;
        return ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, CdsUpdateRegistry, IntPtr.Zero)
            == DispChangeSuccessful;
    }
}
