using System.Text;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// 手順書のうち、JavaScript（Node.js / React / Vue）のブラウザーアプリに関する章。
///
/// C# 側と違うのは主に 3 点で、この部分だけを差し替えている。
///   ・開発環境が Visual Studio ではなく「Node.js + エディター + ターミナル」になる
///   ・プロジェクトの作成が「テンプレート選択」ではなく npm のコマンドになる
///   ・ビルド・実行・テストが npm script（npm run dev / build / test）になる
/// ファイルを 1 つずつ作っていく章（層ごとの章）は C# と共通で、操作の書き方だけ変わる。
/// </summary>
public sealed partial class TutorialBuilder
{
    /// <summary>JavaScript 側の手順を作る（操作欄の見出しをターミナル用にする）。</summary>
    private TutorialStep AddJsStep(TutorialDocument document, string title, StepKind kind)
    {
        var step = AddStep(document, title, kind);
        step.OperationsTitle = TutorialStep.TerminalOperationsTitle;
        return step;
    }

    /// <summary>
    /// このファイルは JavaScript 側の書き方で説明するか。
    /// wwwroot\js\site.js のように「ASP.NET Core が配る JavaScript」は、npm ではなく
    /// Visual Studio で追加するので、ASP.NET 側のファイルはここから外す。
    /// </summary>
    private static bool IsJsFile(SourceFileRecord file) =>
        !IsAspNetFile(file)
        && (JavaScriptParser.IsJavaScriptFamily(file.Language)
            || file.Role is FileRole.PackageManifest or FileRole.LockFile or FileRole.BuildConfig
                or FileRole.WebPage or FileRole.Component or FileRole.WebView or FileRole.StyleSheet
                or FileRole.JsModule or FileRole.ServerRoute);

    /// <summary>画面側（ブラウザー）の package.json。</summary>
    private static ProjectDescriptor? FindWebProject(AnalysisResult analysis) =>
        analysis.JsProjects.FirstOrDefault(p => p.Framework != WebFramework.None || p.BuildTool is not null)
        ?? analysis.JsProjects.FirstOrDefault(p => !p.IsServer && !p.IsWorkspaceRoot);

    /// <summary>サーバー側（Node.js）の package.json。</summary>
    private static ProjectDescriptor? FindServerProject(AnalysisResult analysis) =>
        analysis.JsProjects.FirstOrDefault(p => p.IsServer);

    /// <summary>リポジトリ全体のまとめ役（ルート直下の package.json）。</summary>
    private static ProjectDescriptor? FindRootProject(AnalysisResult analysis) =>
        analysis.JsProjects.FirstOrDefault(p => p.IsWorkspaceRoot);

    /// <summary>
    /// ブラウザーで開く画面がこのソースに含まれているか。
    /// サーバーだけのプロジェクトに「ブラウザーで画面が出る」と書かないための判定。
    /// </summary>
    private static bool HasBrowserSide(AnalysisResult analysis) =>
        analysis.Files.Any(f => f.Role is FileRole.WebPage or FileRole.WebView or FileRole.Component)
        || analysis.JsProjects.Any(p => p.Framework != WebFramework.None || p.BuildTool is not null);

    // =======================================================================
    // 開発環境
    // =======================================================================

