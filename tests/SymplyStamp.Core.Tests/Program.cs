using SymplyStamp.Core;

// 依存なしの簡易検証ハーネス。全ケース通過で exit 0、失敗で exit 1。
int passed = 0, failed = 0;
void Check(bool cond, string name)
{
    if (cond) { passed++; Console.WriteLine($"  ok: {name}"); }
    else { failed++; Console.WriteLine($"  FAIL: {name}"); }
}
void Eq<T>(T expected, T actual, string name) =>
    Check(EqualityComparer<T>.Default.Equals(expected, actual),
          $"{name} (expected={expected}, actual={actual})");
string Fmt(DateTime dt) => dt.ToString("yyyyMMddHHmmss");

// ---- FilenameDateParser ----
Check(FilenameDateParser.TryParse("20261129_210000_movie.mp4", out var d1), "parse YYYYMMDD_HHMMSS");
Eq("20261129210000", Fmt(d1), "value YYYYMMDD_HHMMSS");
Check(FilenameDateParser.TryParse("2026-11-29 21-00-00_news.ts", out var d2), "parse YYYY-MM-DD HH-MM-SS");
Eq("20261129210000", Fmt(d2), "value YYYY-MM-DD HH-MM-SS");
Check(FilenameDateParser.TryParse("2026/11/29 21:00:00.ts", out var d3), "parse YYYY/MM/DD HH:MM:SS");
Eq("20261129210000", Fmt(d3), "value YYYY/MM/DD HH:MM:SS");
Check(FilenameDateParser.TryParse("20261129_2100_movie.mp4", out var d4), "parse YYYYMMDD_HHMM");
Eq("20261129210000", Fmt(d4), "value YYYYMMDD_HHMM");
Check(FilenameDateParser.TryParse("2026-11-29 21-00.ts", out var d5), "parse HH-MM without seconds");
Eq("20261129210000", Fmt(d5), "value HH-MM without seconds");
Check(FilenameDateParser.TryParse("20261129.ts", out var d6), "parse date only");
Eq("20261129000000", Fmt(d6), "date only is midnight");
Check(FilenameDateParser.TryParse("2026-11-29.ts", out var d7), "parse separated date only");
Eq("20261129000000", Fmt(d7), "separated date only is midnight");
Check(!FilenameDateParser.TryParse("movie.mp4", out _), "no date -> false");
Check(!FilenameDateParser.TryParse("20261301_210000.ts", out _), "month 13 -> false");
Check(!FilenameDateParser.TryParse("", out _), "empty -> false");
Check(!FilenameDateParser.TryParse(null, out _), "null -> false");

// ---- PlanBuilder ----
var source = new FileTimes
{
    Creation = new DateTime(2026, 11, 29, 20, 0, 0),
    LastWrite = new DateTime(2026, 11, 29, 21, 0, 0),
    LastAccess = new DateTime(2026, 11, 29, 22, 0, 0),
};
var manual = new DateTime(2026, 1, 2, 3, 4, 5);
var single = PlanBuilder.Build(BaseMode.FromLastWrite, manual, source, true, true, false);
Eq(manual, single.CreationValue, "single base: creation gets base");
Eq(manual, single.LastWriteValue, "single base: write gets base");
Check(single.SetCreation && single.SetLastWrite && !single.SetLastAccess, "single base: flags");
Check(single.Any, "single base: Any");
var indiv = PlanBuilder.Build(BaseMode.Individual, manual, source, true, true, true);
Eq(source.Creation, indiv.CreationValue, "individual: creation from source");
Eq(source.LastWrite, indiv.LastWriteValue, "individual: write from source");
Eq(source.LastAccess, indiv.LastAccessValue, "individual: access from source");
var none = PlanBuilder.Build(BaseMode.FromLastWrite, manual, source, false, false, false);
Check(!none.Any, "no flags: not Any");

