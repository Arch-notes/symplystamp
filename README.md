# SymplyStamp

動画編集後のタイムスタンプ合わせに。編集やエンコードで失われたファイルのタイムスタンプを、
元ファイルからのドラッグ＆ドロップで一瞬で復元・同期する単機能ツール。
Symply シリーズ4作目（SymplyDiff / SymplyCopy / SymplySum に続く）。

## 状態

2026-12-20 に Microsoft Store で公開済み（無料）：
[SymplyStamp タイムスタンプ変更ツール](https://apps.microsoft.com/detail/9n4rcslz7zfb)

ZIP 版は [Releases](https://github.com/Arch-notes/symplystamp/releases) から入手できます
（インストール不要。スマート アプリ コントロールがオンの環境では ZIP 版が
ブロックされる場合があるため、Store 版を推奨します）。

## 使い方

1. **Source** に、編集前の元ファイルを1つドロップする。
   作成日時と更新日時が読み取られ、基準日時としてセットされる。
   - 基準の取り方は「更新日時を基準（既定）／作成日時を基準／個別に保持」から選べる。
   - 元ファイルが無い場合は、ファイル名（例: `20261129_210000_movie.mp4`）を貼って
     「日時抽出」を押すと、名前の中の日時を基準にできる。日時ピッカーでの手修正も可。
2. **Target** に、書き換えたいファイルをドロップする（複数・フォルダ可）。
   ドロップしたファイルは下の一覧に追加され、現在のタイムスタンプが表示される。
   「変更する」ボタンを押すと適用され、一覧に変更前 → 変更後が表示される。
   - 変更する項目は「作成日時／更新日時／アクセス日時」のチェックで選ぶ。
   - 読み取り専用ファイルは一時解除して書き換え、属性を元に戻す。
   - 失敗したファイルは一覧の状態欄に理由が出て、残りの処理は続く。
3. 間違えたら **「直前の操作を元に戻す (Undo)」** で、直前のバッチ分を元のタイムスタンプへ復元できる。

## コマンドライン引数（任意）

- `SymplyStamp.exe <ファイル...>` … 対象ファイル／フォルダを Target 一覧に追加して起動
- `--source <パス>` … 元ファイルを Source へドロップしたのと同じ状態で起動
- `--from-name <ファイル名>` … ファイル名から基準日時を抽出して起動

## 動作環境・配布

- Windows 10 / 11、.NET Framework 4.8（OS 標準搭載、追加インストール不要）
- 配布物は `SymplyStamp.exe` + `SymplyStamp.Core.dll`。レジストリは使わない。
  設定は exe と同じフォルダの `SymplyStamp.settings.json` に保存される（ポータブル動作）。
  Microsoft Store 版では `%LOCALAPPDATA%\SymplyStamp\` に保存される。

## ビルド

```
dotnet build src/SymplyStamp/SymplyStamp.csproj -c Release
dotnet run --project tests/SymplyStamp.Core.Tests -c Release
```

## ライセンス

MIT
