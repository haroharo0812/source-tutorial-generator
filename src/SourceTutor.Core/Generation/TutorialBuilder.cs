using System.Text;
using System.Text.Json;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Definitions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// 解析結果から「ゼロから同じものを作る手順書」を組み立てる。
/// 章の並びは、実際に作業できる順番（環境 → ソリューション → DB → コード → ビルド → 実行）に固定している。
/// コードのファイルは解析で決めた TeachOrder の順に並ぶので、
/// 手順どおりに進めれば「まだ無い型を使う」状態になりにくい。
/// </summary>
public sealed partial class TutorialBuilder
{
    private readonly ItemTemplateResolver _templates;
    private readonly CodeExplainer _explainer;

    /// <summary>Microsoft 公式から取り込んだ C# のキーワード（⑦ 定義の更新で取得する）。</summary>
    private readonly IReadOnlyList<LanguageKeyword> _languageKeywords;

    private int _chapterNo;
    private string _chapterTitle = string.Empty;
    private int _stepNo;

    /// <summary>この手順書の既定の操作欄見出し（スタックで変わる）。</summary>
    private string _operationsTitle = TutorialStep.DefaultOperationsTitle;

    public TutorialBuilder(ItemTemplateResolver? templates = null, CodeExplainer? explainer = null,
        IReadOnlyList<LanguageKeyword>? languageKeywords = null)
    {
        _templates = templates ?? new ItemTemplateResolver();
        _explainer = explainer ?? new CodeExplainer();
        _languageKeywords = languageKeywords ?? Array.Empty<LanguageKeyword>();
    }

    public TutorialDocument Build(AnalysisResult analysis, TutorialOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        var opt = options ?? TutorialOptions.Default;

        _chapterNo = 0;
        _stepNo = 0;
        _chapterTitle = string.Empty;
        _operationsTitle = analysis.Stack == StackKind.JavaScript
            ? TutorialStep.TerminalOperationsTitle
            : TutorialStep.DefaultOperationsTitle;

        var document = new TutorialDocument
        {
            ProjectId = 0,
            Title = string.IsNullOrWhiteSpace(opt.Title)
                ? $"{analysis.ProjectName} を作る手順書（ゼロから作る）"
                : opt.Title!,
            Subtitle = analysis.Stack == StackKind.JavaScript
                ? $"{NodeGuide.EditorName} + Node.js / {analysis.DetectedKind}"
                : analysis.IsAspNet
                    ? $"{VisualStudioGuide.ProductName}（{AspNetGuide.WorkloadName}） / {analysis.DetectedKind}"
                    : $"{VisualStudioGuide.ProductName} / {analysis.DetectedKind}",
            OptionsJson = JsonSerializer.Serialize(opt, new JsonSerializerOptions { WriteIndented = false }),
            GeneratedAt = DateTime.Now,
        };

        var usesSqlServer = analysis.Files.Any(f => f.Role == FileRole.SqlScript)
                            || analysis.Projects.Any(p => p.Packages.Any(k =>
                                k.PackageId.Contains("SqlClient", StringComparison.OrdinalIgnoreCase)));
        var needsWindowsForms = analysis.Projects.Any(p => p.UseWindowsForms);

        // ------------------------------------------------ 第 1 章 概要
        var flowStep = BuildOverviewChapter(document, analysis, opt);

        // ------------------------------------------------ 第 2 章 環境
        if (opt.IncludeEnvironmentChapter)
        {
            if (analysis.Stack == StackKind.JavaScript)
            {
                BuildJsEnvironmentChapter(document, analysis, usesSqlServer);
            }
            else
            {
                BuildEnvironmentChapter(document, analysis, usesSqlServer, needsWindowsForms);
                if (analysis.Stack == StackKind.Mixed)
                {
                    BuildJsEnvironmentChapter(document, analysis, usesSqlServer);
                }
            }
        }

        // ------------------------------------------------ 第 3 章 ソリューションとプロジェクト
        if (analysis.Stack == StackKind.JavaScript)
        {
            BuildJsProjectChapter(document, analysis, opt);
        }
        else
        {
            BuildSolutionChapter(document, analysis, opt);
            if (analysis.Stack == StackKind.Mixed)
            {
                BuildJsProjectChapter(document, analysis, opt);
            }
        }

        // ------------------------------------------------ 第 4 章 フォルダー
        BuildFolderChapter(document, analysis);

        // ------------------------------------------------ 第 5 章 データベース
        if (opt.IncludeDatabaseChapter)
        {
            BuildDatabaseChapter(document, analysis, opt);
        }

        // ------------------------------------------------ 第 6 章〜 ソースコード
        BuildSourceChapters(document, analysis, opt);

        // ------------------------------------------------ 自動生成ファイル
        if (opt.IncludeIdeGeneratedChapter)
        {
            BuildGeneratedFileChapter(document, analysis, needsWindowsForms);
        }

        // ------------------------------------------------ ビルド
        if (analysis.Stack == StackKind.JavaScript)
        {
            BuildJsBuildChapter(document, analysis);
            BuildJsRunChapter(document, analysis, usesSqlServer);
            if (opt.IncludeTests)
            {
                BuildJsTestChapter(document, analysis);
            }
        }
        else
        {
            BuildBuildChapter(document, analysis);
            if (analysis.IsAspNet)
            {
                BuildAspNetRunChapter(document, analysis, usesSqlServer);
            }
            else
            {
                BuildRunChapter(document, analysis, usesSqlServer);
            }

            if (opt.IncludeTests)
            {
                BuildTestChapter(document, analysis);
            }

            if (analysis.Stack == StackKind.Mixed)
            {
                BuildJsBuildChapter(document, analysis);
                BuildJsRunChapter(document, analysis, usesSqlServer);
            }
        }

        // ------------------------------------------------ 用語集
        if (opt.IncludeGlossary)
        {
            BuildGlossaryChapter(document, analysis);
        }

        // 「作業の流れ」は全章が確定してから書く
        flowStep.Body = BuildFlowBody(document);

        return document;
    }

    // =======================================================================
    // 章ごとの組み立て
    // =======================================================================

    private TutorialStep BuildOverviewChapter(TutorialDocument document, AnalysisResult analysis,
        TutorialOptions options)
    {
        StartChapter("この手順書で作るもの");

        var overview = AddStep(document, "完成するとどうなるか", StepKind.Overview);
        overview.Goal = "これから作るものの全体像をつかむ。";
        overview.Body = BuildOverviewBody(analysis);

        var flow = AddStep(document, "作業の流れ（章の一覧）", StepKind.Overview);
        flow.Goal = "どの順番で進めるかを確認する。上から順に進めれば、作った時点で必ず動く状態になる。";

        var howTo = AddStep(document, "この手順書の読み方", StepKind.Overview);
        howTo.Goal = "記号の意味と、つまずいたときの戻り方を知る。";
        howTo.Body = string.Join(Environment.NewLine,
            "この手順書は、1 つの「手順」に次の 5 つが入っています。",
            string.Empty,
            "1. ねらい　… この手順で何ができるようになるか。",
            "2. Visual Studio の操作　… クリックする場所と入力する文字。上から順に 1 行ずつ実行します。",
            "3. 入力するコード　… そのまま貼り付けて構いません。全文が載っています。",
            "4. コードの解説　… 何のための行なのか。用語は都度説明します。",
            "5. 確認とつまずき　… ここまでで確認できること／よくある失敗。",
            string.Empty,
            "◆ IDE が自動生成するファイルについて",
            "Visual Studio が自動で作るファイル（.sln、.csproj、*.Designer.cs、*.resx、obj フォルダーの中身など）は、",
            "「自動生成」と明記し、手で作らないことが分かるようにしています。",
            "内容は確認用に載せていますが、書き写す必要はありません。",
            string.Empty,
            "◆ うまくいかないときは",
            "・エラーは上から 1 件ずつ直します（1 つの原因で複数のエラーが出ることがよくあります）。",
            "・手順を飛ばしていないかを確認します。特にフォルダーの作成とプロジェクト参照の追加は忘れやすい場所です。",
            $"・この手順書には「困ったときは」の章があります（ビルドエラーと実行時エラーの一覧）。",
            string.Empty,
            $"◆ 解説の細かさ: {DescribeDepth(options.Depth)}");
        howTo.CheckPoints.Add("手順の番号は通し番号です。中断したら、最後に終えた手順番号を覚えておくと再開しやすくなります。");

        return flow;
    }

