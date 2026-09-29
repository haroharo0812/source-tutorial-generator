using System.Text;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// 手順書のうち、ASP.NET Core（Web アプリ）に関する章。
///
/// 同じ C# / Visual Studio でも、WinForms とは次の点が変わるので、そこだけ差し替えている。
///   ・プロジェクトのテンプレートが「ASP.NET Core Web アプリ」になる（作成時に認証と HTTPS を選ぶ）
///   ・画面が .cshtml（見た目）と .cshtml.cs（処理）の 2 枚 1 組になる
///   ・実行するとウィンドウではなくブラウザーが開く（URL は launchSettings.json で決まる）
///   ・wwwroot のファイルはビルドせずそのまま配られる
/// ファイルを 1 つずつ作る章の流れ（層ごとに分ける）は、WinForms と同じ。
/// </summary>
public sealed partial class TutorialBuilder
{
    /// <summary>ASP.NET Core の画面まわりのファイルか。</summary>
    private static bool IsAspNetFile(SourceFileRecord file) =>
        file.Role is FileRole.RazorPage or FileRole.RazorPageModel or FileRole.RazorLayout
            or FileRole.MvcController or FileRole.StaticWebAsset;

    /// <summary>F5 で開く URL などが書かれている launchSettings.json のプロファイル。</summary>
    private static LaunchProfileInfo? FindLaunchProfile(AnalysisResult analysis)
    {
        var file = analysis.Files.FirstOrDefault(f => LaunchSettingsParser.IsLaunchSettings(f.RelativePath));
        if (file is null)
        {
            return null;
        }

        var profiles = LaunchSettingsParser.Parse(file.Content);
        return profiles.FirstOrDefault(p => string.Equals(p.CommandName, "Project", StringComparison.OrdinalIgnoreCase))
               ?? profiles.FirstOrDefault();
    }

    /// <summary>Web アプリのプロジェクト（無ければ先頭のプロジェクト）。</summary>
    private static ProjectDescriptor? FindAspNetProject(AnalysisResult analysis) =>
        analysis.WebProjects.FirstOrDefault() ?? analysis.DotNetProjects.FirstOrDefault();

    /// <summary>.cshtml に対応する .cshtml.cs（処理を書く相方）。</summary>
    private static SourceFileRecord? FindPageModel(AnalysisResult analysis, SourceFileRecord page) =>
        page.Role != FileRole.RazorPage
            ? null
            : analysis.Files.FirstOrDefault(f =>
                f.Role == FileRole.RazorPageModel
                && string.Equals(f.RelativePath, page.RelativePath + ".cs", StringComparison.OrdinalIgnoreCase));

    /// <summary>その .cshtml.cs が、ページと対になっているか（対なら単独では手順に出さない）。</summary>
    private static bool HasOwningPage(AnalysisResult analysis, SourceFileRecord pageModel) =>
        pageModel.Role == FileRole.RazorPageModel
        && pageModel.RelativePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
        && analysis.Files.Any(f => f.Role == FileRole.RazorPage
                                   && string.Equals(f.RelativePath,
                                       pageModel.RelativePath[..^3], StringComparison.OrdinalIgnoreCase));

    /// <summary>ASP.NET のファイルを追加する操作文。</summary>
    private static List<string> AspNetOperations(AnalysisResult analysis, SourceFileRecord file, string projectName) =>
        file.Role switch
        {
            FileRole.RazorPage => AspNetGuide.AddRazorPage(file, projectName, FindPageModel(analysis, file) is not null),
            FileRole.RazorPageModel => AspNetGuide.AddPageModel(file, Path.GetFileName(file.RelativePath[..^3])),
            FileRole.RazorLayout => AspNetGuide.AddRazorSupportFile(file, projectName),
            FileRole.MvcController => AspNetGuide.AddController(file, projectName),
            FileRole.StaticWebAsset => AspNetGuide.AddStaticFile(file, projectName),
            _ => new List<string>(),
        };

    // =======================================================================
    // 開発環境（Visual Studio のワークロード）
    // =======================================================================

