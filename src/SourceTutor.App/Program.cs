using System.Windows.Forms;
using SourceTutor.App.Forms;
using SourceTutor.Core.Data;
using SourceTutor.Core.Services;

namespace SourceTutor.App;

/// <summary>アプリの入口。設定を読み、DB に繋がることを確かめてからメイン画面を開く。</summary>
internal static class Program
{
    /// <summary>起動と同時に一括登録の画面を開くための引数。</summary>
    private const string BulkArgument = "--bulk";

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ShowFatal(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ShowFatal(e.ExceptionObject as Exception);

        var config = AppConfig.Load();
        var services = new AppServices(config);

        if (!services.Database.TryConnect(out var message))
        {
            MessageBox.Show(
                "データベースに接続できません。" + Environment.NewLine + Environment.NewLine
                + message + Environment.NewLine + Environment.NewLine
                + "接続先: " + config.ConnectionString + Environment.NewLine
                + "設定元: " + config.SourceDescription + Environment.NewLine + Environment.NewLine
                + "build\\setup-database.ps1 を実行して、データベースを作成してください。",
                "ソースコード解説手順書ジェネレーター", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // 「--bulk」を付けて起動すると、一括登録の画面だけを開く
        // （たくさんのフォルダーをまとめて取り込むときの近道。ショートカットにも使える）
        if (args.Any(a => string.Equals(a, BulkArgument, StringComparison.OrdinalIgnoreCase)))
        {
            Application.Run(new BulkRegisterForm(services));
            return;
        }

        Application.Run(new MainForm(services));
    }

    private static void ShowFatal(Exception? ex)
    {
        if (ex is null)
        {
            return;
        }

        MessageBox.Show(
            "予期しないエラーが発生しました。" + Environment.NewLine + Environment.NewLine + ex.Message,
            "ソースコード解説手順書ジェネレーター", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