    private void BuildJsEnvironmentChapter(TutorialDocument document, AnalysisResult analysis, bool usesSqlServer)
    {
        StartChapter("開発環境を用意する（Node.js）");

        var required = analysis.JsProjects
            .Select(p => p.NodeEngine)
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        var node = AddJsStep(document, "Node.js を入れる", StepKind.Environment);
        node.Goal = "JavaScript をブラウザーの外でも動かせるようにする。npm（パッケージ管理）も一緒に入る。";
        node.Body = string.Join(Environment.NewLine,
            "ブラウザーアプリでも、開発中は Node.js を使います。役割は 2 つです。",
            string.Empty,
            "・npm … 他の人が作った部品（パッケージ）を入れる・管理する。",
            "・開発サーバー … ソースを保存すると自動で画面へ反映し、複数ファイルを 1 つにまとめて配る。",
            string.Empty,
            required is null
                ? "版は LTS（長期サポート版）を選んでおけば問題ありません。"
                : $"このアプリの package.json には engines.node に「{required}」と書かれています。これを満たす版を入れます。");
        node.IdeOperations.AddRange(NodeGuide.InstallNode(required));
        node.CheckPoints.Add("node -v と npm -v の両方がバージョンを返す。");
        node.Pitfalls.Add("インストール後にターミナルを開き直さないと、node コマンドが見つからないことがある。");
        node.Pitfalls.Add("会社の端末でプロキシがある場合、npm install が失敗する。npm config set proxy で設定するか、情報システム部門に確認する。");

        var editor = AddJsStep(document, $"{NodeGuide.EditorName} を入れる", StepKind.Environment);
        editor.Goal = "JavaScript を書くエディターを用意する。Visual Studio ではなく、軽い方の VS Code を使う。";
        editor.Body = "JavaScript のブラウザーアプリは、Visual Studio の「画面デザイナー」のような仕組みを使いません。"
                      + "画面もコードで書くので、エディターとターミナルがあれば作れます。";
        editor.IdeOperations.AddRange(NodeGuide.InstallEditor(analysis.Framework));
        editor.CheckPoints.Add("VS Code でフォルダーを開き、Ctrl+@ でターミナルが出る。");

        var folderName = analysis.ProjectName;
        var workspace = AddJsStep(document, "作業フォルダーを開いてターミナルを出す", StepKind.Environment);
        workspace.Goal = "これ以降のコマンドをすべてこのターミナルで実行する。";
        workspace.IdeOperations.AddRange(NodeGuide.OpenTerminal(folderName));
        workspace.CheckPoints.Add("ターミナルの現在位置が、作業フォルダーになっている。");
        workspace.Pitfalls.Add("フォルダーを開かずにターミナルを開くと、別の場所でコマンドを実行してしまう。npm ERR! code ENOENT が出たらここを疑う。");

        if (usesSqlServer)
        {
            var sql = AddJsStep(document, "SQL Server Express と SSMS を入れる", StepKind.Environment);
            sql.Goal = "データの保存先を用意する。サーバー側（Node.js）から接続する。";
            sql.IdeOperations.AddRange(VisualStudioGuide.InstallSqlServer());
            sql.CheckPoints.Add("SSMS で .\\SQLEXPRESS に接続できる。");
        }
    }

    // =======================================================================
    // プロジェクト（package.json）
    // =======================================================================

