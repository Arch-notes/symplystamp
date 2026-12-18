using System.Reflection;
using SymplyStamp.Core;

namespace SymplyStamp;

/// <summary>
/// SymplyStamp のメイン画面（1画面完結）。
/// 上 = Source（基準日時のスポイト）、中 = 適用オプション、
/// 下 = Target（ドロップで一覧に追加し、「変更する」で適用）と結果表示。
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
    private readonly DataGridView _grid = new();
    private readonly Button _applyButton = new();
    private readonly Button _clearButton = new();
    private readonly Button _undoButton = new();
    private readonly Label _status = new();

    private readonly StampSettings _settings = StampSettings.Load(StampSettings.DefaultPath);
    private readonly UndoStore _undo = new();
    private readonly List<TargetRow> _targets = new();
    private FileTimes? _sourceTimes;
    private bool _baseSet;
    private bool _updating; // プログラム側の変更でイベントが連鎖しないようにする

    private const string TimeFormat = "yyyy/MM/dd HH:mm:ss";

    /// <summary>Target 一覧の1行分。</summary>
    private sealed class TargetRow
    {
        public TargetRow(string path, FileTimes before, DataGridViewRow gridRow)
        {
            Path = path;
            Before = before;
            GridRow = gridRow;
        }

        public string Path { get; }
        public FileTimes Before { get; set; }
        public bool Applied { get; set; }
        public DataGridViewRow GridRow { get; }
    }

    public MainForm(string[]? args = null)
    {
        Text = "SymplyStamp";
        ClientSize = new Size(780, 720);
        MinimumSize = new Size(660, 580);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Yu Gothic UI", 9f);
        Icon = LoadAppIcon();
        BuildLayout();
        LoadSettings();
        FormClosing += (_, _) => SaveSettings();
        if (args is { Length: > 0 })
            ApplyStartupArgs(args);
    }

    /// <summary>埋め込みリソースの app.ico をフォームアイコンとして読み込む。</summary>
    private static Icon? LoadAppIcon()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("SymplyStamp.app.ico");
        return stream is null ? null : new Icon(stream);
    }

    /// <summary>
    /// コマンドライン引数を画面へ反映する。
    /// --source &lt;path&gt; は Source へのドロップ、--from-name &lt;name&gt; は
    /// ファイル名からの日時抽出、その他のパスは Target 一覧への追加として扱う。
    /// </summary>
    private void ApplyStartupArgs(string[] args)
    {
        var targets = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--source" && i + 1 < args.Length)
                OnSourceDrop(new[] { args[++i] });
            else if (args[i] == "--from-name" && i + 1 < args.Length)
            {
                _nameText.Text = args[++i];
                OnExtractFromName();
            }
            else
                targets.Add(args[i]);
        }
        if (targets.Count > 0)
            OnTargetDrop(targets.ToArray());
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
        _chkAccess.CheckedChanged += (_, _) => UpdateAccessColumnVisibility();
        return bar;
    }

    private GroupBox BuildTargetGroup()
    {
        var group = new GroupBox { Text = "Target（ドロップで追加 →「変更する」で適用）", Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        group.Controls.Add(layout);

        var dropLabel = new Label
        {
            Text = "書き換えたいファイルをここにドロップ（複数・フォルダ可）。下の一覧に追加されます",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.Gray,
        };
        var dropPanel = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, AllowDrop = true };
        dropPanel.Controls.Add(dropLabel);
        WireDrop(dropPanel, OnTargetDrop);
        WireDrop(dropLabel, OnTargetDrop);
        layout.Controls.Add(dropPanel, 0, 0);

        var buttonRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 6, 0, 6) };
        _applyButton.Text = "変更する";
        _applyButton.Width = 160;
        _applyButton.Height = 32;
        _applyButton.Enabled = false;
        _applyButton.Click += (_, _) => OnApply();
        buttonRow.Controls.Add(_applyButton);
        _clearButton.Text = "一覧をクリア";
        _clearButton.AutoSize = true;
        _clearButton.Height = 32;
        _clearButton.Click += (_, _) => OnClearTargets();
        buttonRow.Controls.Add(_clearButton);
        layout.Controls.Add(buttonRow, 0, 1);

        BuildGrid();
        layout.Controls.Add(_grid, 0, 2);
        return group;
    }

    private void BuildGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colName",
            HeaderText = "ファイル名",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = 160,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colCreation",
            HeaderText = "作成日時",
            Width = 175,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colWrite",
            HeaderText = "更新日時",
            Width = 175,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colAccess",
            HeaderText = "アクセス日時",
            Width = 175,
            Visible = false,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colState",
            HeaderText = "状態",
            Width = 110,
        });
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
        UpdateAccessColumnVisibility();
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

    private void UpdateAccessColumnVisibility()
    {
        if (_grid.Columns["colAccess"] is { } col)
            col.Visible = _chkAccess.Checked;
    }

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
            SetStatus("Source にはフォルダではなくファイルを指定してください");
            return;
        }
        if (!File.Exists(path)) return;

        try
        {
            _sourceTimes = FileTimes.Read(path);
        }
        catch (Exception ex)
        {
            SetStatus($"基準を読み取れませんでした: {Path.GetFileName(path)} - {ex.Message}");
            return;
        }

        _nameText.Text = Path.GetFileName(path);
        _sourceInfo.Text =
            $"{Path.GetFileName(path)}  作成 {_sourceTimes.Creation.ToString(TimeFormat)} / " +
            $"更新 {_sourceTimes.LastWrite.ToString(TimeFormat)} / " +
            $"アクセス {_sourceTimes.LastAccess.ToString(TimeFormat)}";
        RefreshBaseFromSource();
        SetStatus($"基準をセット: {Path.GetFileName(path)}");
    }

    /// <summary>ドロップされたファイルを一覧に追加する（この時点では変更しない）。</summary>
    private void OnTargetDrop(string[] paths)
    {
        var files = TargetExpander.Expand(paths);
        if (files.Count == 0)
        {
            SetStatus("対象ファイルがありません");
            return;
        }

        int added = 0, skipped = 0, unreadable = 0;
        foreach (var file in files)
        {
            if (_targets.Any(t => string.Equals(t.Path, file, StringComparison.OrdinalIgnoreCase)))
            {
                skipped++;
                continue;
            }
            FileTimes times;
            try
            {
                times = FileTimes.Read(file);
            }
            catch
            {
                unreadable++;
                continue;
            }

            int index = _grid.Rows.Add(
                Path.GetFileName(file),
                times.Creation.ToString(TimeFormat),
                times.LastWrite.ToString(TimeFormat),
                times.LastAccess.ToString(TimeFormat),
                "変更待ち");
            var row = _grid.Rows[index];
            row.Cells["colName"].ToolTipText = file;
            _targets.Add(new TargetRow(file, times, row));
            added++;
        }

        UpdateApplyButton();
        var parts = new List<string> { $"{added} 件を一覧に追加" };
        if (skipped > 0) parts.Add($"重複 {skipped} 件を除外");
        if (unreadable > 0) parts.Add($"読めないファイル {unreadable} 件を除外");
        SetStatus(string.Join(" / ", parts));
    }

    // ---------- 適用 ----------

    private void OnApply()
    {
        var pending = _targets.Where(t => !t.Applied).ToList();
        if (pending.Count == 0)
        {
            SetStatus("変更待ちのファイルがありません");
            return;
        }

        var mode = CurrentMode;
        if (mode == BaseMode.Individual && _sourceTimes == null)
        {
            SetStatus("先に Source へ元ファイルをドロップしてください");
            return;
        }
        if (mode != BaseMode.Individual && !_baseSet)
        {
            SetStatus("先に基準日時をセットしてください（Source へドロップ、またはファイル名から抽出）");
            return;
        }
        if (!_chkCreation.Checked && !_chkWrite.Checked && !_chkAccess.Checked)
        {
            SetStatus("変更する項目が選択されていません");
            return;
        }

        var plan = PlanBuilder.Build(mode, _picker.Value, _sourceTimes,
            _chkCreation.Checked, _chkWrite.Checked, _chkAccess.Checked);

        var records = new List<StampRecord>();
        int ok = 0, ng = 0;
        foreach (var target in pending)
        {
            var record = TimestampApplier.Apply(target.Path, plan);
            records.Add(record);
            if (record.Success && record.After != null)
            {
                ok++;
                target.Applied = true;
                target.Before = record.Before;
                ShowApplied(target, record, plan);
            }
            else
            {
                ng++;
                target.GridRow.Cells["colState"].Value = $"エラー: {record.Error}";
            }
        }

        _undo.SetBatch(records);
        _undoButton.Enabled = _undo.CanUndo;
        UpdateApplyButton();
        SetStatus($"{ok} 件変更" + (ng > 0 ? $" / {ng} 件エラー" : ""));
    }

    /// <summary>変更前 → 変更後を一覧に表示する。</summary>
    private static void ShowApplied(TargetRow target, StampRecord record, ApplyPlan plan)
    {
        var after = record.After!;
        target.GridRow.Cells["colCreation"].Value =
            FormatChange(record.Before.Creation, after.Creation, plan.SetCreation);
        target.GridRow.Cells["colWrite"].Value =
            FormatChange(record.Before.LastWrite, after.LastWrite, plan.SetLastWrite);
        target.GridRow.Cells["colAccess"].Value =
            FormatChange(record.Before.LastAccess, after.LastAccess, plan.SetLastAccess);
        target.GridRow.Cells["colState"].Value = "変更済み";
    }

    private static string FormatChange(DateTime before, DateTime after, bool changed)
    {
        return changed && before != after
            ? $"{before.ToString(TimeFormat)}\n→ {after.ToString(TimeFormat)}"
            : before.ToString(TimeFormat);
    }

    private void OnClearTargets()
    {
        _targets.Clear();
        _grid.Rows.Clear();
        UpdateApplyButton();
        SetStatus("一覧をクリアしました");
    }

    private void UpdateApplyButton()
    {
        _applyButton.Enabled = _targets.Any(t => !t.Applied);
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
            SetStatus("ファイル名から日時を抽出できませんでした");
            return;
        }
        _updating = true;
        _radioWrite.Checked = true; // 抽出した1つの日時を単一基準として使う
        _picker.Enabled = true;
        _picker.Value = ClampForPicker(dt);
        _updating = false;
        _baseSet = true;
        _sourceInfo.Text = $"ファイル名から抽出: {dt.ToString(TimeFormat)}";
        SetStatus($"ファイル名から基準をセット: {dt.ToString(TimeFormat)}");
    }

    /// <summary>DateTimePicker の範囲（1753年〜）に収まらない古い時刻を丸める。</summary>
    private static DateTime ClampForPicker(DateTime dt)
    {
        var min = new DateTime(1753, 1, 1);
        var max = new DateTime(9998, 12, 31, 23, 59, 59);
        return dt < min ? min : dt > max ? max : dt;
    }

    // ---------- Undo / 状態表示 ----------

    private void OnUndo()
    {
        if (!_undo.CanUndo) return;
        int ok = 0, ng = 0;
        foreach (var (path, error) in _undo.Undo())
        {
            var target = _targets.FirstOrDefault(
                t => string.Equals(t.Path, path, StringComparison.OrdinalIgnoreCase));
            if (error == null)
            {
                ok++;
                if (target != null)
                {
                    // 戻した後の現在値を読み直して一覧に反映し、変更待ちに戻す
                    try { target.Before = FileTimes.Read(path); } catch { /* 表示は元のまま */ }
                    target.Applied = false;
                    target.GridRow.Cells["colCreation"].Value = target.Before.Creation.ToString(TimeFormat);
                    target.GridRow.Cells["colWrite"].Value = target.Before.LastWrite.ToString(TimeFormat);
                    target.GridRow.Cells["colAccess"].Value = target.Before.LastAccess.ToString(TimeFormat);
                    target.GridRow.Cells["colState"].Value = "変更待ち（Undo済み）";
                }
            }
            else
            {
                ng++;
                if (target != null)
                    target.GridRow.Cells["colState"].Value = $"戻せませんでした: {error}";
            }
        }
        _undoButton.Enabled = false;
        UpdateApplyButton();
        SetStatus($"Undo: {ok} 件復元" + (ng > 0 ? $" / {ng} 件エラー" : ""));
    }

    private void SetStatus(string message)
    {
        _status.Text = message;
    }
}
