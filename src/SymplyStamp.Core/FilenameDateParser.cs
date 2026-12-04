using System.Text.RegularExpressions;

namespace SymplyStamp.Core;

/// <summary>
/// ファイル名や貼り付け文字列から日時を抽出する。
/// 動画ファイル名でよくある日時形式に対応する:
///   20261129_210000_movie.mp4 / 2026-11-29 21-00-00 / 20261129_2100 / 2026-11-29 21-00 / 20261129
/// 日付だけの場合は 00:00:00 とする。数字の並びが日付として不正（13月など）なら採用しない。
/// </summary>
public static class FilenameDateParser
{
    private static readonly Regex[] Patterns =
    {
        // 20261129_210000 / 20261129210000
        new(@"(?<!\d)(\d{4})(\d{2})(\d{2})[_-]?(\d{2})(\d{2})(\d{2})(?!\d)", RegexOptions.Compiled),
        // 2026-11-29 21:00:00 / 2026-11-29 21-00-00 / 2026/11/29_21:00:00
        new(@"(?<!\d)(\d{4})[-/](\d{2})[-/](\d{2})[ _T](\d{2})[:;-](\d{2})[:;-](\d{2})(?!\d)", RegexOptions.Compiled),
        // 20261129_2100（HHMM まで）
        new(@"(?<!\d)(\d{4})(\d{2})(\d{2})[_-](\d{2})(\d{2})(?!\d)", RegexOptions.Compiled),
        // 2026-11-29 21-00 / 2026-11-29 21:00（秒なし）
        new(@"(?<!\d)(\d{4})[-/](\d{2})[-/](\d{2})[ _T](\d{2})[:;-](\d{2})(?!\d)", RegexOptions.Compiled),
        // 20261129（日付のみ）
        new(@"(?<!\d)(\d{4})(\d{2})(\d{2})(?!\d)", RegexOptions.Compiled),
        // 2026-11-29（日付のみ）
        new(@"(?<!\d)(\d{4})[-/](\d{2})[-/](\d{2})(?!\d)", RegexOptions.Compiled),
    };

    public static bool TryParse(string? text, out DateTime result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        foreach (var pattern in Patterns)
        {
            foreach (Match m in pattern.Matches(text))
            {
                int captured = m.Groups.Count - 1; // グループ0（全体）を除く
                int year = int.Parse(m.Groups[1].Value);
                int month = int.Parse(m.Groups[2].Value);
                int day = int.Parse(m.Groups[3].Value);
                int hour = captured >= 4 ? int.Parse(m.Groups[4].Value) : 0;
                int minute = captured >= 5 ? int.Parse(m.Groups[5].Value) : 0;
                int second = captured >= 6 ? int.Parse(m.Groups[6].Value) : 0;
                try
                {
                    result = new DateTime(year, month, day, hour, minute, second);
                    return true;
                }
                catch (ArgumentOutOfRangeException)
                {
                    // 数字の並びは合ったが日付として不正。次の候補を探す
                }
            }
        }
        return false;
    }
}