    private void BuildJsProjectChapter(TutorialDocument document, AnalysisResult analysis, TutorialOptions options)
    {
        var projects = analysis.JsProjects.ToList();
        if (projects.Count == 0)
        {
            return;
        }

        StartChapter("プロジェクトを作る（npm）");

        var overview = AddJsStep(document, "どんな構成にするかを確認する", StepKind.Overview);
        overview.Goal = "作るものが 1 つなのか、画面とサーバーの 2 つなのかを先に決める。";
        var body = new StringBuilder();
        body.AppendLine($"このアプリは package.json が {projects.Count} 個あります。"
                        + "package.json 1 個が「1 つの npm プロジェクト」です。");
        body.AppendLine();
        foreach (var project in projects)
        {
            body.AppendLine($"・{project.ProjectFilePath}　… {project.Name}（{project.TemplateName}）");
            body.AppendLine($"　　{DescribeJsProjectPurpose(project)}");
            if (project.Scripts.Count > 0)
            {
                body.AppendLine($"　　コマンド: {string.Join(" / ", project.Scripts.Select(s => $"npm run {s.Key}"))}");
            }
        }

        if (projects.Count > 1)
        {
            body.AppendLine();
            body.AppendLine("画面（ブラウザーで動く側）とサーバー（Node.js で動く側）は、"
                            + "依存するパッケージも動かし方も違うので、フォルダーを分けて別々の package.json にします。");

            var root = FindRootProject(analysis);
            if (root is not null)
            {
                body.AppendLine();
                body.AppendLine($"いちばん上の {root.ProjectFilePath} は「まとめ役」です。"
                                + "依存パッケージは持たず、よく使うコマンドを集めてあります。"
                                + "ここから npm start と打てば、中のサーバーが起動します。");
            }
        }

        overview.Body = body.ToString().TrimEnd();

        foreach (var project in projects.OrderBy(p => p.IsWorkspaceRoot ? 0 : p.IsServer ? 2 : 1))
        {
            var create = AddJsStep(document, $"{project.Name} を作る（{project.TemplateName}）", StepKind.CreateProject);
            create.TargetPath = project.ProjectFilePath;
            create.Goal = DescribeJsProjectPurpose(project);
            create.IdeOperations.AddRange(NodeGuide.CreateProject(project, analysis.ProjectName));
            create.Body = BuildJsProjectBody(project);
            create.CheckPoints.Add($"{project.ProjectFilePath} ができている。");
            if (project.BuildTool == "vite")
            {
                create.CheckPoints.Add("npm run dev で雛形の画面がブラウザーに出る。");
                create.Pitfalls.Add("npm create vite の途中でテンプレートを選び間違えると、後で構成が合わなくなる。作り直すのが早い。");
            }

            var runtime = project.Packages.Where(p => !project.DevPackages.Contains(p.PackageId)).ToList();
            var dev = project.Packages.Where(p => project.DevPackages.Contains(p.PackageId)).ToList();

            if (runtime.Count > 0 || dev.Count > 0)
            {
                var install = AddJsStep(document, $"{project.Name} にパッケージを入れる（{project.Packages.Count} 件）",
                    StepKind.AddPackage);
                install.TargetPath = project.ProjectFilePath;
                install.Goal = "他の人が作った部品を取り込む。これが無いと import で読み込めない。";
                install.Body = BuildPackageTable(runtime, dev);
                install.IdeOperations.AddRange(NodeGuide.AddPackages(runtime, isDev: false));
                install.IdeOperations.AddRange(NodeGuide.AddPackages(dev, isDev: true));
                install.CheckPoints.Add("package.json の dependencies / devDependencies が上の表と同じになっている。");
                install.CheckPoints.Add("node_modules フォルダーができている（中身は見なくてよい）。");
                install.Pitfalls.Add("node_modules はソース管理に入れない。数万ファイルになるうえ、npm install で復元できる。");
                install.Pitfalls.Add("バージョンの ^ は「その範囲で新しいもの」の意味。まったく同じ版を入れたいときは package-lock.json ごと配る。");
            }
        }

        // package.json 本体を読む手順（自動生成ではないが、npm が書き換えるファイル）
        foreach (var file in analysis.Files
                     .Where(f => f.Role == FileRole.PackageManifest)
                     .OrderBy(f => f.TeachOrder))
        {
            var project = analysis.JsProjects.FirstOrDefault(p =>
                string.Equals(p.ProjectFilePath, file.RelativePath, StringComparison.OrdinalIgnoreCase));

            var step = AddJsStep(document, $"{file.RelativePath} の中身を確認する", StepKind.ConfigureProject);
            step.TargetPath = file.RelativePath;
            step.SourceFileId = file.SourceFileId;
            step.Goal = "npm が書き換えるファイル。何が書いてあるかを読めるようにする。";
            step.Body = string.Join(Environment.NewLine,
                "package.json は「このプロジェクトの名札と取扱説明書」です。",
                "npm install や npm uninstall を実行すると、dependencies の部分が自動で書き換わります。",
                "scripts の部分は手で書きます（よく使うコマンドに短い名前を付けておく場所）。");
            if (project is not null)
            {
                step.IdeOperations.AddRange(NodeGuide.ReviewPackageJson(project));
            }

            step.CodeBlock = file.Content;
            step.CodeLanguage = "json";
            step.Explanation = _explainer.Explain(file, analysis, options);
            step.CheckPoints.Add("JSON なので、末尾のカンマや コメント は書けない（書くと npm がエラーになる）。");
        }

        // vite.config.js などの設定ファイル
        foreach (var file in analysis.Files
                     .Where(f => f.Role == FileRole.BuildConfig)
                     .OrderBy(f => f.TeachOrder))
        {
            var step = AddJsStep(document, $"{file.RelativePath} を作る（ビルドの設定）", StepKind.ConfigureProject);
            step.TargetPath = file.RelativePath;
            step.SourceFileId = file.SourceFileId;
            step.Goal = "開発サーバーとビルドの動きを決める。";
            step.Body = DescribeBuildConfig(file);
            step.IdeOperations.AddRange(NodeGuide.AddFile(file));
            step.CodeBlock = file.Content;
            step.CodeLanguage = FileClassifier.ToFenceLanguage(file.Language);
            step.Explanation = _explainer.Explain(file, analysis, options);
            step.CheckPoints.Add("保存したあと npm run dev を実行し直すと、設定が反映される。");
        }
    }