    private void AddAspNetEnvironmentStep(TutorialDocument document, AnalysisResult analysis)
    {
        var step = AddStep(document, $"[{AspNetGuide.WorkloadName}] のワークロードを入れる", StepKind.Environment);
        step.Goal = "Web アプリのテンプレートと、ブラウザーでのデバッグを使えるようにする。";
        step.Body = string.Join(Environment.NewLine,
            "ASP.NET Core は「Web サーバーの機能を持った .NET のアプリ」です。",
            "Visual Studio のインストーラーで次のワークロードを入れると、テンプレートと実行環境が一緒に入ります。",
            string.Empty,
            $"・{AspNetGuide.WorkloadName}　… ASP.NET Core のプロジェクトテンプレート、Razor エディター、ブラウザー連携",
            string.Empty,
            "すでに Visual Studio を入れている場合は、[ツール] > [ツールと機能を取得] から後で追加できます。");
        step.IdeOperations.Add("Visual Studio Installer を開き、[変更] を押す。");
        step.IdeOperations.Add($"[ワークロード] タブで [{AspNetGuide.WorkloadName}] にチェックを入れる。");
        step.IdeOperations.Add("右下の [変更] を押して、インストールが終わるまで待つ。");
        step.IdeOperations.AddRange(AspNetGuide.TrustDevelopmentCertificate());
        step.CheckPoints.Add("[新しいプロジェクトの作成] で「ASP.NET Core Web アプリ」が検索できる。");
        step.Pitfalls.Add("ワークロードを入れずにプロジェクトを開くと、.cshtml の色分けや入力補完が効かない。");

        var framework = analysis.WebProjects.Select(p => p.TargetFramework).FirstOrDefault(f => f is not null);
        if (framework is not null)
        {
            step.CheckPoints.Add($"このアプリは {framework} 向け。ASP.NET Core のランタイムも同じ版が必要（.NET SDK に含まれる）。");
        }
    }

    // =======================================================================
    // 実行（ブラウザーで確かめる）
    // =======================================================================

