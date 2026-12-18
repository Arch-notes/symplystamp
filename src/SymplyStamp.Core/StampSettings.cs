using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace SymplyStamp.Core;

/// <summary>
/// UI オプションの保存。レジストリは使わない。
/// 通常実行時はポータブル動作のため exe と同じフォルダの JSON に置く。
/// Microsoft Store 版（MSIX パッケージ実行時）はインストール先が読み取り専用の
/// ため、%LOCALAPPDATA%\SymplyStamp\ 配下に置く。書けない環境では静かに諦める。
/// </summary>
[DataContract]
public sealed class StampSettings
{
    [DataMember] public bool SetCreation { get; set; } = true;
    [DataMember] public bool SetLastWrite { get; set; } = true;
    [DataMember] public bool SetLastAccess { get; set; }
    [DataMember] public int BaseModeValue { get; set; }

    public const string FileName = "SymplyStamp.settings.json";

    public static string DefaultPath => ResolveSettingsPath(
        IsPackaged,
        AppDomain.CurrentDomain.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>実行形態に応じた設定ファイルのパスを決める（テスト可能な純粋関数）。</summary>
    public static string ResolveSettingsPath(bool isPackaged, string baseDirectory, string localAppData)
    {
        if (isPackaged && !string.IsNullOrEmpty(localAppData))
            return Path.Combine(localAppData, "SymplyStamp", FileName);
        return Path.Combine(baseDirectory, FileName);
    }

    /// <summary>MSIX パッケージとして実行されているか。</summary>
    public static bool IsPackaged
    {
        get
        {
            try
            {
                int length = 0;
                // パッケージ外では APPMODEL_ERROR_NO_PACKAGE (15700) が返る。
                // パッケージ内では必要バッファ長が length に入り ERROR_INSUFFICIENT_BUFFER (122)。
                int result = GetCurrentPackageFullName(ref length, null);
                return result != AppModelErrorNoPackage && length > 0;
            }
            catch (EntryPointNotFoundException)
            {
                return false; // パッケージ概念の無い古い Windows
            }
            catch (DllNotFoundException)
            {
                return false;
            }
        }
    }

    private const int AppModelErrorNoPackage = 15700;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder? packageFullName);

    public static StampSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new StampSettings();
            using var stream = File.OpenRead(path);
            var serializer = new DataContractJsonSerializer(typeof(StampSettings));
            return serializer.ReadObject(stream) as StampSettings ?? new StampSettings();
        }
        catch
        {
            return new StampSettings();
        }
    }

    public void Save(string path)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            using var stream = File.Create(path);
            var serializer = new DataContractJsonSerializer(typeof(StampSettings));
            serializer.WriteObject(stream, this);
        }
        catch
        {
            // 書けない場所に置かれた場合は設定を持ち越さない
        }
    }
}