    private static string DescribeJsProjectPurpose(ProjectDescriptor project)
    {
        if (project.IsWorkspaceRoot)
        {
            return "リポジトリ全体のまとめ役。依存パッケージは持たず、"
                   + "「起動」「テスト」「ビルド」のコマンドを 1 か所に集めて、中のフォルダーへ渡す。";
        }

        if (project.IsServer)
        {
            return "ブラウザーからの要求を受けて、データベースを読み書きして返すサーバー側のプロジェクト。";
        }

        return project.Framework switch
        {
            WebFramework.React => "ブラウザーで動く画面。React で部品を組み合わせて作る。",
            WebFramework.Vue => "ブラウザーで動く画面。Vue の単一ファイルコンポーネントで作る。",
            _ => "ブラウザーで動く画面。",
        };
    }

    private static string BuildJsProjectBody(ProjectDescriptor project)
    {
        var body = new StringBuilder();
        body.AppendLine(DescribeJsProjectPurpose(project));
        body.AppendLine();
        body.AppendLine("■ このプロジェクトの設定");
        body.AppendLine($"・name: {project.Name}");
        if (project.ModuleType is not null)
        {
            body.AppendLine($"・type: {project.ModuleType}　"
                            + (project.ModuleType == "module"
                                ? "（import / export で書く。ES モジュール）"
                                : "（require / module.exports で書く。CommonJS）"));
        }

        if (project.NodeEngine is not null)
        {
            body.AppendLine($"・engines.node: {project.NodeEngine}　（必要な Node.js の版）");
        }

        if (project.BuildTool is not null)
        {
            body.AppendLine($"・ビルドツール: {project.BuildTool}");
        }

        if (project.Scripts.Count > 0)
        {
            body.AppendLine();
            body.AppendLine("■ 使えるコマンド");
            foreach (var (key, command) in project.Scripts)
            {
                body.AppendLine($"・npm run {key}　→　{command}");
            }
        }

        return body.ToString().TrimEnd();
    }

    private static string BuildPackageTable(List<PackageReferenceInfo> runtime, List<PackageReferenceInfo> dev)
    {
        var body = new StringBuilder();
        if (runtime.Count > 0)
        {
            body.AppendLine("■ アプリの動作に必要なもの（dependencies）");
            foreach (var package in runtime)
            {
                body.AppendLine($"・{package.PackageId}　{package.Version}");
                body.AppendLine($"　　{package.Purpose}");
            }
        }

        if (dev.Count > 0)
        {
            if (runtime.Count > 0)
            {
                body.AppendLine();
            }

            body.AppendLine("■ 開発のときだけ使うもの（devDependencies）");
            foreach (var package in dev)
            {
                body.AppendLine($"・{package.PackageId}　{package.Version}");
                body.AppendLine($"　　{package.Purpose}");
            }

            body.AppendLine();
            body.AppendLine("devDependencies は、配るときの中身には含まれません（ビルドや開発サーバーのための道具）。");
        }

        return body.ToString().TrimEnd();
    }

    private static string DescribeBuildConfig(SourceFileRecord file)
    {
        var name = file.FileName.ToLowerInvariant();
        if (name.StartsWith("vite.config", StringComparison.Ordinal))
        {
            return string.Join(Environment.NewLine,
                "Vite（開発サーバーとビルドの道具）の設定ファイルです。",
                "・plugins … JSX や .vue を扱えるようにするプラグインを並べる。",
                "・server.proxy … 開発中に /api への通信をサーバー側のポートへ転送する（CORS を避けられる）。",
                "・build … 出力先（既定は dist）やチャンクの分け方。");
        }

        if (name is "tsconfig.json" or "jsconfig.json")
        {
            return "TypeScript（または補完）の設定ファイルです。どのファイルを対象にするか、型チェックの厳しさを決めます。";
        }

        if (name.StartsWith("vitest.config", StringComparison.Ordinal)
            || name.StartsWith("jest.config", StringComparison.Ordinal))
        {
            return "テスト実行の設定ファイルです。どのファイルをテストとして扱うか、実行環境（ブラウザー相当かどうか）を決めます。";
        }

        return "ビルド・開発サーバーの動きを決める設定ファイルです。";
    }

