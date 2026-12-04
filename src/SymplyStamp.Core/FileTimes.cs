namespace SymplyStamp.Core;

/// <summary>ファイルの3つのタイムスタンプ（ローカル時刻）。</summary>
public sealed class FileTimes
{
    public DateTime Creation { get; set; }
    public DateTime LastWrite { get; set; }
    public DateTime LastAccess { get; set; }

    public static FileTimes Read(string path) => new()
    {
        Creation = File.GetCreationTime(path),
        LastWrite = File.GetLastWriteTime(path),
        LastAccess = File.GetLastAccessTime(path),
    };
}

/// <summary>基準日時の取り方。</summary>
public enum BaseMode
{
    /// <summary>元ファイルの更新日時を基準に、対象の作成・更新（・アクセス）へ一括適用（既定）。</summary>
    FromLastWrite = 0,

    /// <summary>元ファイルの作成日時を基準に一括適用。</summary>
    FromCreation = 1,

    /// <summary>作成←作成、更新←更新、アクセス←アクセスと、元ファイルの値を個別に保持して移植。</summary>
    Individual = 2,
}

/// <summary>1ファイルへ適用する内容。Set* が true の項目だけを書き換える。</summary>
public sealed class ApplyPlan
{
    public bool SetCreation { get; set; }
    public bool SetLastWrite { get; set; }
    public bool SetLastAccess { get; set; }
    public DateTime CreationValue { get; set; }
    public DateTime LastWriteValue { get; set; }
    public DateTime LastAccessValue { get; set; }

    public bool Any => SetCreation || SetLastWrite || SetLastAccess;
}

public static class PlanBuilder
{
    /// <param name="baseValue">単一基準モードで使う日時（ピッカーの値）。</param>
    /// <param name="source">個別保持モードで使う元ファイルのタイムスタンプ。</param>
    public static ApplyPlan Build(BaseMode mode, DateTime baseValue, FileTimes? source,
        bool setCreation, bool setLastWrite, bool setLastAccess)
    {
        var plan = new ApplyPlan
        {
            SetCreation = setCreation,
            SetLastWrite = setLastWrite,
            SetLastAccess = setLastAccess,
        };
        if (mode == BaseMode.Individual && source != null)
        {
            plan.CreationValue = source.Creation;
            plan.LastWriteValue = source.LastWrite;
            plan.LastAccessValue = source.LastAccess;
        }
        else
        {
            plan.CreationValue = baseValue;
            plan.LastWriteValue = baseValue;
            plan.LastAccessValue = baseValue;
        }
        return plan;
    }
}