    private void BuildAspNetRunChapter(TutorialDocument document, AnalysisResult analysis, bool usesSqlServer)
    {
        StartChapter("実行してブラウザーで確かめる");

        var project = FindAspNetProject(analysis);
        var profile = FindLaunchProfile(analysis);
        var url = profile?.FirstUrl;

        if (usesSqlServer)
        {
            var connection = AddStep(document, "接続文字列を確認する", StepKind.Verify);
            connection.Goal = "アプリがデータベースを見つけられるようにする。ここを間違えると、最初の画面を開いた時点でエラーになる。";
            var database = analysis.Files
                .Where(f => f.Role == FileRole.SqlScript)
                .Select(f => SqlScriptParser.Parse(f.Content).Databases.FirstOrDefault())
                .FirstOrDefault(n => n is not null);
            connection.IdeOperations.AddRange(VisualStudioGuide.CheckConnectionString(database));
            connection.Body = "Web アプリでは appsettings.json が実行時に読み込まれます。"
                              + "開発中は appsettings.Development.json の値が優先されるので、両方を確認します。";
            connection.CheckPoints.Add("appsettings.json の ConnectionStrings が、前の章で作ったデータベースを指している。");
            connection.Pitfalls.Add("JSON の中の \\ は 2 つ重ねる。Server=.\\\\SQLEXPRESS と書く。");
        }

        var run = AddStep(document, "実行する（F5）", StepKind.Run);
        run.Goal = "ブラウザーでアプリを開く。ここまでの手順が正しければ、トップページが表示される。";
        run.IdeOperations.AddRange(AspNetGuide.Run(project?.Name ?? analysis.ProjectName, profile));
        run.Body = BuildAspNetRunBody(analysis, profile);
        run.CheckPoints.Add(url is null
            ? "ブラウザーが自動で開き、トップページが表示される。"
            : $"ブラウザーが自動で開き、{url} でトップページが表示される。");
        run.CheckPoints.Add("Visual Studio の [出力] ウィンドウに「Now listening on: …」と出ている（これが待ち受け開始の合図）。");
        run.Pitfalls.Add("ブラウザーを閉じてもアプリは動いたまま。必ず Shift+F5 で止める（止めないと次の実行でポートが使用中になる）。");

        var pages = analysis.Files
            .Where(f => f.Role == FileRole.RazorPage)
            .OrderBy(f => f.TeachOrder)
            .ToList();
        if (pages.Count > 0)
        {
            var verify = AddStep(document, $"画面ごとの動作確認（{pages.Count} ページ）", StepKind.Verify);
            verify.Goal = "作ったページが、想定どおりの URL で開くかを 1 つずつ確かめる。";
            var body = new StringBuilder();
            body.AppendLine("ブラウザーのアドレス欄に、次の URL を順に入れて確認します。");
            body.AppendLine("（Razor Pages の URL は Pages フォルダーからの相対パスで決まります。）");
            body.AppendLine();
            foreach (var page in pages.Take(60))
            {
                var route = DescribePageUrl(analysis, page, url);
                body.AppendLine($"・{route}");
                body.AppendLine($"　　{page.RelativePath}　{page.Summary}");
            }

            if (pages.Count > 60)
            {
                body.AppendLine($"　… ほか {pages.Count - 60} ページ");
            }

            verify.Body = body.ToString().TrimEnd();
            verify.CheckPoints.Add("どのページも 404 にならず、画面が表示される。");
            verify.Pitfalls.Add("404 になるページは、.cshtml の 1 行目に @page が無いか、ファイルの場所が違う。");
        }

        var issues = AddStep(document, "うまく動かないときの調べ方", StepKind.Troubleshoot);
        issues.Goal = "Web アプリ特有のつまずきを切り分ける。";
        var issueBody = new StringBuilder();
        issueBody.AppendLine("■ まず見る場所");
        issueBody.AppendLine("　・Visual Studio の [出力] ウィンドウ　… サーバー側のログ（例外はここに出る）");
        issueBody.AppendLine("　・ブラウザーの F12 > [ネットワーク]　… どの URL が 404 / 500 になっているか");
        issueBody.AppendLine("　・ブラウザーの F12 > [コンソール]　… JavaScript のエラー");
        issueBody.AppendLine();
        foreach (var (symptom, cause, fix) in AspNetGuide.CommonWebIssues(analysis.AspNet))
        {
            issueBody.AppendLine($"● {symptom}");
            issueBody.AppendLine($"　原因: {cause}");
            issueBody.AppendLine($"　対処: {fix}");
            issueBody.AppendLine();
        }

        if (usesSqlServer)
        {
            foreach (var (symptom, cause, fix) in VisualStudioGuide.CommonRuntimeIssues(true)
                         .Where(i => i.Symptom.StartsWith("SqlException", StringComparison.Ordinal)))
            {
                issueBody.AppendLine($"● {symptom}");
                issueBody.AppendLine($"　原因: {cause}");
                issueBody.AppendLine($"　対処: {fix}");
                issueBody.AppendLine();
            }
        }

        issues.Body = issueBody.ToString().TrimEnd();
        issues.CheckPoints.Add("例外が出た行は、F9 でブレークポイントを置いて F5 で再実行すると追える。");
    }

    private static string BuildAspNetRunBody(AnalysisResult analysis, LaunchProfileInfo? profile)
    {
        var body = new StringBuilder();
        body.AppendLine("Web アプリの実行は、WinForms と次の点が違います。");
        body.AppendLine();
        body.AppendLine("・F5 を押すと、アプリ自体が「小さな Web サーバー（Kestrel）」として起動し、ブラウザーが開きます。");
        body.AppendLine("・画面はブラウザーの中に出ます。Visual Studio のウィンドウは出ません。");
        body.AppendLine("・.cshtml を書き換えて保存すると、ブラウザーを更新するだけで反映されます（ホット リロード）。");
        body.AppendLine("　C# のコード（.cshtml.cs や Program.cs）を変えたときは、停止して F5 で起動し直すのが確実です。");

        if (profile is not null)
        {
            body.AppendLine();
            body.AppendLine("Properties\\launchSettings.json に、起動のしかたが書かれています。");
            body.AppendLine($"　・プロファイル名: {profile.Name}");
            if (profile.ApplicationUrl is not null)
            {
                body.AppendLine($"　・待ち受ける URL: {profile.ApplicationUrl}");
            }

            if (profile.Environment is not null)
            {
                body.AppendLine($"　・環境: ASPNETCORE_ENVIRONMENT = {profile.Environment}"
                                + "（Development のときだけ、詳しいエラー画面が出る）");
            }

            body.AppendLine($"　・ブラウザーを自動で開く: {(profile.LaunchBrowser ? "はい" : "いいえ")}");
        }

        var entry = analysis.Files.FirstOrDefault(f =>
            f.Role == FileRole.EntryPoint && f.FileName.Equals("Program.cs", StringComparison.OrdinalIgnoreCase));
        if (entry is not null)
        {
            body.AppendLine();
            body.AppendLine($"どのページを最初に開くか、どの機能を有効にするかは {entry.RelativePath} に書かれています。");
        }

        return body.ToString().TrimEnd();
    }