    /// <summary>JavaScript のファイルでよくあるつまずき。</summary>
    private static List<string> BuildJsPitfalls(AnalysisResult analysis, SourceFileRecord file)
    {
        var pitfalls = new List<string>();
        analysis.JsSyntax.TryGetValue(file.RelativePath, out var syntax);

        var isEsm = analysis.JsProjects.Any(p => p.ModuleType == "module");
        if (isEsm && syntax is not null
                  && syntax.Imports.Any(i => i.IsRelative && Path.GetExtension(i.Specifier).Length == 0))
        {
            pitfalls.Add("package.json が \"type\": \"module\" のとき、自分で書いたファイルの import には拡張子（.js）が要る。"
                         + "Vite の画面側は省略できるが、Node.js 側で省略すると ERR_MODULE_NOT_FOUND になる。");
        }

        if (syntax?.Components.Count > 0)
        {
            pitfalls.Add("画面部品の名前は大文字で始める。小文字で始めると HTML のタグ扱いになり、画面に何も出ない。");
        }

        if (syntax?.UsedHooks.Contains("useEffect") == true)
        {
            pitfalls.Add("useEffect の第 2 引数（依存の配列）を書き忘れると毎回実行され、通信が止まらなくなる。"
                         + "「最初の 1 回だけ」は [] を渡す。");
        }

        if (syntax?.UsedHooks.Contains("useState") == true)
        {
            pitfalls.Add("useState で持っている値は、直接書き換えず必ず set… の関数で入れ替える。"
                         + "配列は [...list, 追加] のように新しい配列を作る（push だけだと画面が更新されない）。");
        }

        if (file.Language is LanguageKind.Jsx or LanguageKind.Tsx)
        {
            pitfalls.Add("JSX では class ではなく className、for ではなく htmlFor と書く。"
                         + "一覧を map で描くときは、各要素に key を付ける。");
        }

        if (file.Role == FileRole.ServerRoute)
        {
            pitfalls.Add("非同期の処理で await を付け忘れると、まだ結果が無いまま返してしまう（空の配列が返る）。");
        }

        if (file.Role == FileRole.WebPage)
        {
            pitfalls.Add("<script> の src を書き換えるときは、入口のファイル名（main.jsx など）と一致させる。");
        }

        return pitfalls;
    }

    // =======================================================================
    // 自動生成されるもの（node_modules / dist / package-lock.json）
    // =======================================================================

    /// <summary>JavaScript 側の「自動で増えるもの」の説明を足す。</summary>
    private void AppendJsGeneratedFileBody(StringBuilder body, AnalysisResult analysis)
    {
        body.AppendLine();
        body.AppendLine("● node_modules フォルダー（npm install が作る）");
        body.AppendLine("　・package.json に書いた依存パッケージの実体。数万ファイルになることもある。");
        body.AppendLine("　・ソース管理には入れない（.gitignore に書く）。消しても npm install で元に戻る。");
        body.AppendLine();
        body.AppendLine("● package-lock.json（npm install が作る）");
        body.AppendLine("　・実際に入れた版の記録。手で書き換えない。");
        body.AppendLine("　・これはソース管理に入れる。別の端末でも同じ版を再現するため。");
        body.AppendLine();
        body.AppendLine("● dist フォルダー（npm run build が作る）");
        body.AppendLine("　・配布用にまとめた HTML / JavaScript / CSS。ファイル名にハッシュが付く。");
        body.AppendLine("　・ビルドのたびに作り直されるので、手で編集しない。ソース管理にも入れない。");

        if (analysis.JsProjects.Any(p => p.BuildTool == "vite"))
        {
            body.AppendLine();
            body.AppendLine("● node_modules/.vite（Vite のキャッシュ）");
            body.AppendLine("　・変換結果の使い回し。動きがおかしいときは、このフォルダーを消すと直ることがある。");
        }
    }

    // =======================================================================
    // ビルド・実行・テスト
    // =======================================================================

