using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// ASP.NET Core（Web アプリ）を Visual Studio で作るときの操作を、そのまま追える文章にする。
///
/// WinForms と違うのは主に次の 4 点で、この部分だけを差し替える。
///   ・プロジェクトのテンプレートが「ASP.NET Core Web アプリ」で、作成時に認証・HTTPS を選ぶ
///   ・画面が .cshtml（見た目）と .cshtml.cs（処理）の 2 枚 1 組になる
///   ・実行すると、ウィンドウではなくブラウザーが開く（URL は launchSettings.json で決まる）
///   ・wwwroot に置いたファイルは、ビルドしなくてもそのまま配られる
/// </summary>
public static class AspNetGuide
{
    /// <summary>Visual Studio で Web アプリを作るときに必要なワークロード。</summary>
    public const string WorkloadName = "ASP.NET と Web 開発";

    /// <summary>プロジェクト作成のダイアログで選ぶ内容。</summary>
    public static List<string> CreateWebProject(ProjectDescriptor project)
    {
        var steps = new List<string>
        {
            $"追加の設定画面では、[認証の種類] を {DescribeAuthentication(project)} にする。",
            "[HTTPS 用の構成] にチェックを入れる（開発用の証明書が自動で作られる）。",
            "[Docker を有効にする] はチェックを外す。",
        };

        if (project.AspNet == AspNetStyle.RazorPages)
        {
            steps.Add("このテンプレートを選ぶと、Pages フォルダーと Index / Privacy / Error の 3 ページ、"
                      + "共通の枠になる Shared\\_Layout.cshtml、wwwroot（静的ファイル）が一緒に作られる。");
        }
        else if (project.AspNet == AspNetStyle.Mvc)
        {
            steps.Add("このテンプレートを選ぶと、Controllers / Views / Models の 3 フォルダーと、"
                      + "共通の枠になる Views\\Shared\\_Layout.cshtml、wwwroot が一緒に作られる。");
        }

        steps.Add("作成直後にできるサンプルのページ（Index / Privacy / Error など）は、"
                  + "この手順書で同じ名前のページを作る場合はそのまま使い、作らない場合は削除してよい。");
        steps.Add("F5 を押すと、この時点でもテンプレートの画面がブラウザーに表示される（まず動く状態から始める）。");
        return steps;
    }

    private static string DescribeAuthentication(ProjectDescriptor project) =>
        project.Packages.Any(p => p.PackageId.Contains("OpenIdConnect", StringComparison.OrdinalIgnoreCase))
            ? "[なし] にする（このアプリはサインインを自分で組み立てるので、テンプレートの認証は使わない）"
            : "[なし]";

    /// <summary>Razor ページ（.cshtml と .cshtml.cs の 2 枚 1 組）を追加する。</summary>
    public static List<string> AddRazorPage(SourceFileRecord file, string projectName, bool hasPageModel)
    {
        var folder = VisualStudioGuide.StripProjectPrefix(file.DirectoryPath, projectName);
        var target = string.IsNullOrEmpty(folder) ? $"{projectName}（プロジェクト名）" : $"{projectName} の {folder} フォルダー";
        var pageName = Path.GetFileNameWithoutExtension(file.FileName);

        var steps = new List<string>
        {
            $"[ソリューション エクスプローラー] で {target} を右クリックし、[追加] > [新しい項目]（Ctrl+Shift+A）を選ぶ。",
            "左の一覧から [C#] > [ASP.NET Core] > [Web] > [Razor ページ - 空] を選ぶ。",
            $"[名前] に {pageName} と入力して [追加] を押す。",
        };

        if (hasPageModel)
        {
            steps.Add($"{file.FileName} と {file.FileName}.cs の 2 つが同時に作られる。"
                      + "前者が「見た目（HTML）」、後者が「処理（PageModel）」で、必ず対になる。");
            steps.Add($"まず {file.FileName} を開き、中身をすべて選択（Ctrl+A）して削除してから、下の内容を貼り付ける。");
            steps.Add($"続けて、次の手順で {file.FileName}.cs を書く。");
        }
        else
        {
            steps.Add("一緒に作られた .cshtml.cs は、このページでは使わないので削除してよい"
                      + "（処理を書かない、表示だけのページ）。");
            steps.Add("開いた .cshtml の中身をすべて選択（Ctrl+A）して削除し、下の内容を貼り付ける。");
        }

        steps.Add("Ctrl+S で保存する。");
        return steps;
    }

    /// <summary>ページの処理（PageModel）を書く。</summary>
    public static List<string> AddPageModel(SourceFileRecord file, string pageFileName) =>
    [
        $"前の手順で {pageFileName} と一緒に作られた {file.FileName} を、[ソリューション エクスプローラー] で開く"
            + $"（{pageFileName} の左の ▶ をクリックすると下に出てくる）。",
        "自動で入っているひな形（class と OnGet）をすべて選択（Ctrl+A）して削除し、下のコードを貼り付ける。",
        "Ctrl+S で保存する。",
    ];