    private void BuildEnvironmentChapter(TutorialDocument document, AnalysisResult analysis, bool usesSqlServer,
        bool needsWindowsForms)
    {
        StartChapter("開発環境を用意する");

        var install = AddStep(document, $"{VisualStudioGuide.ProductName} をインストールする", StepKind.Environment);
        install.Goal = "C# を書いてビルドできる環境を用意する。Community 版は個人利用・学習では無償で使える。";
        install.IdeOperations.AddRange(
            VisualStudioGuide.InstallVisualStudio(usesSqlServer, needsWindowsForms, analysis.IsAspNet));
        install.CheckPoints.Add("Visual Studio の [ヘルプ] > [Microsoft Visual Studio のバージョン情報] でバージョンが表示される。");
        install.Pitfalls.Add("ワークロードの選択を飛ばすと、C# のプロジェクトテンプレートが出てこない。後から [ツール] > [ツールと機能を取得] で追加できる。");
        if (needsWindowsForms)
        {
            install.Pitfalls.Add("[.NET デスクトップ開発] を入れないとフォームデザイナーが使えない。");
        }

        var framework = analysis.Projects.Select(p => p.TargetFramework).FirstOrDefault(f => f is not null);
        var sdk = AddStep(document, ".NET SDK が入っているか確認する", StepKind.Environment);
        sdk.Goal = $"このソースは {framework ?? "net8.0"} 向け。対応する SDK が必要。";
        sdk.IdeOperations.AddRange(VisualStudioGuide.InstallDotNetSdk(framework));
        sdk.CheckPoints.Add("dotnet --list-sdks の出力に、必要なバージョンが含まれている。");
        sdk.Pitfalls.Add("SDK のバージョンが足りないと、プロジェクト作成画面の [フレームワーク] に目的のバージョンが出てこない。");

        if (analysis.IsAspNet)
        {
            AddAspNetEnvironmentStep(document, analysis);
        }

        if (usesSqlServer)
        {
            var sql = AddStep(document, "SQL Server Express と SSMS を入れる", StepKind.Environment);
            sql.Goal = "データの保存先を用意する。Express は無償で、学習用途には十分。";
            sql.IdeOperations.AddRange(VisualStudioGuide.InstallSqlServer());
            sql.CheckPoints.Add("SSMS で .\\SQLEXPRESS に接続でき、左のツリーに [データベース] が見える。");
            sql.Pitfalls.Add("インスタンス名を既定の SQLEXPRESS 以外にすると、接続文字列も合わせて変える必要がある。");
            sql.Pitfalls.Add("サービスが止まっていると接続できない。services.msc で SQL Server (SQLEXPRESS) が [実行中] かを確認する。");
        }
    }

    private void BuildSolutionChapter(TutorialDocument document, AnalysisResult analysis, TutorialOptions options)
    {
        StartChapter("ソリューションとプロジェクトを作る");

        var solutionName = analysis.Solution?.Name ?? analysis.ProjectName;
        var create = AddStep(document, $"ソリューション {solutionName} を作る", StepKind.CreateSolution);
        create.Goal = "複数のプロジェクトを入れる「器」を先に作る。";
        create.IdeOperations.AddRange(VisualStudioGuide.CreateSolution(solutionName, null));
        create.Body = string.Join(Environment.NewLine,
            "ソリューション（.sln）は「どのプロジェクトを含むか」を書いた目次のファイルです。",
            "プログラム本体は入っていません。Visual Studio はこのファイルを開いて作業します。",
            analysis.Projects.Count > 1
                ? $"このソリューションには {analysis.Projects.Count} 個のプロジェクトが入ります（{string.Join("、", analysis.Projects.Select(p => p.Name))}）。"
                : "このソリューションにはプロジェクトが 1 個だけ入ります。");
        create.CheckPoints.Add($"エクスプローラーで、作った場所に {solutionName}.sln ができている。");
        create.Pitfalls.Add("パスに日本語やスペースが入っていると、ツールによっては不具合が起きることがある。C:\\work のような浅くて半角のパスが安全。");

        // プロジェクトは「参照される側（ライブラリ）→ 参照する側（アプリ）→ テスト」の順に作る
        foreach (var project in OrderProjects(analysis))
        {
            var step = AddStep(document, $"プロジェクト {project.Name} を作る（{project.TemplateName}）", StepKind.CreateProject);
            step.TargetPath = project.ProjectFilePath;
            step.Goal = DescribeProjectPurpose(project, analysis);
            step.IdeOperations.AddRange(VisualStudioGuide.CreateProject(project, solutionName));
            step.Body = BuildProjectBody(project, analysis);
            step.CheckPoints.Add($"[ソリューション エクスプローラー] に {project.Name} が表示される。");
            step.CheckPoints.Add("この時点で Ctrl+Shift+B（ビルド）が成功する（まだ中身が無いので何も起きない）。");
            if (project.IsTestProject)
            {
                step.Pitfalls.Add("テストプロジェクトは、テスト対象のプロジェクトとは別に作る。同じプロジェクトに混ぜるとテスト用の部品が製品にも入ってしまう。");
            }
        }

        // NuGet
        foreach (var project in OrderProjects(analysis).Where(p => p.Packages.Count > 0))
        {
            var step = AddStep(document, $"{project.Name} に NuGet パッケージを入れる（{project.Packages.Count} 件）",
                StepKind.AddPackage);
            step.TargetPath = project.ProjectFilePath;
            step.Goal = "他の人が作った部品を取り込む。これが無いとコードがビルドできない。";
            var body = new StringBuilder();
            body.AppendLine("このプロジェクトで使う部品（ライブラリ）と、その用途は次のとおりです。");
            body.AppendLine();
            foreach (var package in project.Packages)
            {
                body.AppendLine($"・{package.PackageId}　{package.Version}");
                body.AppendLine($"　　{package.Purpose}");
            }

            step.Body = body.ToString().TrimEnd();
            foreach (var package in project.Packages)
            {
                step.IdeOperations.Add($"― {package.PackageId} ―");
                step.IdeOperations.AddRange(VisualStudioGuide.AddPackage(project.Name, package));
            }

            step.CheckPoints.Add("[NuGet パッケージの管理] の [インストール済み] タブに、上の一覧がすべて並んでいる。");
            step.Pitfalls.Add("バージョンが違うと、メソッドが無い・名前が違うといったエラーになる。表に書いたバージョンに合わせる。");
            step.Pitfalls.Add("社内ネットワークで NuGet に繋がらない場合は、[ツール] > [オプション] > [NuGet パッケージ マネージャー] でプロキシ設定を確認する。");
        }

        // プロジェクト参照
        foreach (var project in OrderProjects(analysis).Where(p => p.ProjectReferences.Count > 0))
        {
            foreach (var reference in project.ProjectReferences)
            {
                var targetName = Path.GetFileNameWithoutExtension(reference);
                var step = AddStep(document, $"{project.Name} から {targetName} を参照できるようにする",
                    StepKind.AddProjectReference);
                step.TargetPath = project.ProjectFilePath;
                step.Goal = $"{project.Name} の中で {targetName} のクラスを使えるようにする。";
                step.IdeOperations.AddRange(VisualStudioGuide.AddProjectReference(project.Name, targetName));
                step.CheckPoints.Add($"{project.Name} の [依存関係] > [プロジェクト] に {targetName} が並ぶ。");
                step.Pitfalls.Add("参照を忘れると「型または名前空間の名前が見つかりません（CS0246）」になる。");
            }
        }

        // .csproj の確認（自動生成ファイル）
        foreach (var file in analysis.Files
                     .Where(f => f.Role == FileRole.ProjectFile)
                     .OrderBy(f => f.TeachOrder))
        {
            var step = AddStep(document, $"{file.FileName} の内容を確認する（自動生成ファイル）", StepKind.ConfigureProject);
            step.TargetPath = file.RelativePath;
            step.SourceFileId = file.SourceFileId;
            step.IsIdeGenerated = true;
            step.Goal = "プロジェクトの設定が、元のソースと同じになっているかを確かめる。";
            step.Body = string.Join(Environment.NewLine,
                "【このファイルは Visual Studio が自動生成します】",
                file.IdeReason ?? string.Empty,
                string.Empty,
                "確認のしかた: [ソリューション エクスプローラー] でプロジェクト名をダブルクリックすると、.csproj の中身がエディターで開きます。",
                "違いがあれば、その行だけ直して保存してください（保存するとプロジェクトが自動で再読み込みされます）。");
            step.CodeBlock = file.Content;
            step.CodeLanguage = FileClassifier.ToFenceLanguage(file.Language);
            step.Explanation = _explainer.Explain(file, analysis, options);
            step.CheckPoints.Add("TargetFramework と OutputType が一致している。");
            step.Pitfalls.Add("PackageReference のバージョンは、NuGet で入れたバージョンによって変わる。手で書き換えるより [NuGet パッケージの管理] から操作する方が安全。");
        }

        // .sln の確認
        var solutionFile = analysis.Files.FirstOrDefault(f => f.Role == FileRole.Solution);
        if (solutionFile is not null)
        {
            var step = AddStep(document, $"{solutionFile.FileName} の内容を確認する（自動生成ファイル）",
                StepKind.ConfigureProject);
            step.TargetPath = solutionFile.RelativePath;
            step.SourceFileId = solutionFile.SourceFileId;
            step.IsIdeGenerated = true;
            step.Goal = "ソリューションにプロジェクトが正しく登録されているかを確かめる。";
            step.Body = "【このファイルは Visual Studio が自動生成します】" + Environment.NewLine
                + (solutionFile.IdeReason ?? string.Empty) + Environment.NewLine + Environment.NewLine
                + "手で編集する必要はありません。行の並びや GUID は環境ごとに変わるので、完全に同じでなくても構いません。";
            step.CodeBlock = solutionFile.Content;
            step.CodeLanguage = "text";
            step.Explanation = _explainer.Explain(solutionFile, analysis, options);
            step.CheckPoints.Add($"Project(...) の行が {analysis.Projects.Count} 個ある。");
        }
    }