    private void BuildJsBuildChapter(TutorialDocument document, AnalysisResult analysis)
    {
        var web = FindWebProject(analysis);
        var server = FindServerProject(analysis);
        var buildScript = web is null ? null : PackageJsonParser.FindScript(web, "build");

        if (buildScript is null)
        {
            // サーバーだけのプロジェクトなど、ビルドの工程が無い場合
            StartChapter("ビルドは要らない（そのまま実行する）");

            var noBuild = AddJsStep(document, "文法の誤りだけ先に確かめる", StepKind.Build);
            noBuild.Goal = "変換の工程が無いことを知り、代わりに何を確認すればよいかを押さえる。";
            noBuild.Body = string.Join(Environment.NewLine,
                "このプロジェクトには npm run build がありません。",
                "Node.js は .js をそのまま読めるので、C# のようなビルド（実行できる形への変換）が要らないためです。",
                string.Empty,
                "・文法の誤りは、実行したときに初めてエラーとして出ます。",
                "・先に確かめたいときは node --check ファイル名 で、そのファイルの文法だけを検査できます。",
                "・TypeScript を使う場合や、画面（ブラウザー側）を作る場合はビルドが必要になります。");
            noBuild.IdeOperations.Add("ターミナルで node --check src/index.js と入力して Enter。何も出なければ文法の誤りは無い。");
            noBuild.IdeOperations.Add("（対象を変えるときは、ファイル名の部分を差し替える）");
            noBuild.CheckPoints.Add("node --check がエラーを出さない。");

            foreach (var (message, cause, fix) in NodeGuide.CommonErrors())
            {
                noBuild.Pitfalls.Add($"{message}　… 原因: {cause}　対処: {fix}");
            }

            return;
        }

        StartChapter("ビルドする（npm run build）");

        var step = AddJsStep(document, "本番用のファイルを作る", StepKind.Build);
        step.Goal = "書いた複数のファイルを、ブラウザーが読める形に 1 つへまとめる。";
        step.Body = string.Join(Environment.NewLine,
            "開発中（npm run dev）は、保存するたびに必要な分だけ変換してブラウザーへ渡しています。",
            "配るときは、まとめて変換したファイルを作ります。これがビルドです。",
            string.Empty,
            "・出力先は dist フォルダー（既定）。",
            "・ファイル名に英数字の並び（ハッシュ）が付くのは、古いキャッシュを読ませないため。",
            "・dist の中身は毎回作り直されるので、手で編集しない。");
        step.IdeOperations.AddRange(NodeGuide.Build(web));
        step.CheckPoints.Add("dist フォルダーに index.html と assets フォルダーができている。");
        step.Pitfalls.Add("開発中は動いていたのにビルドで落ちる場合、import のパスの大文字小文字が違っていることが多い（Windows は区別しないが、配布先のサーバーは区別する）。");

        if (server is not null)
        {
            step.Pitfalls.Add("サーバー側（Node.js）はビルドしない。画面側だけを変換して、サーバーはそのまま node で動かす。");
        }

        foreach (var (message, cause, fix) in NodeGuide.CommonErrors())
        {
            step.Pitfalls.Add($"{message}　… 原因: {cause}　対処: {fix}");
        }
    }

