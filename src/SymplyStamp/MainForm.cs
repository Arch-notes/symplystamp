using SymplyStamp.Core;

namespace SymplyStamp;

/// <summary>
/// SymplyStamp のメイン画面（1画面完結）。
/// 上 = Source（基準日時のスポイト）、中 = 適用オプション、下 = Target（D&D で即適用）とログ。
/// </summary>
public sealed class MainForm : Form
{
    private readonly DateTimePicker _picker = new();
    private readonly RadioButton _radioWrite = new();
    private readonly RadioButton _radioCreation = new();
    private readonly RadioButton _radioIndividual = new();
    private readonly CheckBox _chkCreation = new();
    private readonly CheckBox _chkWrite = new();
    private readonly CheckBox _chkAccess = new();
    private readonly TextBox _nameText = new();
    private readonly Label _sourceInfo = new();
    private readonly ListBox _log = new();
    private readonly Button _undoButton = new();
    private readonly Label _status = new();

    private readonly StampSettings _settings = StampSettings.Load(StampSettings.DefaultPath);
    private readonly UndoStore _undo = new();
    private FileTimes? _sourceTimes;
    private bool _baseSet;
    private bool _updating; // プログラム側の変更でイベントが連鎖しないようにする

    private const string TimeFormat = "yyyy/MM/dd HH:mm:ss";

    public MainForm()
    {
        Text = "SymplyStamp";
        ClientSize = new Size(464, 430);
        MinimumSize = new Size(440, 400);
        Font = new Font("Yu Gothic UI", 9f);
        BuildLayout();
        LoadSettings();
        FormClosing += (_, _) => SaveSettings();
    }