    /// <summary>レイアウト・共通設定（_Layout.cshtml など）を追加する。</summary>
    public static List<string> AddRazorSupportFile(SourceFileRecord file, string projectName)
    {
        var folder = VisualStudioGuide.StripProjectPrefix(file.DirectoryPath, projectName);
        var target = string.IsNullOrEmpty(folder) ? $"{projectName}（プロジェクト名）" : $"{projectName} の {folder} フォルダー";
        var dialog = file.FileName switch
        {
            "_Layout.cshtml" => "[C#] > [ASP.NET Core] > [Web] > [Razor レイアウト]",
            "_ViewStart.cshtml" => "[C#] > [ASP.NET Core] > [Web] > [Razor ビューの開始]",
            "_ViewImports.cshtml" => "[C#] > [ASP.NET Core] > [Web] > [Razor ビューのインポート]",
            _ => "[C#] > [ASP.NET Core] > [Web] > [Razor ビュー - 空]",
        };

        return
        [
            $"[ソリューション エクスプローラー] で {target} を右クリックし、[追加] > [新しい項目]（Ctrl+Shift+A）を選ぶ。",
            $"左の一覧から {dialog} を選ぶ。",
            $"[名前] に {file.FileName} と入力して [追加] を押す（テンプレートが作成済みなら、そのファイルを開く）。",
            "中身をすべて選択（Ctrl+A）して削除し、下の内容を貼り付けて Ctrl+S で保存する。",
        ];
    }

    /// <summary>コントローラーを追加する。</summary>
    public static List<string> AddController(SourceFileRecord file, string projectName)
    {
        var folder = VisualStudioGuide.StripProjectPrefix(file.DirectoryPath, projectName);
        var target = string.IsNullOrEmpty(folder) ? $"{projectName}（プロジェクト名）" : $"{projectName} の {folder} フォルダー";
        return
        [
            $"[ソリューション エクスプローラー] で {target} を右クリックし、[追加] > [コントローラー] を選ぶ。",
            "[MVC コントローラー - 空]（API だけなら [API コントローラー - 空]）を選んで [追加] を押す。",
            $"[名前] に {Path.GetFileNameWithoutExtension(file.FileName)} と入力して [追加] を押す。",
            "自動で入っているひな形をすべて選択（Ctrl+A）して削除し、下のコードを貼り付けて Ctrl+S で保存する。",
        ];
    }

    /// <summary>wwwroot に静的ファイルを置く。</summary>
    public static List<string> AddStaticFile(SourceFileRecord file, string projectName)
    {
        var folder = VisualStudioGuide.StripProjectPrefix(file.DirectoryPath, projectName);
        var target = string.IsNullOrEmpty(folder) ? $"{projectName} の wwwroot" : $"{projectName} の {folder} フォルダー";
        return
        [
            $"[ソリューション エクスプローラー] で {target} を右クリックし、[追加] > [新しい項目] を選ぶ。",
            $"ファイルの種類に合うテンプレート（スタイルシート／JavaScript ファイル／テキスト ファイル）を選び、[名前] に {file.FileName} と入力して [追加] を押す。",
            "中身をすべて選択（Ctrl+A）して削除し、下の内容を貼り付けて Ctrl+S で保存する。",
            "※ wwwroot に置いたファイルは、ビルドしなくてもそのまま配られる（URL は wwwroot を基準にした相対パス）。",
        ];
    }

    /// <summary>実行して、ブラウザーで確かめる。</summary>
    public static List<string> Run(string projectName, LaunchProfileInfo? profile)
    {
        var url = profile?.FirstUrl;
        var steps = new List<string>
        {
            $"[ソリューション エクスプローラー] で {projectName} を右クリックし、[スタートアップ プロジェクトに設定] を選ぶ。",
            "ツールバーの緑の ▶ の横で、実行プロファイルが "
                + (profile is null ? "プロジェクト名（IIS Express ではない方）" : profile.Name) + " になっていることを確認する。",
            "F5 を押す（デバッグ付き実行）。ビルドが終わると、既定のブラウザーが自動で開く。",
            url is null
                ? "ブラウザーのアドレス欄に http://localhost:ポート番号 が入り、トップページが表示される。"
                : $"ブラウザーのアドレス欄が {url} になり、トップページが表示される。",
            "止めるときは Visual Studio の赤い ■ [デバッグの停止]（Shift+F5）を押す。ブラウザーを閉じただけでは、アプリは動いたままになる。",
            $"（コマンドで動かす場合）ターミナルでプロジェクトのフォルダーへ移動し、dotnet run を実行する。"
                + (url is null ? string.Empty : $" 表示された URL（{url}）をブラウザーで開く。"),
        };

        return steps;
    }

    /// <summary>初回だけ必要になる HTTPS の開発用証明書。</summary>
    public static List<string> TrustDevelopmentCertificate() =>
    [
        "初めて HTTPS の ASP.NET Core アプリを実行すると、「開発証明書を信頼しますか」と聞かれる。[はい] を選ぶ。",
        "聞かれずにブラウザー側で警告が出る場合は、ターミナルで dotnet dev-certs https --trust を実行してから、ブラウザーを開き直す。",
    ];

