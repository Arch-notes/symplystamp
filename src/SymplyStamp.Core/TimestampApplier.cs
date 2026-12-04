namespace SymplyStamp.Core;

/// <summary>1ファイル分の適用結果。Undo 用に変更前の値を保持する。</summary>
public sealed class StampRecord
{
    public string Path { get; set; } = "";
    public FileTimes Before { get; set; } = new();
    public FileTimes? After { get; set; }
    public string? Error { get; set; }
    public bool Success => Error == null;
}

public static class TimestampApplier
{
    /// <summary>
    /// 計画を1ファイルへ適用する。失敗しても例外は投げず、レコードの Error に入れて返す
    /// （バッチの残りを続行するため）。読み取り専用ファイルは一時解除して書き換え、属性を戻す。
    /// </summary>
    public static StampRecord Apply(string path, ApplyPlan plan)
    {
        var record = new StampRecord { Path = path };
        try
        {
            record.Before = FileTimes.Read(path);
        }
        catch (Exception ex)
        {
            record.Error = ex.Message;
            return record;
        }

        try
        {
            WithWritable(path, () =>
            {
                if (plan.SetCreation) File.SetCreationTime(path, plan.CreationValue);
                if (plan.SetLastWrite) File.SetLastWriteTime(path, plan.LastWriteValue);
                if (plan.SetLastAccess) File.SetLastAccessTime(path, plan.LastAccessValue);
            });
            record.After = FileTimes.Read(path);
        }
        catch (Exception ex)
        {
            record.Error = ex.Message;
        }
        return record;
    }

    /// <summary>レコードの Before へ3項目すべてを戻す。戻り値はエラーメッセージ（成功時は null）。</summary>
    public static string? Restore(StampRecord record)
    {
        try
        {
            WithWritable(record.Path, () =>
            {
                File.SetCreationTime(record.Path, record.Before.Creation);
                File.SetLastWriteTime(record.Path, record.Before.LastWrite);
                File.SetLastAccessTime(record.Path, record.Before.LastAccess);
            });
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private static void WithWritable(string path, Action action)
    {
        var attrs = File.GetAttributes(path);
        bool readOnly = (attrs & FileAttributes.ReadOnly) != 0;
        if (readOnly) File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
        try
        {
            action();
        }
        finally
        {
            if (readOnly)
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
        }
    }
}

/// <summary>直前の D&D バッチ1回分だけを保持する Undo ストア。</summary>
public sealed class UndoStore
{
    private List<StampRecord> _batch = new();

    public bool CanUndo => _batch.Count > 0;
    public int Count => _batch.Count;

    public void SetBatch(IEnumerable<StampRecord> records) =>
        _batch = records.Where(r => r.Success).ToList();

    /// <summary>直前のバッチを元に戻す。戻り値は (パス, エラー or null) の列。実行後は空になる。</summary>
    public List<(string Path, string? Error)> Undo()
    {
        var results = new List<(string Path, string? Error)>();
        foreach (var record in Enumerable.Reverse(_batch))
            results.Add((record.Path, TimestampApplier.Restore(record)));
        _batch = new List<StampRecord>();
        return results;
    }
}

public static class TargetExpander
{
    /// <summary>D&D されたパス列をファイル一覧へ展開する（フォルダは配下を再帰的に含める）。</summary>
    public static List<string> Expand(IEnumerable<string> paths)
    {
        var files = new List<string>();
        foreach (var path in paths)
        {
            if (File.Exists(path))
            {
                files.Add(path);
            }
            else if (Directory.Exists(path))
            {
                try
                {
                    files.AddRange(Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories));
                }
                catch
                {
                    // 読めないフォルダは丸ごと飛ばす（個別の失敗は適用時に記録される）
                }
            }
        }
        return files;
    }
}