    private void BuildFolderChapter(TutorialDocument document, AnalysisResult analysis)
    {
        var folders = analysis.Folders
            .Where(f => analysis.Files.Any(file =>
                string.Equals(file.DirectoryPath, f, StringComparison.OrdinalIgnoreCase)
                && file.Role != FileRole.Solution))
            .ToList();
        if (folders.Count == 0)
        {
            return;
        }

        StartChapter("フォルダーを作る");

        foreach (var projectGroup in folders
                     .GroupBy(f => FindOwningProject(analysis, f) ?? "(ソリューション直下)")
                     .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var step = AddStep(document, $"{projectGroup.Key} の中にフォルダーを作る（{projectGroup.Count()} 件）",
                StepKind.CreateFolder);
            step.Goal = analysis.Stack == StackKind.JavaScript
                ? "ファイルを置く場所を先に用意する。import のパスはこのフォルダー構成がそのまま出る。"
                : "ファイルを置く場所を先に用意する。フォルダーは名前空間と対応させるのが定石。";
            var body = new StringBuilder();
            body.AppendLine("作るフォルダーと、そこに入るものの役割は次のとおりです。");
            body.AppendLine();
            foreach (var folder in projectGroup.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var files = analysis.Files
                    .Where(f => string.Equals(f.DirectoryPath, folder, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var layers = files.Select(f => FileClassifier.DescribeLayer(f.Layer)).Distinct();
                body.AppendLine($"・{folder}　… {string.Join("／", layers)}（{files.Count} ファイル）");
            }

            step.Body = body.ToString().TrimEnd();

            var projectName = projectGroup.Key;
            var isJsGroup = analysis.Stack == StackKind.JavaScript
                            || projectGroup.All(f => analysis.Files
                                .Where(file => string.Equals(file.DirectoryPath, f, StringComparison.OrdinalIgnoreCase))
                                .All(IsJsFile));
            foreach (var folder in projectGroup.OrderBy(f => f.Count(c => c == '\\')).ThenBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                if (isJsGroup)
                {
                    step.IdeOperations.AddRange(NodeGuide.CreateFolder(folder));
                    continue;
                }

                var relative = VisualStudioGuide.StripProjectPrefix(folder, projectName);
                if (string.IsNullOrEmpty(relative))
                {
                    continue;
                }

                step.IdeOperations.AddRange(VisualStudioGuide.CreateFolder(projectName, relative));
            }

            if (step.IdeOperations.Count == 0)
            {
                step.IdeOperations.Add("このプロジェクトには追加のフォルダーはありません。");
            }

            step.CheckPoints.Add(isJsGroup
                ? "エディターの左のツリーが、上の一覧と同じ形になっている。"
                : "[ソリューション エクスプローラー] のツリーが、上の一覧と同じ形になっている。");
            step.Pitfalls.Add("エクスプローラー（Windows）で作ったフォルダーは、Visual Studio 側に自動では出ないことがある。ソリューション エクスプローラーから作るのが確実。");
            step.Pitfalls.Add("フォルダーを作ると、そこに追加するクラスの名前空間に自動でフォルダー名が付く。名前空間を揃えたくない場合は、貼り付け後に namespace 行を直す。");
        }
    }

    private void BuildDatabaseChapter(TutorialDocument document, AnalysisResult analysis, TutorialOptions options)
    {
        var sqlFiles = analysis.Files.Where(f => f.Role == FileRole.SqlScript).OrderBy(f => f.TeachOrder).ToList();
        if (sqlFiles.Count == 0)
        {
            return;
        }

        StartChapter("データベースを作る");

        var databaseName = sqlFiles
            .Select(f => SqlScriptParser.Parse(f.Content).Databases.FirstOrDefault())
            .FirstOrDefault(n => n is not null);

        var intro = AddStep(document, "何を作るのかを確認する", StepKind.Database);
        intro.Goal = "アプリが読み書きする入れ物（テーブル）を先に用意する。";
        var body = new StringBuilder();
        body.AppendLine(databaseName is null
            ? "SQL スクリプトを実行して、テーブルを作ります。"
            : $"データベース {databaseName} を作り、その中にテーブルを作ります。");
        body.AppendLine();
        foreach (var file in sqlFiles)
        {
            var summary = SqlScriptParser.Parse(file.Content);
            body.AppendLine($"・{file.RelativePath}");
            body.AppendLine($"　　テーブル {summary.Tables.Count} 件"
                            + (summary.HasInsert || summary.HasMerge ? " ＋ 初期データ投入" : string.Empty));
        }

        intro.Body = body.ToString().TrimEnd();

        foreach (var file in sqlFiles)
        {
            var step = AddStep(document, $"{file.FileName} を作って実行する", StepKind.Database);
            step.TargetPath = file.RelativePath;
            step.SourceFileId = file.SourceFileId;
            step.Goal = $"{file.Summary}";
            var template = _templates.Resolve(file);
            var owner = file.OwningProject ?? analysis.ProjectName;
            step.IdeOperations.Add("まず、スクリプトをファイルとして用意する。");
            step.IdeOperations.AddRange(VisualStudioGuide.AddFile(file, template, owner));
            step.IdeOperations.Add("次に、このスクリプトを SQL Server に対して実行する。");
            step.IdeOperations.AddRange(VisualStudioGuide.RunSqlScript(file.FileName, databaseName));
            step.CodeBlock = file.Content;
            step.CodeLanguage = "sql";
            step.Explanation = _explainer.Explain(file, analysis, options);
            step.CheckPoints.Add("SSMS の左ツリーで [データベース] を右クリック > [最新の情報に更新] し、作ったテーブルが見えることを確認する。");
            step.CheckPoints.Add("SELECT COUNT(*) FROM <テーブル名>; を実行してエラーにならない。");
            step.Pitfalls.Add("同じスクリプトを 2 回実行してもエラーにならないように書いてある（IF NOT EXISTS / MERGE）。それでも不安なときは、実行前にデータベースをバックアップする。");
            step.Pitfalls.Add("sqlcmd で実行する場合、ファイルが BOM 無し UTF-8 だと -f 65001 を付けないと日本語コメントが化けて構文エラーになる。");
            step.Pitfalls.Add("予約語（checkpoint、open、key など）を列名にすると構文エラーになる。角かっこで囲むか、別名にする。");
        }
    }

    private void BuildSourceChapters(TutorialDocument document, AnalysisResult analysis, TutorialOptions options)
    {
        var targets = analysis.Files
            .Where(f => IsCodeStepTarget(f, options))
            // .cshtml.cs は対になる .cshtml の直後に出すので、ここでは並べない
            .Where(f => !HasOwningPage(analysis, f))
            .OrderBy(f => f.TeachOrder)
            .ToList();

        foreach (var layerGroup in targets.GroupBy(f => f.Layer).OrderBy(g => (int)g.Key))
        {
            StartChapter($"{DescribeLayerChapter(layerGroup.Key, analysis.Stack, HasBrowserSide(analysis), analysis.AspNet)}");

            var intro = AddStep(document, $"この章で作るファイル（{layerGroup.Count()} 件）", StepKind.Overview);
            intro.Goal = DescribeLayerGoal(layerGroup.Key, analysis.Stack, HasBrowserSide(analysis), analysis.AspNet);
            var body = new StringBuilder();
            foreach (var file in layerGroup)
            {
                body.AppendLine($"・{file.RelativePath}");
                body.AppendLine($"　　{file.Summary}");
            }

            intro.Body = body.ToString().TrimEnd();

            foreach (var file in layerGroup)
            {
                // フォームには、同名の Designer.cs / .resx が自動で付いてくる。作った直後に説明する
                var companions = FindCompanions(analysis, file);
                AddFileStep(document, analysis, options, file, companions.Count > 0);

                foreach (var companion in companions)
                {
                    AddGeneratedCompanionStep(document, analysis, options, companion, file);
                }

                // Razor ページは .cshtml と .cshtml.cs の 2 枚 1 組。続けて処理側も書く
                var pageModel = FindPageModel(analysis, file);
                if (pageModel is not null && IsCodeStepTarget(pageModel, options))
                {
                    AddFileStep(document, analysis, options, pageModel);
                }
            }
        }
    }

    private void AddFileStep(TutorialDocument document, AnalysisResult analysis, TutorialOptions options,
        SourceFileRecord file, bool hasDesignerCompanion = true)
    {
        var template = _templates.Resolve(file);
        var owner = file.OwningProject ?? analysis.ProjectName;

        var step = AddStep(document, $"{file.RelativePath} を作る", StepKind.AddFile);
        step.TargetPath = file.RelativePath;
        step.SourceFileId = file.SourceFileId;
        step.Goal = file.Summary ?? FileClassifier.DescribeRole(file.Role);
        step.OperationsTitle = IsJsFile(file)
            ? TutorialStep.TerminalOperationsTitle
            : TutorialStep.DefaultOperationsTitle;
        step.IdeOperations.AddRange(IsJsFile(file)
            ? NodeGuide.AddFile(file)
            : IsAspNetFile(file)
                ? AspNetOperations(analysis, file, owner)
                : VisualStudioGuide.AddFile(file, template, owner, hasDesignerCompanion));
        if (!string.IsNullOrWhiteSpace(template.Remarks))
        {
            step.IdeOperations.Add($"※ {template.Remarks}");
        }

        step.Body = BuildFileBody(analysis, file, template);
        if (string.IsNullOrEmpty(file.Content))
        {
            // 読み込み時にサイズ上限を超えたファイル。本文が無いので、代わりに入手方法を書く
            step.Body += Environment.NewLine + Environment.NewLine
                + "■ 本文について" + Environment.NewLine
                + $"このファイルは読み込み時のサイズ上限を超えていたため、本文を保存していません（{file.ByteSize / 1024:N0} KB）。"
                + Environment.NewLine
                + "「① ソース登録」で［本文を保存する上限］を大きくして読み込み直すと、ここにコードが載ります。"
                + Environment.NewLine
                + "元のファイルをそのままコピーしても構いません。";
            step.CheckPoints.Add("元のファイルと同じ内容になっているかを、サイズと行数で確認する。");
        }
        else
        {
            step.CodeBlock = file.Content;
            step.CodeLanguage = FileClassifier.ToFenceLanguage(file.Language);
        }

        step.Explanation = _explainer.Explain(file, analysis, options);

        step.CheckPoints.Add(IsJsFile(file)
            ? "Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。"
            : "Ctrl+S で保存する。赤い波線が残っていないかを確認する。");
        var typeNames = file.TypeDeclarations.Select(e => e.Name).ToList();
        if (typeNames.Count > 0)
        {
            step.CheckPoints.Add($"宣言されている型: {string.Join("、", typeNames)}。ファイル名と主な型の名前が一致していることを確認する。");
        }

        var unmet = FindUnmetDependencies(analysis, file);
        if (unmet.Count > 0)
        {
            step.CheckPoints.Add(
                "この時点でビルドすると、次の型がまだ無いためエラーになる（後の手順で作るので問題ない）: "
                + string.Join("、", unmet.Take(8)));
        }
        else
        {
            step.CheckPoints.Add(IsJsFile(file)
                ? "ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。"
                : "ここで Ctrl+Shift+B（ビルド）が通る。通らない場合は、直前に貼ったコードの打ち間違いを疑う。");
        }

        step.Pitfalls.AddRange(BuildPitfalls(analysis, file, options));
    }

    private void AddGeneratedCompanionStep(TutorialDocument document, AnalysisResult analysis,
        TutorialOptions options, SourceFileRecord companion, SourceFileRecord owner)
    {
        var step = AddStep(document, $"{companion.RelativePath}（自動生成・手で作らない）", StepKind.IdeGenerated);
        step.TargetPath = companion.RelativePath;
        step.SourceFileId = companion.SourceFileId;
        step.IsIdeGenerated = true;
        step.Goal = $"{owner.FileName} を追加したときに Visual Studio が一緒に作るファイル。中身の意味を知っておく。";
        step.Body = string.Join(Environment.NewLine,
            "【このファイルは Visual Studio が自動生成します。手順として追加する必要はありません】",
            companion.IdeReason ?? string.Empty,
            string.Empty,
            companion.Role == FileRole.Designer
                ? "画面に部品を置く操作（ツールボックスからドラッグ、プロパティの変更）をすると、その内容がこのファイルに書き込まれます。"
                  + "逆に、このファイルを手で書き換えると、次にデザイナーを開いたときに上書きされることがあります。"
                : "リソース（文字列・画像）を入れる箱です。フォームを追加すると空の状態で作られます。",
            string.Empty,
            "元のソースと同じ画面にするには、次のどちらかを行います。",
            "　A) デザイナー（F7 の逆、Shift+F7）でツールボックスから部品を置き、プロパティを設定する。",
            "　B) 下の内容をそのままこのファイルに貼り付ける（学習としては A を勧めるが、同じものを早く作るなら B が確実）。");
        step.CodeBlock = companion.Content;
        step.CodeLanguage = FileClassifier.ToFenceLanguage(companion.Language);
        step.Explanation = _explainer.Explain(companion, analysis, options);
        step.CheckPoints.Add("Shift+F7 でデザイナーを開き、想定した部品が並んでいることを確認する。");
        step.Pitfalls.Add("InitializeComponent の中身を手で削ると、実行時に部品が表示されなくなる。");
        step.Pitfalls.Add(".resx を消すと、フォームが開けなくなることがある。");
    }

    private void BuildGeneratedFileChapter(TutorialDocument document, AnalysisResult analysis, bool needsWindowsForms)
    {
        StartChapter("ビルドで自動生成されるファイル（作らなくてよいもの）");

        var step = AddStep(document, "何が自動で作られるのかを知る", StepKind.IdeGenerated);
        step.IsIdeGenerated = true;
        step.Goal = "「自分で書くファイル」と「勝手に増えるファイル」を区別できるようにする。";
        var body = new StringBuilder();
        body.AppendLine("ビルドすると、次のファイル・フォルダーが自動で作られます。いずれも手で作る必要はなく、消しても次のビルドで作り直されます。");

        if (analysis.Stack == StackKind.JavaScript)
        {
            AppendJsGeneratedFileBody(body, analysis);
            step.Body = body.ToString().TrimEnd();
            step.CheckPoints.Add("npm install の後に node_modules、npm run build の後に dist ができている。");
            step.Pitfalls.Add("node_modules と dist はソース管理に入れない（.gitignore に書く）。package-lock.json は入れる。");
            step.Pitfalls.Add("動きが怪しいときは node_modules を消して npm install からやり直すと直ることがある。");
            AppendFoundGeneratedFiles(document, analysis);
            return;
        }

        body.AppendLine();
        body.AppendLine("● obj フォルダー（中間ファイル）");
        body.AppendLine("　・project.assets.json　… NuGet で取得した部品の一覧と場所。復元（restore）のときに作られる。");
        body.AppendLine("　・<プロジェクト名>.csproj.nuget.g.props / .targets　… NuGet の設定を MSBuild に渡すためのファイル。");
        body.AppendLine("　・<プロジェクト名>.AssemblyInfo.cs　… バージョンや著作権などのアセンブリ情報。SDK 形式では .csproj の設定から自動生成される。");
        body.AppendLine("　・<プロジェクト名>.GlobalUsings.g.cs　… ImplicitUsings を enable にしたときの共通 using。System や System.Linq がここで宣言されるので、各ファイルに書かなくてよい。");
        body.AppendLine("　・Debug/<TFM>/ 配下の .dll / .pdb　… コンパイル結果の置き場。");
        body.AppendLine();
        body.AppendLine("● bin フォルダー（出力）");
        body.AppendLine("　・<プロジェクト名>.exe / .dll　… できあがったプログラム。");
        body.AppendLine("　・<プロジェクト名>.deps.json　… 依存関係の一覧。実行時に使われる。");
        body.AppendLine("　・<プロジェクト名>.runtimeconfig.json　… どの .NET ランタイムで動かすかの指定。");
        body.AppendLine("　・参照した NuGet の .dll　… 実行に必要な部品がコピーされる。");
        if (needsWindowsForms)
        {
            body.AppendLine();
            body.AppendLine("● フォームを追加したときに作られるファイル");
            body.AppendLine("　・<フォーム名>.Designer.cs　… 画面に置いた部品の位置・文字・イベント登録。デザイナー操作の結果が書き込まれる。");
            body.AppendLine("　・<フォーム名>.resx　… そのフォームが使うリソース（文字列・画像）の入れ物。");
            body.AppendLine("　この 2 つは「自動生成」ですが、obj の中とは違って ソース管理に含めるファイル です（消えると画面が失われる）。");
        }

        if (analysis.IsAspNet)
        {
            AppendAspNetGeneratedBody(body);
        }

        body.AppendLine();
        body.AppendLine("● ソリューション／プロジェクトのファイル");
        body.AppendLine("　・.sln、.csproj　… 最初の作成時に生成され、以後もプロジェクト追加や NuGet 追加の操作で自動更新される。");
        body.AppendLine("　・.vs フォルダー　… Visual Studio が使う作業用データ（開いていたファイルなど）。ソース管理には入れない。");
        step.Body = body.ToString().TrimEnd();
        step.CheckPoints.Add("ビルド後に obj と bin フォルダーができている。");
        if (analysis.IsAspNet)
        {
            step.CheckPoints.Add("Properties\\launchSettings.json に、F5 で開く URL が書かれている。");
            step.Pitfalls.Add("launchSettings.json は開発機ごとの設定。発行（publish）したものには含まれないので、本番のポートは別途決める。");
        }
        step.Pitfalls.Add("obj / bin / .vs は Git などのソース管理に入れない（.gitignore に書く）。入れると容量が膨らみ、環境ごとの差分で衝突する。");
        step.Pitfalls.Add("挙動が怪しいときは obj と bin を削除してからビルドし直すと直ることがある（[ビルド] > [ソリューションのクリーン]）。");

        AppendFoundGeneratedFiles(document, analysis);
    }

    /// <summary>読み込んだソースの中に実際に入っていた生成物を一覧にする。</summary>
    private void AppendFoundGeneratedFiles(TutorialDocument document, AnalysisResult analysis)
    {
        var found = analysis.IdeGeneratedFiles
            .Where(f => f.Role is FileRole.BuildGenerated or FileRole.LockFile)
            .OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (found.Count == 0)
        {
            return;
        }

        var listStep = AddStep(document, $"読み込んだソースに含まれていた自動生成ファイル（{found.Count} 件）", StepKind.IdeGenerated);
        listStep.IsIdeGenerated = true;
        listStep.Goal = "元のソースツリーに入っていた生成物。作成手順は不要。";
        var listBody = new StringBuilder();
        foreach (var file in found)
        {
            listBody.AppendLine($"・{file.RelativePath}");
            listBody.AppendLine($"　　{file.IdeReason}");
        }

        listStep.Body = listBody.ToString().TrimEnd();
    }

    private void BuildBuildChapter(TutorialDocument document, AnalysisResult analysis)
    {
        StartChapter("ビルドする");

        var step = AddStep(document, "ソリューション全体をビルドする", StepKind.Build);
        step.Goal = "書いたコードが、実行できる形になるかを確かめる。";
        step.IdeOperations.AddRange(VisualStudioGuide.Build());
        step.Body = string.Join(Environment.NewLine,
            "ビルドは「ソースコード → .dll / .exe」への変換です。",
            "参照関係の順に、依存されている側から自動でビルドされます。",
            analysis.Projects.Count > 1
                ? $"このソリューションでは {string.Join(" → ", OrderProjects(analysis).Select(p => p.Name))} の順にビルドされます。"
                : string.Empty,
            string.Empty,
            "警告（黄色）は止まらずに進みますが、null に関する警告はバグの元なので、できるだけ消しておくのが良いです。");
        step.CheckPoints.Add("[出力] ウィンドウに「失敗 0」と出る。");
        step.CheckPoints.Add("bin フォルダーに .exe（または .dll）ができている。");

        var errors = AddStep(document, "ビルドエラーが出たときの読み方", StepKind.Troubleshoot);
        errors.Goal = "エラーメッセージから原因を特定できるようにする。";
        var body = new StringBuilder();
        body.AppendLine("エラーは「CS + 数字」で種類が決まっています。よく出るものと対処は次のとおりです。");
        body.AppendLine();
        foreach (var (message, cause, fix) in VisualStudioGuide.CommonBuildErrors())
        {
            body.AppendLine($"● {message}");
            body.AppendLine($"　原因: {cause}");
            body.AppendLine($"　対処: {fix}");
            body.AppendLine();
        }

        errors.Body = body.ToString().TrimEnd();
        errors.CheckPoints.Add("エラー一覧の [説明] 列をダブルクリックすると、その行へ飛べる。");
    }

    private void BuildRunChapter(TutorialDocument document, AnalysisResult analysis, bool usesSqlServer)
    {
        StartChapter("実行して動きを確かめる");

        var startup = analysis.Projects.FirstOrDefault(p => p.UseWindowsForms)
                      ?? analysis.Projects.FirstOrDefault(p =>
                          string.Equals(p.OutputType, "Exe", StringComparison.OrdinalIgnoreCase))
                      ?? analysis.Projects.FirstOrDefault();

        if (usesSqlServer)
        {
            var connection = AddStep(document, "接続文字列を確認する", StepKind.Verify);
            connection.Goal = "アプリがデータベースを見つけられるようにする。ここを間違えると起動直後にエラーになる。";
            var database = analysis.Files
                .Where(f => f.Role == FileRole.SqlScript)
                .Select(f => SqlScriptParser.Parse(f.Content).Databases.FirstOrDefault())
                .FirstOrDefault(n => n is not null);
            connection.IdeOperations.AddRange(VisualStudioGuide.CheckConnectionString(database));
            connection.CheckPoints.Add("appsettings.json が bin フォルダーにコピーされている（プロパティの [出力ディレクトリにコピー] が [新しい場合はコピーする]）。");
            connection.Pitfalls.Add("JSON の中の \\ は 2 つ重ねる。Server=.\\\\SQLEXPRESS と書く。");
        }

        var run = AddStep(document, "実行する（F5）", StepKind.Run);
        run.Goal = "完成したアプリを起動する。";
        run.IdeOperations.AddRange(VisualStudioGuide.Run(startup?.Name ?? analysis.ProjectName));
        run.CheckPoints.Add("アプリのウィンドウが表示される（コンソールアプリの場合は黒い画面に出力が出る）。");

        var forms = analysis.Files.Where(f => f.Role == FileRole.WinFormsForm).OrderBy(f => f.TeachOrder).ToList();
        if (forms.Count > 0)
        {
            var verify = AddStep(document, $"画面ごとの動作確認（{forms.Count} 画面）", StepKind.Verify);
            verify.Goal = "作った画面が、想定どおりに出るかを 1 つずつ確かめる。";
            var body = new StringBuilder();
            body.AppendLine("次の画面を順に開いて確認します。");
            body.AppendLine();
            foreach (var form in forms)
            {
                var typeName = form.TypeDeclarations.FirstOrDefault()?.Name
                               ?? Path.GetFileNameWithoutExtension(form.FileName);
                body.AppendLine($"・{typeName}（{form.RelativePath}）");
                body.AppendLine($"　　{form.Summary}");
            }

            verify.Body = body.ToString().TrimEnd();
            verify.CheckPoints.Add("それぞれの画面が開き、ボタンを押してもエラーダイアログが出ない。");
        }

        var issues = AddStep(document, "実行できないときの確認", StepKind.Troubleshoot);
        issues.Goal = "起動しない・落ちるときの切り分け。";
        var issueBody = new StringBuilder();
        foreach (var (symptom, cause, fix) in VisualStudioGuide.CommonRuntimeIssues(usesSqlServer))
        {
            issueBody.AppendLine($"● {symptom}");
            issueBody.AppendLine($"　原因: {cause}");
            issueBody.AppendLine($"　対処: {fix}");
            issueBody.AppendLine();
        }

        issues.Body = issueBody.ToString().TrimEnd();
        issues.CheckPoints.Add("例外の内容は [出力] ウィンドウと [例外設定] で確認できる。F9 でブレークポイントを置き、F10 で 1 行ずつ追うのが基本。");
    }

    private void BuildTestChapter(TutorialDocument document, AnalysisResult analysis)
    {
        var testProject = analysis.Projects.FirstOrDefault(p => p.IsTestProject);
        if (testProject is null)
        {
            return;
        }

        StartChapter("単体テストを動かす");

        var count = analysis.Files.Count(f => f.Role == FileRole.Test);
        var step = AddStep(document, "テストをまとめて実行する", StepKind.Verify);
        step.Goal = "作ったクラスが期待どおり動くかを、自動で確認する。";
        step.IdeOperations.AddRange(VisualStudioGuide.RunTests(testProject.Name));
        step.Body = string.Join(Environment.NewLine,
            $"テストプロジェクト {testProject.Name} には、テストコードが {count} ファイル入っています。",
            "テストは「入力 → 実行 → 期待値と比較（Assert）」の 3 段で書きます。",
            "手で画面を触って確認する代わりに、コードで確認するので、直したときの壊れ方に早く気づけます。");
        step.CheckPoints.Add("テスト エクスプローラーで、すべて緑になる。");
        step.Pitfalls.Add("データベースを使うテストは、先にデータベースを作っておく必要がある。");
        step.Pitfalls.Add("テストが 1 件も出てこないときは、ビルドが失敗しているか、Microsoft.NET.Test.Sdk が入っていない。");
    }

    private void BuildGlossaryChapter(TutorialDocument document, AnalysisResult analysis)
    {
        if (analysis.DetectedTerms.Count == 0)
        {
            return;
        }

        StartChapter("用語集");

        foreach (var term in analysis.DetectedTerms)
        {
            document.Terms.Add(term);
        }

        AddUsedKeywordStep(document, analysis);

        foreach (var categoryGroup in analysis.DetectedTerms
                     .GroupBy(t => t.Category)
                     .OrderBy(g => CategoryOrder(g.Key)))
        {
            var step = AddStep(document, $"{categoryGroup.Key}（{categoryGroup.Count()} 語）", StepKind.Glossary);
            step.Goal = "このソースに出てくる言葉の意味。分からない語が出たらここへ戻る。";
            var body = new StringBuilder();
            foreach (var term in categoryGroup.OrderBy(t => t.Term, StringComparer.Ordinal))
            {
                var reading = string.IsNullOrWhiteSpace(term.Reading) ? string.Empty : $"（{term.Reading}）";
                body.AppendLine($"● {term.Term}{reading}");
                body.AppendLine($"　{term.Description}");
                body.AppendLine();
            }

            step.Body = body.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// ソースで実際に使われている C# のキーワードを、Microsoft 公式の分類つきで並べる。
    /// 分類と説明ページの URL は「⑦ 定義の更新」で公式から取り込んだものを使うので、
    /// 言語に語が増えたら、この一覧にも自動で反映される。
    /// </summary>
    private void AddUsedKeywordStep(TutorialDocument document, AnalysisResult analysis)
    {
        if (_languageKeywords.Count == 0)
        {
            return;
        }

        var tokens = CollectIdentifiers(analysis);
        var techs = TechsFor(analysis);
        var importedPackages = CollectImportedPackages(analysis);
        var used = _languageKeywords
            .Where(k => techs.Contains(k.Tech))
            .Where(k => k.Category != KeywordCategory.Operator)
            .Where(k => IsActuallyUsed(k, tokens, importedPackages))
            .OrderBy(k => k.Tech)
            .ThenBy(k => k.Category)
            .ThenBy(k => k.Keyword, StringComparer.Ordinal)
            .ToList();

        if (used.Count == 0)
        {
            return;
        }

        var languageName = analysis.Stack == StackKind.JavaScript
            ? "JavaScript"
            : analysis.IsAspNet ? "C# / ASP.NET Core" : "C#";
        var step = AddStep(document, $"このソースで使っている {languageName} のキーワード・API（{used.Count} 語）",
            StepKind.Glossary);
        step.Goal = "コードに出てくる語の一覧。分からない語は公式の説明ページで確かめられる。";

        var builder = new StringBuilder();
        builder.AppendLine(analysis.Stack == StackKind.JavaScript
            ? "分類は MDN・Node.js・React・Vue の公式ドキュメントに従っています。"
            : analysis.IsAspNet
                ? "分類は Microsoft 公式の「C# のキーワード」と「ASP.NET Core ドキュメント」に従っています。"
                : "分類は Microsoft 公式の「C# のキーワード」に従っています。");
        builder.AppendLine("予約語は識別子に使えません。文脈キーワードは決まった場所でだけ特別な意味になり、"
                           + "それ以外の場所では変数名などに使えます。");
        builder.AppendLine();

        foreach (var group in used.GroupBy(k => DescribeKeywordGroup(k)))
        {
            builder.AppendLine($"■ {group.Key}（{group.Count()} 語）");
            foreach (var keyword in group)
            {
                var detail = string.IsNullOrWhiteSpace(keyword.Detail) ? string.Empty : $"（{keyword.Detail}）";
                builder.AppendLine($"・{keyword.Keyword}{detail}　{keyword.DocUrl}");
            }

            builder.AppendLine();
        }

        step.Body = builder.ToString().TrimEnd();
        step.CheckPoints.Add("知らない語があれば、URL を開いて公式の説明を読む。");
    }

    /// <summary>
    /// この手順書で対象にする技術区分。
    /// C# のソースなら C# の定義、JavaScript のソースなら JavaScript と、使っているフレームワークの定義を見る。
    /// </summary>
    private static HashSet<DefinitionTech> TechsFor(AnalysisResult analysis)
    {
        var techs = new HashSet<DefinitionTech>();

        if (analysis.Stack is StackKind.DotNet or StackKind.Mixed)
        {
            techs.Add(DefinitionTech.CSharp);

            if (analysis.IsAspNet)
            {
                techs.Add(DefinitionTech.AspNet);
            }
        }

        if (analysis.Stack is StackKind.JavaScript or StackKind.Mixed)
        {
            techs.Add(DefinitionTech.JavaScript);
            techs.Add(DefinitionTech.Node);

            switch (analysis.Framework)
            {
                case WebFramework.React:
                    techs.Add(DefinitionTech.React);
                    break;
                case WebFramework.Vue:
                    techs.Add(DefinitionTech.Vue);
                    break;
            }
        }

        return techs;
    }

    /// <summary>
    /// 定義に載っている書き方を、ソース中の綴りに合わせる。
    /// 「node:fs」→「fs」、Vue や React の「ref()」→「ref」。
    /// 公式の一覧は呼び出しの形で書かれているが、ソースに出てくるのは名前だけのため。
    /// </summary>
    internal static string NormalizeKeywordForSearch(string keyword) => StripModulePrefix(keyword);

    /// <summary>用語集の小見出し。「Vue の API」のように、英字の分類名の前には空白を入れる。</summary>
    private static string DescribeKeywordGroup(LanguageKeyword keyword)
    {
        var label = keyword.CategoryLabel;
        var separator = label.Length > 0 && char.IsAscii(label[0]) ? " の " : " の";
        return keyword.TechLabel + separator + label;
    }

    private static string StripModulePrefix(string keyword)
    {
        var name = keyword.StartsWith("node:", StringComparison.Ordinal) ? keyword[5..] : keyword;
        return name.EndsWith("()", StringComparison.Ordinal) ? name[..^2] : name;
    }

    /// <summary>import / require で実際に読み込んでいるパッケージ名。</summary>
    private static HashSet<string> CollectImportedPackages(AnalysisResult analysis)
    {
        var packages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var import in analysis.JsSyntax.Values.SelectMany(s => s.Imports))
        {
            if (import.PackageName is { } package)
            {
                packages.Add(package);
                packages.Add(StripModulePrefix(package));
            }

            packages.Add(import.Specifier);
            packages.Add(StripModulePrefix(import.Specifier));
        }

        return packages;
    }

    /// <summary>
    /// その語を用語集に載せるか。
    /// 組み込みモジュールは「実際に import しているか」で判断する
    /// （path や fs は、ふつうの変数名としても出てくるため）。
    /// 使われなくなった古い予約語（ECMAScript 1〜3）は、名前が一致しても載せない。
    /// </summary>
    private static bool IsActuallyUsed(LanguageKeyword keyword, HashSet<string> tokens,
        HashSet<string> importedPackages)
    {
        if (keyword.Detail?.Contains("古い規格", StringComparison.Ordinal) == true)
        {
            return false;
        }

        if (keyword.Category == KeywordCategory.Module)
        {
            return importedPackages.Contains(keyword.Keyword)
                   || importedPackages.Contains(StripModulePrefix(keyword.Keyword));
        }

        // ASP.NET Core は書き方がふつうの識別子と違うので、別に突き合わせる
        if (keyword.Tech == DefinitionTech.AspNet)
        {
            return keyword.Category switch
            {
                // @page などのディレクティブは、そのままの綴りで .cshtml に出てくる
                KeywordCategory.Directive => tokens.Contains(keyword.Keyword),
                // タグヘルパーは「<form> に asp- 属性が付いている」形で使う
                KeywordCategory.TagHelper => tokens.Contains("<" + AspNetDocsParser.TargetTagOf(keyword.Keyword) + ">"),
                // ミドルウェアは Program.cs の UseXxx / AddXxx で呼ばれる
                KeywordCategory.Middleware => tokens.Contains("Use" + keyword.Keyword.Replace(" ", string.Empty))
                                              || tokens.Contains("Add" + keyword.Keyword.Replace(" ", string.Empty))
                                              || tokens.Contains("Map" + keyword.Keyword.Replace(" ", string.Empty)),
                _ => tokens.Contains(keyword.Keyword),
            };
        }

        return tokens.Contains(keyword.Keyword) || tokens.Contains(StripModulePrefix(keyword.Keyword));
    }

    /// <summary>ソースに出てくる識別子（＝キーワード候補）を集める。</summary>
    private static HashSet<string> CollectIdentifiers(AnalysisResult analysis)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);

        // Razor（.cshtml）は @page などの指示と、asp- 属性の付いたタグを拾う
        foreach (var (path, razor) in analysis.RazorSyntax)
        {
            foreach (var directive in razor.Directives)
            {
                tokens.Add("@" + directive.Name);
            }

            foreach (var helper in razor.TagHelpers)
            {
                tokens.Add(helper);
            }

            var file = analysis.FindByPath(path);
            if (file?.Content is { Length: > 0 } content && razor.TagHelpers.Any(t => t.StartsWith("asp-", StringComparison.Ordinal)))
            {
                foreach (var match in HtmlTagRegex.Matches(content).Cast<System.Text.RegularExpressions.Match>())
                {
                    tokens.Add("<" + match.Groups[1].Value.ToLowerInvariant() + ">");
                }
            }
        }

        foreach (var file in analysis.Files.Where(f =>
                     f.Language == LanguageKind.CSharp || JavaScriptParser.IsJavaScriptFamily(f.Language)))
        {
            // .vue は <template> に書く v-if などもキーワードなので、本文をそのまま見る
            var text = file.Language == LanguageKind.Vue
                ? file.Content
                : analysis.CSharpSyntax.TryGetValue(file.RelativePath, out var syntax)
                    ? syntax.MaskedText
                    : analysis.JsSyntax.TryGetValue(file.RelativePath, out var jsSyntax)
                        ? jsSyntax.MaskedText
                        : file.Content;

            foreach (var match in IdentifierRegex.Matches(text).Cast<System.Text.RegularExpressions.Match>())
            {
                tokens.Add(match.Value);
            }

            foreach (var match in DirectiveRegex.Matches(text).Cast<System.Text.RegularExpressions.Match>())
            {
                tokens.Add(match.Value);
            }
        }

        return tokens;
    }

    /// <summary>Vue のディレクティブ（v-if / v-for …）と、組み込みコンポーネント（&lt;Teleport&gt;）。</summary>
    private static readonly System.Text.RegularExpressions.Regex DirectiveRegex =
        new(@"v-[a-z][a-z-]*|<[A-Z][A-Za-z]*>", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly System.Text.RegularExpressions.Regex IdentifierRegex =
        new(@"[A-Za-z_][A-Za-z0-9_]*", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Razor の中の HTML タグ名（タグヘルパーを使っているかの判定に使う）。</summary>
    private static readonly System.Text.RegularExpressions.Regex HtmlTagRegex =
        new(@"<([a-zA-Z][a-zA-Z0-9-]*)", System.Text.RegularExpressions.RegexOptions.Compiled);

    // =======================================================================
    // 部品
    // =======================================================================

    private void StartChapter(string title)
    {
        _chapterNo++;
        _chapterTitle = title;
    }

    private TutorialStep AddStep(TutorialDocument document, string title, StepKind kind)
    {
        // 操作欄の見出しは、手順を作った時点のスタックに合わせる
        _stepNo++;
        var step = new TutorialStep
        {
            ChapterNo = _chapterNo,
            ChapterTitle = $"第 {_chapterNo} 章　{_chapterTitle}",
            StepNo = _stepNo,
            StepLabel = $"手順 {_stepNo}",
            Title = title,
            Kind = kind,
            OperationsTitle = _operationsTitle,
        };
        document.Steps.Add(step);
        return step;
    }

    private static string BuildOverviewBody(AnalysisResult analysis)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"■ 作るもの: {analysis.ProjectName}");
        builder.AppendLine($"■ 種別: {analysis.DetectedKind}");
        builder.AppendLine();
        builder.AppendLine("■ 規模");
        builder.AppendLine($"・プロジェクト: {analysis.Projects.Count} 個");
        var codeFiles = analysis.Files.Where(f => !f.IsIdeGenerated).ToList();
        builder.AppendLine($"・自分で書くファイル: {codeFiles.Count} 個（{codeFiles.Sum(f => f.LineCount):N0} 行）");
        builder.AppendLine($"・自動生成されるファイル: {analysis.Files.Count - codeFiles.Count} 個（手で作らない）");
        var formCount = analysis.Files.Count(f => f.Role == FileRole.WinFormsForm);
        if (formCount > 0)
        {
            builder.AppendLine($"・画面（フォーム）: {formCount} 個");
        }

        var tableCount = analysis.Files.Where(f => f.Role == FileRole.SqlScript)
            .Sum(f => f.SqlTables.Count());
        if (tableCount > 0)
        {
            builder.AppendLine($"・データベースのテーブル: {tableCount} 個");
        }

        var typeCount = analysis.Files.Sum(f => f.TypeDeclarations.Count());
        builder.AppendLine($"・宣言する型（クラスなど）: {typeCount} 個");
        builder.AppendLine();

        builder.AppendLine("■ プロジェクトの構成");
        foreach (var project in analysis.Projects)
        {
            builder.AppendLine($"● {project.Name}　（{project.TemplateName} / {project.TargetFramework}）");
            var files = analysis.Files.Count(f => string.Equals(f.OwningProject, project.Name, StringComparison.OrdinalIgnoreCase));
            builder.AppendLine($"　ファイル {files} 個"
                               + (project.Packages.Count > 0 ? $" / NuGet {project.Packages.Count} 件" : string.Empty)
                               + (project.ProjectReferences.Count > 0 ? $" / 参照 {project.ProjectReferences.Count} 件" : string.Empty));
        }

        builder.AppendLine();
        builder.AppendLine("■ 作る順番の考え方");
        builder.AppendLine("下の層（他から使われるもの）から上の層（使う側）へ向かって作ります。");
        builder.AppendLine("こうすると、コードを書いた時点で必要な相手がすでにあるので、途中でビルドが通らなくなりません。");
        builder.AppendLine();
        var layerNo = 0;
        foreach (var layerGroup in analysis.Files
                     .Where(f => !f.IsIdeGenerated)
                     .GroupBy(f => f.Layer)
                     .OrderBy(g => (int)g.Key))
        {
            builder.AppendLine($"　{++layerNo,2}. {FileClassifier.DescribeLayer(layerGroup.Key)}　（{layerGroup.Count()} ファイル）");
        }

        return builder.ToString().TrimEnd();
    }

    private static string BuildFlowBody(TutorialDocument document)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"全部で {document.ChapterCount} 章 / {document.StepCount} 手順です。");
        builder.AppendLine();
        foreach (var (chapterNo, title, stepCount) in document.Chapters)
        {
            var range = document.Steps.Where(s => s.ChapterNo == chapterNo).ToList();
            builder.AppendLine($"{title}　（手順 {range.Min(s => s.StepNo)} 〜 {range.Max(s => s.StepNo)} / {stepCount} 手順）");
        }