    /// <summary>Web アプリで実行時によくあるつまずき。</summary>
    public static List<(string Symptom, string Cause, string Fix)> CommonWebIssues(AspNetStyle style)
    {
        var list = new List<(string, string, string)>
        {
            ("ブラウザーに 404（ページが見つかりません）と出る",
                style == AspNetStyle.RazorPages
                    ? "URL とファイルの場所が合っていない。Razor Pages の URL は Pages フォルダーからの相対パスで決まる（Pages\\Expense\\List.cshtml → /Expense/List）。"
                    : "ルーティングの指定と、コントローラー・アクションの名前が合っていない。",
                style == AspNetStyle.RazorPages
                    ? ".cshtml の 1 行目に @page があるかを確認する。@page が無いページは URL から開けない。"
                    : "[app.MapControllerRoute] のパターンと、コントローラー名・メソッド名を突き合わせる。"),
            ("画面は出るが、見た目が崩れている（CSS が効かない）",
                "wwwroot のファイルが配られていない。",
                "Program.cs に app.UseStaticFiles();（.NET 8 以降のテンプレートでは app.MapStaticAssets();）があるかを確認する。"
                + "ブラウザーの F12 > [ネットワーク] で、css の行が 404 になっていないかを見る。"),
            ("InvalidOperationException: Unable to resolve service for type '…'",
                "コンストラクターで受け取っているサービスを、Program.cs で登録していない。",
                "Program.cs の builder.Services.AddScoped<…>() / AddSingleton<…>() に、その型を足す。"),
            ("ポートが使用中で起動できない（address already in use）",
                "前に起動したアプリがまだ終了していない。",
                "Shift+F5 で停止する。残っている場合はタスク マネージャーで dotnet.exe / プロジェクト名.exe を終了する。"),
            ("フォームを送信すると 400（Bad Request）になる",
                "フォームに偽造防止トークン（antiforgery）が入っていない。",
                "<form method=\"post\"> をタグヘルパー付きで書く（asp-page / asp-action を使う）とトークンが自動で入る。"
                + "手書きの HTML なら @Html.AntiForgeryToken() を入れる。"),
            ("例外の内容が画面に出ない（「エラーが発生しました」だけ）",
                "開発用のエラーページが出るのは ASPNETCORE_ENVIRONMENT が Development のときだけ。",
                "[プロジェクトのプロパティ] > [デバッグ] > [デバッグ プロファイル UI を開く] で ASPNETCORE_ENVIRONMENT=Development を確認する。"),
            ("ブラウザーが「この接続ではプライバシーが保護されません」と出す",
                "開発用の HTTPS 証明書が信頼されていない。",
                "ターミナルで dotnet dev-certs https --trust を実行し、確認ダイアログで [はい] を押す。"),
        };

        if (style is AspNetStyle.RazorPages or AspNetStyle.Mvc)
        {
            list.Add(("画面に値が出ない（空欄になる）",
                "PageModel（またはコントローラー）で値を入れたプロパティが、public になっていない。",
                "Razor から参照できるのは public なメンバーだけ。[BindProperty] を付け忘れていないかも確認する。"));
        }

        return list;
    }

    /// <summary>Web アプリで自動生成されるもの（obj / bin 以外）。</summary>
    public static List<(string Name, string Reason)> GeneratedFiles() =>
    [
        ("Properties\\launchSettings.json",
            "プロジェクト作成時に作られる「F5 を押したときの動かし方」。待ち受ける URL、ブラウザーを開くか、環境変数（ASPNETCORE_ENVIRONMENT）が入る。"
            + "自分の開発機の設定なので、ソース管理に入れても本番には配られない。"),
        ("obj\\Debug\\<TFM>\\Razor",
            ".cshtml をビルドしたときに生成される C# のコード。Razor は最終的に C# のクラスになる。手で触らない。"),
        ("wwwroot\\lib",
            "ライブラリ マネージャー（LibMan）やテンプレートが入れる Bootstrap・jQuery などの外部ライブラリ。libman.json から復元できる。"),
        ("appsettings.Development.json",
            "開発用の設定。appsettings.json の内容を上書きする。テンプレートが一緒に作る。"),
    ];

    /// <summary>Razor の書き方のうち、初心者がつまずきやすいもの。</summary>
    public static List<string> RazorPitfalls() =>
    [
        "@ の後ろに書いたものは C# として扱われる。メールアドレスなど「@ をそのまま出したい」ところは @@ と 2 つ重ねる。",
        "HTML の中で C# の変数を出すときは @Model.Name のように書く。複数行の処理は @{ … } で囲む。",
        "画面に出す値は自動で HTML エスケープされる（< が &lt; になる）。そのまま HTML として出したいときだけ @Html.Raw を使う。",
    ];
}