    private void BuildJsRunChapter(TutorialDocument document, AnalysisResult analysis, bool usesSqlServer)
    {
        StartChapter("実行して動きを確かめる");

        var web = FindWebProject(analysis);
        var server = FindServerProject(analysis);
        var hasBrowserSide = HasBrowserSide(analysis);
        var serverOnly = server is not null && !hasBrowserSide;
        var routes = analysis.JsSyntax.Values.SelectMany(s => s.Routes).ToList();

        var run = AddJsStep(document, serverOnly ? "サーバーを起動する" : "開発サーバーを起動する", StepKind.Run);
        run.Goal = serverOnly
            ? "サーバーを動かし、API が応答することを確かめる。"
            : "ブラウザーで画面を開いて、作ったものを動かす。";

        if (serverOnly)
        {
            var sample = routes.FirstOrDefault(r => r.Method is "get");
            run.Body = string.Join(Environment.NewLine,
                "これは画面を持たないサーバーです。起動すると、決められたポートで要求を待ち受けます。",
                "ブラウザーで開いても画面は出ません。API の URL を直接開くか、別に作る画面から呼び出して使います。",
                string.Empty,
                "・起動すると、ターミナルに待ち受けポートのログが出ます。",
                "・止めるまで動き続けます（Ctrl+C で止める）。",
                sample is null
                    ? "・応答を確かめるときは、定義した URL をブラウザーで開きます。"
                    : $"・応答を確かめるときは、ブラウザーで http://localhost:3000{sample.Path} のような URL を開きます"
                      + "（ポート番号は起動ログに出ているものに合わせます）。");
            run.IdeOperations.AddRange(NodeGuide.RunServer(server));
            run.CheckPoints.Add("ターミナルに起動のログ（待ち受けポート）が出ている。");
            run.CheckPoints.Add("API の URL をブラウザーで開くと、JSON が返る（未サインインなら 401 が返るのも正しい動き）。");
        }
        else
        {
            run.Body = server is null
                ? "開発サーバーを起動すると、ブラウザーから画面を開けるようになります。"
                : string.Join(Environment.NewLine,
                    "このアプリは 2 つのプロセスで動きます。両方を起動してください。",
                    string.Empty,
                    $"・画面（{web?.Name ?? "web"}）　… npm run dev　→　http://localhost:5173/ など",
                    $"・サーバー（{server.Name}）　… npm start　→　http://localhost:3000/ など",
                    string.Empty,
                    "ブラウザーが直接読むのは画面側だけで、データは画面側からサーバー側の API を呼んで取得します。");
            run.IdeOperations.AddRange(NodeGuide.Run(web, server is not null));

            var root = FindRootProject(analysis);
            if (root is not null && root.Scripts.ContainsKey("start"))
            {
                run.IdeOperations.Add($"（サーバーは、いちばん上のフォルダーで npm start と打っても起動する"
                                      + $"： {root.Scripts["start"]}）");
            }

            run.CheckPoints.Add("ブラウザーに画面が出る。");
            if (server is not null)
            {
                run.CheckPoints.Add("サーバー側のターミナルに、起動のログ（待ち受けポート）が出ている。");
            }
        }

        var verify = AddJsStep(document, "うまく動かないときの調べ方", StepKind.Verify);
        verify.Goal = "どこで止まっているかを自分で切り分けられるようにする。";

        if (serverOnly)
        {
            verify.IdeOperations.AddRange(NodeGuide.VerifyServer(routes.Count));
            verify.Body = string.Join(Environment.NewLine,
                "調べる順番を決めておくと早く直せます。",
                string.Empty,
                "1. 起動したターミナル　… 起動時のエラー（構文の誤り、モジュールが無い、ポートの重複）はここに出る。",
                "2. 要求したときのターミナルの出力　… どのルートに入ったか、どこで失敗したか。",
                "3. 返ってきた HTTP の状態コード　… 401 は未サインイン、404 はルート違い、500 は処理の中の例外。",
                "4. データベース　… 接続できているか、期待した行があるか。");
        }
        else
        {
            verify.IdeOperations.AddRange(NodeGuide.VerifyInBrowser(server is not null));
            verify.Body = string.Join(Environment.NewLine,
                "調べる順番を決めておくと早く直せます。",
                string.Empty,
                "1. ターミナル　… 起動時のエラー（構文の誤り、モジュールが無い）はここに出る。",
                "2. ブラウザーの [コンソール]　… 実行時のエラー（undefined を読んだなど）はここ。",
                "3. ブラウザーの [ネットワーク]　… 通信が失敗しているか、何が返ってきたか。",
                "4. サーバー側のターミナル　… API がエラーを返した理由。");
        }

        foreach (var (symptom, cause, fix) in NodeGuide.CommonRuntimeIssues(server is not null, serverOnly))
        {
            verify.Pitfalls.Add($"{symptom}　… 原因: {cause}　対処: {fix}");
        }

        if (usesSqlServer)
        {
            verify.Pitfalls.Add("データベースに繋がらない場合は、接続文字列（サーバー名・データベース名・認証方式）と、SQL Server サービスが動いているかを確認する。");
        }
    }

    private void BuildJsTestChapter(TutorialDocument document, AnalysisResult analysis)
    {
        var testFiles = analysis.Files.Where(f => f.Role == FileRole.Test && IsJsFile(f)).ToList();
        var project = analysis.JsProjects.FirstOrDefault(p => p.Scripts.ContainsKey("test"));
        if (testFiles.Count == 0 && project is null)
        {
            return;
        }

        StartChapter("テストを動かす");

        var step = AddJsStep(document, "テストを実行する", StepKind.Verify);
        step.Goal = "書いたテストがすべて通ることを確認する。";
        step.Body = testFiles.Count == 0
            ? "テストのファイルはありませんが、npm test でチェックを走らせる設定になっています。"
            : $"テストのファイルは {testFiles.Count} 件あります。" + Environment.NewLine
              + string.Join(Environment.NewLine, testFiles.Take(10).Select(f => $"・{f.RelativePath}"))
              + (testFiles.Count > 10 ? Environment.NewLine + $"・ほか {testFiles.Count - 10} 件" : string.Empty);
        step.IdeOperations.AddRange(NodeGuide.RunTests(project));
        step.CheckPoints.Add("fail が 0 件である。");
        step.Pitfalls.Add("テストが 1 件も見つからない場合は、ファイル名の付け方（*.test.js）と、実行するフォルダーを確認する。");
    }
}