        builder.AppendLine();
        builder.AppendLine("※ 章はこの順に進める前提で書いています。飛ばすと、参照先が無くてビルドできない状態になります。");
        return builder.ToString().TrimEnd();
    }

    private static string BuildProjectBody(ProjectDescriptor project, AnalysisResult analysis)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"■ このプロジェクトの役割");
        builder.AppendLine(DescribeProjectPurpose(project, analysis));
        builder.AppendLine();
        builder.AppendLine("■ 選ぶテンプレート");
        builder.AppendLine($"{project.TemplateName}　（C#）");
        builder.AppendLine();
        builder.AppendLine("■ 主な設定");
        builder.AppendLine($"・対象フレームワーク: {project.TargetFramework ?? "（既定）"}");
        builder.AppendLine($"・出力の種類: {project.OutputType ?? "Library（.dll）"}");
        if (project.UseWindowsForms)
        {
            builder.AppendLine("・Windows フォーム: 使う（テンプレートを選ぶと自動で設定される）");
        }

        if (project.ImplicitUsings)
        {
            builder.AppendLine("・暗黙の using: 有効（System などの using を各ファイルに書かなくてよい）");
        }

        if (!string.IsNullOrWhiteSpace(project.Nullable))
        {
            builder.AppendLine($"・null 許容: {project.Nullable}（null が入りうる場所を警告してくれる）");
        }

        return builder.ToString().TrimEnd();
    }

    private static string DescribeProjectPurpose(ProjectDescriptor project, AnalysisResult analysis)
    {
        if (project.IsTestProject)
        {
            return "ほかのプロジェクトのクラスを自動でテストするためのプロジェクト。製品には含まれない。";
        }

        if (project.UseWindowsForms)
        {
            return "画面（ウィンドウ）を持つ実行ファイルを作るプロジェクト。ユーザーが直接触る部分。";
        }

        if (string.Equals(project.OutputType, "Exe", StringComparison.OrdinalIgnoreCase))
        {
            return "コマンドから実行するプログラムを作るプロジェクト。";
        }

        var layers = analysis.Files
            .Where(f => string.Equals(f.OwningProject, project.Name, StringComparison.OrdinalIgnoreCase))
            .Select(f => FileClassifier.DescribeLayer(f.Layer))
            .Distinct()
            .Take(4)
            .ToList();
        var detail = layers.Count > 0 ? $"（{string.Join("・", layers)}）" : string.Empty;
        return $"画面から呼び出される処理をまとめたライブラリ{detail}。単体では動かず、ほかのプロジェクトから参照して使う。";
    }

    private string BuildFileBody(AnalysisResult analysis, SourceFileRecord file, ItemTemplateRule template)
    {
        var builder = new StringBuilder();
        builder.AppendLine("■ なぜ、この順番で作るのか");
        var dependencies = analysis.Dependencies
            .Where(d => d.Kind == DependencyKind.TypeReference
                        && string.Equals(d.FromPath, file.RelativePath, StringComparison.OrdinalIgnoreCase)
                        && d.ToPath is not null)
            .Select(d => analysis.FindByPath(d.ToPath!))
            .Where(f => f is not null)
            .Select(f => f!)
            .ToList();

        // .cshtml と .cshtml.cs は 2 枚 1 組で、必ずこの順に並べて作る。
        // 依存の向きは「.cshtml → PageModel」だが、手順としては .cshtml が先なので、別の文にする
        var pageModel = FindPageModel(analysis, file);
        if (pageModel is not null)
        {
            dependencies.RemoveAll(f => ReferenceEquals(f, pageModel));
            builder.AppendLine($"このファイルは見た目（HTML）です。処理を書く {pageModel.FileName} は、"
                               + "同時に作られるので、次の手順で続けて書きます。");
        }

        var already = dependencies.Where(f => f.TeachOrder < file.TeachOrder).ToList();
        var later = dependencies.Where(f => f.TeachOrder > file.TeachOrder).ToList();

        if (already.Count > 0)
        {
            builder.AppendLine($"このファイルは、すでに作った {string.Join("、", already.Select(f => f.FileName).Distinct())} を使います。");
        }

        if (later.Count > 0)
        {
            builder.AppendLine($"まだ作っていない {string.Join("、", later.Select(f => f.FileName).Distinct())} も使うため、ここではビルドが通りません（後の手順で解消します）。");
        }

        if (already.Count == 0 && later.Count == 0 && pageModel is null)
        {
            builder.AppendLine("このファイルは、ほかの自作クラスに依存していません。単独でビルドできるので、最初のほうで作ります。");
        }

        var usedBy = analysis.Dependencies
            .Where(d => d.Kind == DependencyKind.TypeReference
                        && string.Equals(d.ToPath, file.RelativePath, StringComparison.OrdinalIgnoreCase))
            .Select(d => analysis.FindByPath(d.FromPath))
            .Where(f => f is not null)
            .Select(f => f!.FileName)
            .Distinct()
            .ToList();
        if (usedBy.Count > 0)
        {
            builder.AppendLine($"逆に、このファイルは {string.Join("、", usedBy.Take(6))}"
                               + (usedBy.Count > 6 ? $" ほか {usedBy.Count - 6} 件" : string.Empty) + " から使われます。");
        }

        builder.AppendLine();
        builder.AppendLine("■ 追加のしかた");
        if (IsJsFile(file))
        {
            builder.AppendLine("エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。");
        }
        else
        {
            builder.AppendLine($"テンプレート: {template.TemplateName}　（{template.DialogPath}）");
        }
        builder.AppendLine($"置き場所: {(string.IsNullOrEmpty(file.DirectoryPath) ? "プロジェクトの直下" : file.DirectoryPath)}");
        builder.AppendLine($"ファイル名: {file.FileName}");
        builder.AppendLine($"行数: {file.LineCount:N0} 行");

        return builder.ToString().TrimEnd();
    }

    private static List<string> BuildPitfalls(AnalysisResult analysis, SourceFileRecord file, TutorialOptions options)
    {
        var pitfalls = new List<string>();

        if (file.Language == LanguageKind.CSharp)
        {
            analysis.CSharpSyntax.TryGetValue(file.RelativePath, out var syntax);
            var expectedNamespace = BuildExpectedNamespace(analysis, file);
            if (syntax?.NamespaceName is not null && expectedNamespace is not null
                && !string.Equals(syntax.NamespaceName, expectedNamespace, StringComparison.Ordinal))
            {
                pitfalls.Add($"新しい項目を追加すると namespace は自動で {expectedNamespace} になるが、このファイルは {syntax.NamespaceName} である。"
                             + "貼り付けたあとに namespace 行がコードのとおりになっているかを確認する。");
            }

            var mainType = file.TypeDeclarations.FirstOrDefault();
            if (mainType is not null)
            {
                var expectedFileName = mainType.Name + ".cs";
                if (!string.Equals(expectedFileName, file.FileName, StringComparison.OrdinalIgnoreCase)
                    && file.TypeDeclarations.Count() == 1)
                {
                    pitfalls.Add($"ファイル名（{file.FileName}）と型名（{mainType.Name}）が違う。C# では一致していなくてもビルドできるが、"
                                 + "追加ダイアログで入れた名前がそのままクラス名になるので、貼り付け後にクラス名を確認する。");
                }
            }

            if (file.AllElements.Any(e => e.Modifiers?.Contains("partial", StringComparison.Ordinal) == true))
            {
                pitfalls.Add("partial が付いている型は、別のファイルにも続きがある。片方だけ貼ってもビルドは通るが、動作は不完全になる。");
            }

            if (syntax?.CallsInitializeComponent == true && file.Role != FileRole.Designer)
            {
                pitfalls.Add("コンストラクターの InitializeComponent() は、同名の .Designer.cs にあるメソッドを呼んでいる。"
                             + "Designer 側を作る（または貼る）前だと CS0103 になる。");
            }
        }

        if (IsJsFile(file))
        {
            pitfalls.AddRange(BuildJsPitfalls(analysis, file));
        }

        if (file.LineCount > options.MaxCodeLines)
        {
            pitfalls.Add($"{file.LineCount:N0} 行と長いので、貼り付けは一度に行い、途中でビルドしないこと。"
                         + "打ち込む場合は、クラスの枠 → フィールド → メソッドの順に埋めると混乱しにくい。");
        }

        if (file.Content.Any(c => c > 0x7F))
        {
            pitfalls.Add(IsJsFile(file)
                ? "日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。"
                : "日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（[ファイル] > [名前を付けて保存] > [エンコード付きで保存]）。");
        }

        if (file.Role == FileRole.Config)
        {
            pitfalls.Add("設定ファイルは、プロパティで [出力ディレクトリにコピー] を [新しい場合はコピーする] にしないと実行時に見つからない。");
        }

        return pitfalls;
    }

    /// <summary>フォルダー構成から、Visual Studio が既定で付ける名前空間を推測する。</summary>
    internal static string? BuildExpectedNamespace(AnalysisResult analysis, SourceFileRecord file)
    {
        var project = analysis.Projects.FirstOrDefault(p =>
            string.Equals(p.Name, file.OwningProject, StringComparison.OrdinalIgnoreCase));
        if (project is null)
        {
            return null;
        }

        var root = project.RootNamespace ?? project.Name;
        var relative = VisualStudioGuide.StripProjectPrefix(file.DirectoryPath, project.Name);
        if (string.IsNullOrEmpty(relative))
        {
            return root;
        }

        return root + "." + relative.Replace('\\', '.');
    }

    /// <summary>この手順の時点でまだ作られていない依存先の型名。</summary>
    internal static List<string> FindUnmetDependencies(AnalysisResult analysis, SourceFileRecord file) =>
        analysis.Dependencies
            .Where(d => d.Kind == DependencyKind.TypeReference
                        && string.Equals(d.FromPath, file.RelativePath, StringComparison.OrdinalIgnoreCase)
                        && d.ToPath is not null)
            .Select(d => (Dependency: d, Target: analysis.FindByPath(d.ToPath!)))
            .Where(x => x.Target is not null && x.Target.TeachOrder > file.TeachOrder)
            .Select(x => x.Dependency.Detail ?? x.Target!.FileName)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>フォームに付いてくる Designer / resx を探す。</summary>
    internal static List<SourceFileRecord> FindCompanions(AnalysisResult analysis, SourceFileRecord file)
    {
        if (file.Role is not (FileRole.WinFormsForm or FileRole.UserControl))
        {
            return new List<SourceFileRecord>();
        }

        var baseName = Path.GetFileNameWithoutExtension(file.FileName);
        return analysis.Files
            .Where(f => !ReferenceEquals(f, file)
                        && f.Role is FileRole.Designer or FileRole.Resource
                        && string.Equals(f.DirectoryPath, file.DirectoryPath, StringComparison.OrdinalIgnoreCase)
                        && Path.GetFileName(f.RelativePath)
                            .StartsWith(baseName + ".", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.Role == FileRole.Designer ? 0 : 1)
            .ToList();
    }

    /// <summary>手順として「作る」対象になるファイルか。</summary>
    internal static bool IsCodeStepTarget(SourceFileRecord file, TutorialOptions options)
    {
        if (file.Role is FileRole.Solution or FileRole.ProjectFile or FileRole.SqlScript or FileRole.BuildGenerated)
        {
            return false;
        }

        // package.json / package-lock.json / vite.config.js は「プロジェクトを作る」章で扱う
        if (file.Role is FileRole.PackageManifest or FileRole.LockFile or FileRole.BuildConfig)
        {
            return false;
        }

        // Designer / resx は、対応するフォームの直後に別手順として出す
        if (file.Role is FileRole.Designer or FileRole.Resource)
        {
            return false;
        }

        if (file.Role == FileRole.Test && !options.IncludeTests)
        {
            return false;
        }

        if (file.Role == FileRole.Document && !options.IncludeDocuments)
        {
            return false;
        }

        return true;
    }

    /// <summary>参照される側を先にしたプロジェクトの並び。</summary>
    internal static List<ProjectDescriptor> OrderProjects(AnalysisResult analysis)
    {
        var sorted = DependencyAnalyzer.TopologicalSort(
            analysis.Projects
                .OrderBy(p => p.IsTestProject ? 1 : 0)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            project => project.ProjectReferences
                .Select(r => DependencyAnalyzer.ResolveRelative(project.ProjectFilePath, r)),
            project => project.ProjectFilePath,
            out _);

        return sorted;
    }

    private static string? FindOwningProject(AnalysisResult analysis, string folder) =>
        analysis.Files
            .FirstOrDefault(f => string.Equals(f.DirectoryPath, folder, StringComparison.OrdinalIgnoreCase))
            ?.OwningProject;

    private static string DescribeLayerChapter(CodeLayer layer, StackKind stack = StackKind.DotNet,
        bool hasBrowserSide = true, AspNetStyle aspNet = AspNetStyle.None)
    {
        if (aspNet != AspNetStyle.None && stack != StackKind.JavaScript)
        {
            var aspNetTitle = DescribeAspNetLayerChapter(layer, aspNet);
            if (aspNetTitle is not null)
            {
                return aspNetTitle;
            }
        }

        if (stack == StackKind.JavaScript)
        {
            switch (layer)
            {
                case CodeLayer.UiForm:
                    return "画面（ビュー）を作る";
                case CodeLayer.UiSupport:
                    return "画面部品とスタイルを作る";
                case CodeLayer.Service:
                    return hasBrowserSide ? "API を呼ぶ部分・サーバーの処理を作る" : "API（ルート）と処理を作る";
                case CodeLayer.DataAccess:
                    return "データベースに接続する部分を作る";
                case CodeLayer.EntryPoint:
                    // 画面を持たないサーバーには HTML が無い
                    return hasBrowserSide ? "入口（HTML と起動スクリプト）を作る" : "起動処理（サーバーの入口）を作る";
            }
        }

        return DescribeLayerChapterCore(layer);
    }

    private static string DescribeLayerChapterCore(CodeLayer layer) => layer switch
    {
        CodeLayer.Configuration => "設定ファイルを作る",
        CodeLayer.Model => "データの形（モデル）を作る",
        CodeLayer.Utility => "共通で使う道具を作る",
        CodeLayer.DataAccess => "データベースに接続する部分を作る",
        CodeLayer.Repository => "データの出し入れ（リポジトリ）を作る",
        CodeLayer.Service => "処理の流れ（サービス）を作る",
        CodeLayer.UiSupport => "画面の土台と部品を作る",
        CodeLayer.UiForm => "画面（フォーム）を作る",
        CodeLayer.EntryPoint => "起動処理を作る",
        CodeLayer.Test => "単体テストを書く",
        CodeLayer.Script => "補助スクリプトを用意する",
        CodeLayer.Document => "ドキュメントを用意する",
        _ => "そのほかのファイルを作る",
    };

    private static string DescribeLayerGoal(CodeLayer layer, StackKind stack = StackKind.DotNet,
        bool hasBrowserSide = true, AspNetStyle aspNet = AspNetStyle.None)
    {
        if (aspNet != AspNetStyle.None && stack != StackKind.JavaScript)
        {
            var aspNetGoal = DescribeAspNetLayerGoal(layer, aspNet);
            if (aspNetGoal is not null)
            {
                return aspNetGoal;
            }
        }

        if (stack == StackKind.JavaScript && layer == CodeLayer.EntryPoint && !hasBrowserSide)
        {
            return "サーバーの入口を書く。ここでポートを開き、作ったルートをまとめて登録する。";
        }

        return DescribeLayerGoalCore(layer);
    }

    private static string DescribeLayerGoalCore(CodeLayer layer) => layer switch
    {
        CodeLayer.Configuration => "環境によって変わる値を、コードから切り離して置く。",
        CodeLayer.Model => "やり取りするデータの形を決める。ここが決まると、以降のコードが書きやすくなる。",
        CodeLayer.Utility => "どこからでも使う小さな処理を先に用意する。",
        CodeLayer.DataAccess => "SQL を実行する共通の入口を作る。画面から SQL を直接書かないようにするための土台。",
        CodeLayer.Repository => "テーブルごとの読み書きを 1 か所にまとめる。",
        CodeLayer.Service => "複数の部品を呼び分けて、業務としての 1 つの処理を組み立てる。",
        CodeLayer.UiSupport => "画面で共通に使う部品・見た目の設定を作る。",
        CodeLayer.UiForm => "ユーザーが触る画面を作る。ここまで作れば動きが目で見える。",
        CodeLayer.EntryPoint => "アプリの起動処理を書いて、最初に開く画面を決める。",
        CodeLayer.Test => "作った処理が期待どおり動くことを、自動で確認できるようにする。",
        _ => "残りのファイルを用意する。",
    };

    private static string DescribeDepth(TeachingDepth depth) => depth switch
    {
        TeachingDepth.Beginner => "ゼロベースの初心者向け（操作・用語・コードの読み方まで書く）",
        TeachingDepth.Standard => "一度作ったことがある人向け（操作は要点のみ）",
        _ => "骨格のみ（章と手順の一覧）",
    };

    private static int CategoryOrder(string category) => category switch
    {
        "VS操作" => 0,
        "言語文法" => 1,
        ".NET" => 2,
        "SQL" => 3,
        "設計" => 4,
        _ => 9,
    };
}