// ---- Applier + Undo（実ファイル） ----
string tmp = Path.Combine(Path.GetTempPath(), "symplystamp-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tmp);
try
{
    string file = Path.Combine(tmp, "target.ts");
    File.WriteAllBytes(file, new byte[16]);
    var orig = new FileTimes
    {
        Creation = new DateTime(2020, 5, 6, 7, 8, 9),
        LastWrite = new DateTime(2020, 5, 6, 7, 8, 10),
        LastAccess = new DateTime(2020, 5, 6, 7, 8, 11),
    };
    File.SetCreationTime(file, orig.Creation);
    File.SetLastWriteTime(file, orig.LastWrite);
    File.SetLastAccessTime(file, orig.LastAccess);

    var plan = PlanBuilder.Build(BaseMode.FromLastWrite, new DateTime(2026, 11, 29, 21, 0, 0), null, true, true, false);
    var record = TimestampApplier.Apply(file, plan);
    Check(record.Success, "apply succeeds");
    Eq("20261129210000", Fmt(record.After!.Creation), "creation stamped");
    Eq("20261129210000", Fmt(record.After!.LastWrite), "write stamped");
    Eq(Fmt(orig.LastAccess), Fmt(record.After!.LastAccess), "access untouched when flag off");
    Eq(Fmt(orig.LastWrite), Fmt(record.Before.LastWrite), "record keeps before");

    // 読み取り専用でも適用でき、属性が戻る
    File.SetAttributes(file, FileAttributes.ReadOnly);
    var roRecord = TimestampApplier.Apply(file,
        PlanBuilder.Build(BaseMode.FromLastWrite, new DateTime(2026, 12, 1, 0, 0, 0), null, false, true, false));
    Check(roRecord.Success, "apply to read-only file succeeds");
    Check((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0, "read-only attribute restored");
    File.SetAttributes(file, FileAttributes.Normal);

    // Undo で元の3点に戻る
    var undo = new UndoStore();
    Check(!undo.CanUndo, "undo empty at first");
    undo.SetBatch(new[] { record });
    Check(undo.CanUndo && undo.Count == 1, "undo holds the batch");
    var results = undo.Undo();
    Eq(1, results.Count, "undo returns one result");
    Check(results[0].Error == null, "undo succeeds");
    var restored = FileTimes.Read(file);
    Eq(Fmt(orig.Creation), Fmt(restored.Creation), "undo restores creation");
    Eq(Fmt(orig.LastWrite), Fmt(restored.LastWrite), "undo restores write");
    Check(!undo.CanUndo, "undo consumed");

    // 存在しないファイルはエラーとして返る（例外を投げない）
    var missing = TimestampApplier.Apply(Path.Combine(tmp, "no-such-file.ts"), plan);
    Check(!missing.Success && missing.Error != null, "missing file -> error record");

    // ---- TargetExpander ----
    string sub = Path.Combine(tmp, "sub");
    Directory.CreateDirectory(sub);
    File.WriteAllBytes(Path.Combine(sub, "nested.ts"), new byte[1]);
    var expanded = TargetExpander.Expand(new[] { tmp });
    Check(expanded.Contains(file), "expand includes root file");
    Check(expanded.Contains(Path.Combine(sub, "nested.ts")), "expand includes nested file");
    Eq(0, TargetExpander.Expand(new[] { Path.Combine(tmp, "nope") }).Count, "expand ignores missing paths");
}
finally
{
    try { Directory.Delete(tmp, recursive: true); } catch { }
}

// ---- StampSettings の保存先解決 ----
Eq(Path.Combine(@"C:\app", "SymplyStamp.settings.json"),
    StampSettings.ResolveSettingsPath(false, @"C:\app", @"C:\Users\someone\AppData\Local"),
    "settings path: unpackaged -> exe folder");
Eq(Path.Combine(@"C:\Users\someone\AppData\Local", "SymplyStamp", "SymplyStamp.settings.json"),
    StampSettings.ResolveSettingsPath(true, @"C:\app", @"C:\Users\someone\AppData\Local"),
    "settings path: packaged -> LocalAppData");
Eq(Path.Combine(@"C:\app", "SymplyStamp.settings.json"),
    StampSettings.ResolveSettingsPath(true, @"C:\app", ""),
    "settings path: packaged without LocalAppData -> exe folder");

// Save は保存先フォルダが無ければ作る（Store 版の初回保存）
string settingsTmp = Path.Combine(Path.GetTempPath(), "symplystamp-settings-" + Guid.NewGuid().ToString("N"));
try
{
    string nested = Path.Combine(settingsTmp, "SymplyStamp", "SymplyStamp.settings.json");
    new StampSettings { SetLastAccess = true, BaseModeValue = 2 }.Save(nested);
    Check(File.Exists(nested), "settings save creates directory");
    var loaded = StampSettings.Load(nested);
    Check(loaded.SetLastAccess && loaded.BaseModeValue == 2, "settings roundtrip");
}
finally
{
    try { Directory.Delete(settingsTmp, recursive: true); } catch { }
}

Console.WriteLine($"passed={passed} failed={failed}");
return failed == 0 ? 0 : 1;