    // ---------- レイアウト ----------

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            ColumnCount = 1,
            RowCount = 4,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        root.Controls.Add(BuildSourceGroup(), 0, 0);
        root.Controls.Add(BuildOptionsBar(), 0, 1);
        root.Controls.Add(BuildTargetGroup(), 0, 2);
        root.Controls.Add(BuildFooter(), 0, 3);
    }

    private GroupBox BuildSourceGroup()
    {
        var group = new GroupBox { Text = "Source（基準日時）", Dock = DockStyle.Fill, AutoSize = true };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true, Padding = new Padding(6) };
        group.Controls.Add(layout);

        var dropLabel = new Label
        {
            Text = "元ファイルをここにドロップ",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.Gray,
        };
        var dropPanel = new Panel { Height = 42, Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, AllowDrop = true };
        dropPanel.Controls.Add(dropLabel);
        WireDrop(dropPanel, OnSourceDrop);
        WireDrop(dropLabel, OnSourceDrop);
        layout.Controls.Add(dropPanel);

        _sourceInfo.Text = "（未設定）";
        _sourceInfo.AutoSize = true;
        _sourceInfo.Margin = new Padding(0, 4, 0, 0);
        layout.Controls.Add(_sourceInfo);

        var nameRow = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        nameRow.Controls.Add(new Label { Text = "ファイル名から:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        _nameText.Dock = DockStyle.Fill;
        nameRow.Controls.Add(_nameText, 1, 0);
        var extractButton = new Button { Text = "日時抽出", AutoSize = true };
        extractButton.Click += (_, _) => OnExtractFromName();
        nameRow.Controls.Add(extractButton, 2, 0);
        layout.Controls.Add(nameRow);

        var baseRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        baseRow.Controls.Add(new Label { Text = "基準日時:", AutoSize = true });
        _picker.Format = DateTimePickerFormat.Custom;
        _picker.CustomFormat = TimeFormat;
        _picker.ShowUpDown = true;
        _picker.Width = 172;
        _picker.ValueChanged += (_, _) => { if (!_updating) _baseSet = true; };
        baseRow.Controls.Add(_picker);
        layout.Controls.Add(baseRow);

        var radioRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        _radioWrite.Text = "更新日時を基準";
        _radioCreation.Text = "作成日時を基準";
        _radioIndividual.Text = "個別に保持";
        foreach (var radio in new[] { _radioWrite, _radioCreation, _radioIndividual })
        {
            radio.AutoSize = true;
            radio.CheckedChanged += (_, _) => OnBaseModeChanged();
            radioRow.Controls.Add(radio);
        }
        layout.Controls.Add(radioRow);
        return group;
    }

    private FlowLayoutPanel BuildOptionsBar()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
        _chkCreation.Text = "作成日時を変更";
        _chkWrite.Text = "更新日時を変更";
        _chkAccess.Text = "アクセス日時も同期";
        foreach (var chk in new[] { _chkCreation, _chkWrite, _chkAccess })
        {
            chk.AutoSize = true;
            bar.Controls.Add(chk);
        }
        return bar;
    }

    private GroupBox BuildTargetGroup()
    {
        var group = new GroupBox { Text = "Target（ドロップで即適用）", Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        group.Controls.Add(layout);

        var dropLabel = new Label
        {
            Text = "書き換えたいファイルをここにドロップ（複数・フォルダ可）",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.Gray,
        };
        var dropPanel = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, AllowDrop = true };
        dropPanel.Controls.Add(dropLabel);
        WireDrop(dropPanel, OnTargetDrop);
        WireDrop(dropLabel, OnTargetDrop);
        layout.Controls.Add(dropPanel, 0, 0);

        _log.Dock = DockStyle.Fill;
        _log.HorizontalScrollbar = true;
        _log.Margin = new Padding(0, 6, 0, 0);
        layout.Controls.Add(_log, 0, 1);
        return group;
    }

    private FlowLayoutPanel BuildFooter()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
        _undoButton.Text = "直前の操作を元に戻す (Undo)";
        _undoButton.AutoSize = true;
        _undoButton.Enabled = false;
        _undoButton.Click += (_, _) => OnUndo();
        bar.Controls.Add(_undoButton);
        _status.AutoSize = true;
        _status.Margin = new Padding(12, 6, 0, 0);
        bar.Controls.Add(_status);
        return bar;
    }

    // ---------- 設定 ----------

    private void LoadSettings()
    {
        _updating = true;
        _chkCreation.Checked = _settings.SetCreation;
        _chkWrite.Checked = _settings.SetLastWrite;
        _chkAccess.Checked = _settings.SetLastAccess;
        var radio = (BaseMode)_settings.BaseModeValue switch
        {
            BaseMode.FromCreation => _radioCreation,
            BaseMode.Individual => _radioIndividual,
            _ => _radioWrite,
        };
        radio.Checked = true;
        _updating = false;
        _picker.Enabled = CurrentMode != BaseMode.Individual;
    }

    private void SaveSettings()
    {
        _settings.SetCreation = _chkCreation.Checked;
        _settings.SetLastWrite = _chkWrite.Checked;
        _settings.SetLastAccess = _chkAccess.Checked;
        _settings.BaseModeValue = (int)CurrentMode;
        _settings.Save(StampSettings.DefaultPath);
    }

    private BaseMode CurrentMode =>
        _radioCreation.Checked ? BaseMode.FromCreation :
        _radioIndividual.Checked ? BaseMode.Individual :
        BaseMode.FromLastWrite;

    // ---------- D&D ----------

    private static void WireDrop(Control control, Action<string[]> onDrop)
    {
        control.DragEnter += (_, e) =>
            e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        control.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths)
                onDrop(paths);
        };
    }

    private void OnSourceDrop(string[] paths)
    {
        if (paths.Length == 0) return;
        string path = paths[0];
        if (Directory.Exists(path))
        {
            Log("Source にはフォルダではなくファイルを指定してください");
            return;
        }
        if (!File.Exists(path)) return;

        try
        {
            _sourceTimes = FileTimes.Read(path);
        }
        catch (Exception ex)
        {
            Log($"基準を読み取れませんでした: {Path.GetFileName(path)} - {ex.Message}");
            return;
        }

        _nameText.Text = Path.GetFileName(path);
        _sourceInfo.Text =
            $"{Path.GetFileName(path)}  作成 {_sourceTimes.Creation.ToString(TimeFormat)} / 更新 {_sourceTimes.LastWrite.ToString(TimeFormat)}";
        RefreshBaseFromSource();
        Log($"基準をセット: {Path.GetFileName(path)}");
    }

    private void OnTargetDrop(string[] paths)
    {
        var mode = CurrentMode;
        if (mode == BaseMode.Individual && _sourceTimes == null)
        {
            Log("先に Source へ元ファイルをドロップしてください");
            return;
        }
        if (mode != BaseMode.Individual && !_baseSet)
        {
            Log("先に基準日時をセットしてください（Source へドロップ、またはファイル名から抽出）");
            return;
        }
        if (!_chkCreation.Checked && !_chkWrite.Checked && !_chkAccess.Checked)
        {
            Log("変更する項目が選択されていません");
            return;
        }

        var files = TargetExpander.Expand(paths);
        if (files.Count == 0)
        {
            Log("対象ファイルがありません");
            return;
        }

        var plan = PlanBuilder.Build(mode, _picker.Value, _sourceTimes,
            _chkCreation.Checked, _chkWrite.Checked, _chkAccess.Checked);

        var records = new List<StampRecord>();
        int ok = 0, ng = 0;
        foreach (var file in files)
        {
            var record = TimestampApplier.Apply(file, plan);
            records.Add(record);
            if (record.Success) { ok++; Log(FormatApplied(record, plan)); }
            else { ng++; Log($"{Path.GetFileName(file)}: エラー - {record.Error}"); }
        }

        _undo.SetBatch(records);
        _undoButton.Enabled = _undo.CanUndo;
        _status.Text = $"{ok} 件適用" + (ng > 0 ? $" / {ng} 件エラー" : "");
    }

    private static string FormatApplied(StampRecord record, ApplyPlan plan)
    {
        var parts = new List<string>();
        if (plan.SetCreation && record.After != null)
            parts.Add($"作成 {record.Before.Creation.ToString(TimeFormat)} → {record.After.Creation.ToString(TimeFormat)}");
        if (plan.SetLastWrite && record.After != null)
            parts.Add($"更新 {record.Before.LastWrite.ToString(TimeFormat)} → {record.After.LastWrite.ToString(TimeFormat)}");
        if (plan.SetLastAccess && record.After != null)
            parts.Add($"アクセス {record.Before.LastAccess.ToString(TimeFormat)} → {record.After.LastAccess.ToString(TimeFormat)}");
        return $"{Path.GetFileName(record.Path)}: " + string.Join(" / ", parts);
    }

    // ---------- 基準日時の操作 ----------

    private void OnBaseModeChanged()
    {
        if (_updating) return;
        RefreshBaseFromSource();
    }

    private void RefreshBaseFromSource()
    {
        _picker.Enabled = CurrentMode != BaseMode.Individual;
        if (_sourceTimes == null) return;
        _updating = true;
        _picker.Value = ClampForPicker(CurrentMode == BaseMode.FromCreation
            ? _sourceTimes.Creation
            : _sourceTimes.LastWrite);
        _updating = false;
        _baseSet = true;
    }

    private void OnExtractFromName()
    {
        if (!FilenameDateParser.TryParse(_nameText.Text, out var dt))
        {
            Log("ファイル名から日時を抽出できませんでした");
            return;
        }
        _updating = true;
        _radioWrite.Checked = true; // 抽出した1つの日時を単一基準として使う
        _picker.Enabled = true;
        _picker.Value = ClampForPicker(dt);
        _updating = false;
        _baseSet = true;
        Log($"ファイル名から基準をセット: {dt.ToString(TimeFormat)}");
    }

    /// <summary>DateTimePicker の範囲（1753年〜）に収まらない古い時刻を丸める。</summary>
    private static DateTime ClampForPicker(DateTime dt)
    {
        var min = new DateTime(1753, 1, 1);
        var max = new DateTime(9998, 12, 31, 23, 59, 59);
        return dt < min ? min : dt > max ? max : dt;
    }

    // ---------- Undo / ログ ----------

    private void OnUndo()
    {
        if (!_undo.CanUndo) return;
        int ok = 0, ng = 0;
        foreach (var (path, error) in _undo.Undo())
        {
            if (error == null) { ok++; Log($"元に戻しました: {Path.GetFileName(path)}"); }
            else { ng++; Log($"戻せませんでした: {Path.GetFileName(path)} - {error}"); }
        }
        _undoButton.Enabled = false;
        _status.Text = $"Undo: {ok} 件復元" + (ng > 0 ? $" / {ng} 件エラー" : "");
    }

    private void Log(string message)
    {
        _log.Items.Add(message);
        _log.TopIndex = _log.Items.Count - 1;
    }
}
