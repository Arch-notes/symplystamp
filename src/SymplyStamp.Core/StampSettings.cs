using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace SymplyStamp.Core;

/// <summary>
/// UI オプションの保存。ポータブル動作のため exe と同じフォルダの JSON に置く
/// （レジストリは使わない）。書けない環境では静かに諦める。
/// </summary>
[DataContract]
public sealed class StampSettings
{
    [DataMember] public bool SetCreation { get; set; } = true;
    [DataMember] public bool SetLastWrite { get; set; } = true;
    [DataMember] public bool SetLastAccess { get; set; }
    [DataMember] public int BaseModeValue { get; set; }

    public static string DefaultPath =>
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SymplyStamp.settings.json");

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