    /// <summary>Razor ページのファイル位置から、開く URL を作る。</summary>
    internal static string DescribePageUrl(AnalysisResult analysis, SourceFileRecord page, string? baseUrl)
    {
        var route = analysis.RazorSyntax.TryGetValue(page.RelativePath, out var syntax) ? syntax.PageRoute : null;
        string path;

        if (!string.IsNullOrWhiteSpace(route) && route!.StartsWith('/'))
        {
            path = route;
        }
        else
        {
            // Pages\Expense\List.cshtml → /Expense/List、Pages\Index.cshtml → /
            var relative = page.RelativePath.Replace('/', '\\');
            var index = relative.IndexOf("Pages\\", StringComparison.OrdinalIgnoreCase);
            var tail = index >= 0 ? relative[(index + 6)..] : Path.GetFileName(relative);
            tail = tail[..^Path.GetExtension(tail).Length];
            path = "/" + tail.Replace('\\', '/');
            if (path.EndsWith("/Index", StringComparison.OrdinalIgnoreCase))
            {
                path = path[..^6];
            }

            if (path.Length == 0)
            {
                path = "/";
            }
        }

        return baseUrl is null ? path : baseUrl.TrimEnd('/') + path;
    }

    // =======================================================================
    // 自動生成されるもの
    // =======================================================================

    private static void AppendAspNetGeneratedBody(StringBuilder body)
    {
        body.AppendLine();
        body.AppendLine("● Web アプリで一緒に作られるもの");
        foreach (var (name, reason) in AspNetGuide.GeneratedFiles())
        {
            body.AppendLine($"　・{name}　… {reason}");
        }
    }

    // =======================================================================
    // 章の名前（ASP.NET 向け）
    // =======================================================================

    private static string? DescribeAspNetLayerChapter(CodeLayer layer, AspNetStyle style) => layer switch
    {
        CodeLayer.UiForm => style switch
        {
            AspNetStyle.RazorPages => "画面（Razor ページ）を作る",
            AspNetStyle.Mvc => "コントローラーと画面（ビュー）を作る",
            AspNetStyle.Blazor => "画面（コンポーネント）を作る",
            AspNetStyle.WebApi or AspNetStyle.MinimalApi => "API（コントローラー）を作る",
            _ => null,
        },
        CodeLayer.UiSupport => "画面の土台（レイアウト・静的ファイル）を作る",
        CodeLayer.EntryPoint => "起動処理（Program.cs）を作る",
        _ => null,
    };

    private static string? DescribeAspNetLayerGoal(CodeLayer layer, AspNetStyle style) => layer switch
    {
        CodeLayer.UiForm => style == AspNetStyle.RazorPages
            ? "ブラウザーで開く画面を作る。1 ページは .cshtml（見た目）と .cshtml.cs（処理）の 2 枚 1 組。"
            : "ブラウザーからの要求を受け取り、画面や JSON を返す部分を作る。",
        CodeLayer.UiSupport => "全ページ共通の枠（レイアウト）と、そのまま配られる静的ファイルを用意する。",
        CodeLayer.EntryPoint => "使う機能の登録（DI）と、要求の通り道（ミドルウェア）を決める。ここが Web アプリの起点になる。",
        _ => null,
    };
}
