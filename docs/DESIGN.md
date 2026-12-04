# SymplyStamp 設計メモ

ユーザーの実装仕様書（2026-11-29）に基づく。要点と、仕様の範囲で決めた解釈を残す。

## 技術スタック（仕様指定）
- C# / .NET Framework 4.8、UI は **Windows Forms**（シリーズで初めて。起動速度と標準コントロールの簡素さを優先する仕様判断）
- 単一 exe + Core DLL、レジストリ非依存。設定は exe と同階層の JSON（ポータブル）
- DPI は PerMonitorV2（app.manifest + app.config の DpiAwareness）

## 画面（1画面完結、初期 480x420 目安）
- Source: ドロップで元ファイルの作成・更新日時を取得。ファイル名抽出ボタン＋貼り付け欄。
  DateTimePicker（yyyy/MM/dd HH:mm:ss）で表示・手修正。基準モードのラジオ3種。
- オプション: 作成を変更（既定 ON）／更新を変更（既定 ON）／アクセスも同期（既定 OFF）
- Target: D&D 即適用（複数・フォルダ再帰）。読み取り専用は一時解除→書換→復元。
  ログに「ファイル名: 項目 変更前 → 変更後」。失敗は行単位で表示し継続。
- フッター: 直前バッチの Undo（変更前の3点をメモリ保持）＋件数表示。

## 仕様解釈として決めた点
- 「個別に保持」モードでは、アクセス日時も元ファイルのアクセス日時を使う
  （Source の読み取りは作成・更新に加えアクセスも取る）。
- ファイル名抽出は1つの日時しか得られないため、抽出時は自動で「更新日時を基準」
  モードに切り替えて単一基準として適用する。
- 日付のみのパターン（YYYYMMDD 等）は 00:00:00 とする。
  HHMM まで（20261129_2100、2026-11-29 21-00）も、編集後のファイル名でよくある形式に合わせて対応。
- 基準が未セットのまま Target に落とした場合は、誤爆防止のため適用せずログで知らせる
  （確認ダイアログは出さない、という仕様の即時性は維持）。
- DateTimePicker の下限（1753年）より古いファイル時刻は、表示上だけ下限に丸める。

## 構成
- `src/SymplyStamp.Core`: FilenameDateParser / PlanBuilder / TimestampApplier / UndoStore /
  TargetExpander / StampSettings（UI 非依存、テスト対象）
- `src/SymplyStamp`: WinForms 画面（コードで構築、デザイナ不使用）
- `tests/SymplyStamp.Core.Tests`: 依存なしの検証ハーネス（CI で実行）
