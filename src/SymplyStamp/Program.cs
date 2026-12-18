namespace SymplyStamp;

internal static class Program
{
    // コマンドライン引数（任意）:
    //   --source <path>     元ファイルを Source へドロップしたのと同じ状態にする
    //   --from-name <name>  ファイル名から基準日時を抽出する
    //   <path> ...          対象ファイル／フォルダを Target 一覧に追加する
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm(args));
    }
}
