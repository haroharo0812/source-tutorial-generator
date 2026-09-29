using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>
/// 読み込んだファイル群を「作り方を説明できる状態」まで解析する入口。
/// ここまでで、手順書生成側はファイル本文を読み直す必要がなくなる。
/// </summary>
public sealed class SolutionAnalyzer
{
    /// <summary>用語の検出に使う辞書（DB の m_glossary から渡す）。</summary>
    private readonly IReadOnlyList<GlossaryEntry> _glossary;

    public SolutionAnalyzer(IReadOnlyList<GlossaryEntry>? glossary = null)
    {
        _glossary = glossary ?? Array.Empty<GlossaryEntry>();
    }

    public AnalysisResult Analyze(ScanResult scan, string? projectName = null)
    {
        var analysis = new AnalysisResult
        {
            RootPath = scan.RootPath,
            ProjectName = string.IsNullOrWhiteSpace(projectName)
                ? new DirectoryInfo(scan.RootPath).Name
                : projectName!,
        };

        analysis.Logs.AddRange(scan.Logs);

        // 1) 1 ファイルずつ中身を読む
        foreach (var file in scan.Files)
        {
            analysis.Files.Add(file);
            ParseSingleFile(analysis, file);
        }

        // 2) 役割・層を決める（C# / JavaScript は解析結果を見る）
        // 先に「JavaScript のツリーかどうか」を決めておく。.css や package-lock.json の扱いが変わる
        analysis.Stack = DetectStackFromFiles(analysis);

        // 層の判定で「ASP.NET Core かどうか」を見たいが、.csproj の解析はこの後なので、
        // ここでは Razor ファイルの有無で先に判断する
        var hasAspNetFiles = analysis.Files.Any(f => f.Language == LanguageKind.Razor)
                             || analysis.Files.Any(f => FileClassifier.IsWebRootPath(f.RelativePath));

        foreach (var file in analysis.Files)
        {
            analysis.CSharpSyntax.TryGetValue(file.RelativePath, out var syntax);
            analysis.JsSyntax.TryGetValue(file.RelativePath, out var jsSyntax);
            file.IsIdeGenerated = FileClassifier.IsIdeGenerated(file.RelativePath, out var reason);
            file.IdeReason = reason;
            file.Role = FileClassifier.DetectRole(file.RelativePath, file.Language, syntax, file.IsIdeGenerated,
                jsSyntax, analysis.Stack);
            analysis.RazorSyntax.TryGetValue(file.RelativePath, out var razorSyntax);
            file.Layer = FileClassifier.DetectLayer(file.RelativePath, file.Role, syntax, jsSyntax, hasAspNetFiles);
            file.Summary ??= BuildSummary(file, syntax, jsSyntax, razorSyntax);
        }

        // 3) .sln / .csproj / package.json
        foreach (var file in analysis.Files)
        {
            switch (file.Role)
            {
                case FileRole.Solution when analysis.Solution is null:
                    analysis.Solution = ProjectFileParser.ParseSolution(file.RelativePath, file.Content);
                    break;
                case FileRole.ProjectFile:
                    analysis.Projects.Add(ProjectFileParser.ParseProject(file.RelativePath, file.Content));
                    break;
                case FileRole.PackageManifest:
                    analysis.Projects.Add(PackageJsonParser.Parse(file.RelativePath, file.Content));
                    break;
            }
        }

        DetectStack(analysis);
        DetectAspNet(analysis);
        AssignOwningProjects(analysis);
        MoveLeftoversIntoUiLayer(analysis);

        // 4) 依存関係と教える順番
        DependencyAnalyzer.AddTypeReferences(analysis, analysis.CSharpSyntax);
        DependencyAnalyzer.AddImportReferences(analysis, analysis.JsSyntax);
        DependencyAnalyzer.AddRazorReferences(analysis, analysis.RazorSyntax);
        DependencyAnalyzer.AddProjectReferences(analysis);
        DependencyAnalyzer.AssignTeachOrder(analysis);

        // 5) フォルダー一覧（作成順に並べる）
        foreach (var folder in analysis.Files
                     .Select(f => f.DirectoryPath)
                     .Where(d => d.Length > 0)
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(d => d.Count(c => c == '\\'))
                     .ThenBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            analysis.Folders.Add(folder);
        }

        // 6) 種別の推定と用語の抽出
        analysis.DetectedKind = DetectKind(analysis);
        DetectTerms(analysis);

        analysis.Log("INFO", "解析",
            $"{analysis.Files.Count} ファイル / プロジェクト {analysis.Projects.Count} 件 / 依存 {analysis.Dependencies.Count} 件 / 用語 {analysis.DetectedTerms.Count} 件");

        return analysis;
    }

    private static void ParseSingleFile(AnalysisResult analysis, SourceFileRecord file)
    {
        if (string.IsNullOrEmpty(file.Content))
        {
            return;
        }

        switch (file.Language)
        {
            case LanguageKind.CSharp:
            {
                var syntax = CSharpParser.Parse(file.Content);
                analysis.CSharpSyntax[file.RelativePath] = syntax;
                file.Elements.AddRange(syntax.Elements);
                break;
            }

            case LanguageKind.Sql:
            {
                var summary = SqlScriptParser.Parse(file.Content);
                file.Elements.AddRange(SqlScriptParser.ToElements(summary));
                break;
            }

            case LanguageKind.JavaScript:
            case LanguageKind.TypeScript:
            case LanguageKind.Jsx:
            case LanguageKind.Tsx:
            case LanguageKind.Vue:
            {
                var syntax = JavaScriptParser.Parse(file.Content, file.Language);
                analysis.JsSyntax[file.RelativePath] = syntax;
                file.Elements.AddRange(syntax.Elements);
                break;
            }

            case LanguageKind.Razor:
            {
                var syntax = RazorParser.Parse(file.Content);
                analysis.RazorSyntax[file.RelativePath] = syntax;
                file.Elements.AddRange(syntax.Elements);
                break;
            }
        }
    }

    /// <summary>ファイルの顔ぶれだけで、先に大まかなスタックを決める（役割判定で使う）。</summary>
    private static StackKind DetectStackFromFiles(AnalysisResult analysis)
    {
        var hasJs = HasJavaScriptSide(analysis);
        var hasDotNet = analysis.Files.Any(f => f.Language
            is LanguageKind.CSharp or LanguageKind.MsBuild or LanguageKind.Solution);

        return hasJs && hasDotNet
            ? StackKind.Mixed
            : hasJs ? StackKind.JavaScript : StackKind.DotNet;
    }

    /// <summary>
    /// 「JavaScript で作られた部分がある」と言えるか。
    /// 補助スクリプトが 1 本あるだけで Node.js の章を丸ごと足すと、かえって分かりにくくなるので、
    /// package.json があるか、JavaScript のファイルがある程度の数あるときだけ JavaScript 側として扱う。
    /// </summary>
    private static bool HasJavaScriptSide(AnalysisResult analysis)
    {
        if (analysis.Files.Any(f => string.Equals(f.FileName, "package.json", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var jsFiles = analysis.Files
            .Where(f => JavaScriptParser.IsJavaScriptFamily(f.Language) && !f.IsIdeGenerated)
            .ToList();

        // JSX / Vue が 1 つでもあれば画面を JavaScript で作っている
        if (jsFiles.Any(f => f.Language is LanguageKind.Jsx or LanguageKind.Tsx or LanguageKind.Vue))
        {
            return true;
        }

        return jsFiles.Count >= 3;
    }

    /// <summary>
    /// ソースツリー全体が .NET なのか JavaScript なのかを決める。
    /// 両方あるとき（C# のサーバー + React の画面など）は Mixed にして、手順書で両方を扱う。
    /// </summary>
    private static void DetectStack(AnalysisResult analysis)
    {
        var hasDotNet = analysis.Files.Any(f => f.Language == LanguageKind.CSharp)
                        || analysis.DotNetProjects.Any();
        var hasJs = analysis.JsProjects.Any() || HasJavaScriptSide(analysis);

        analysis.Stack = hasDotNet && hasJs
            ? StackKind.Mixed
            : hasJs ? StackKind.JavaScript : StackKind.DotNet;

        analysis.Framework = analysis.JsProjects.Select(p => p.Framework)
                                 .FirstOrDefault(f => f != WebFramework.None);

        if (analysis.Framework == WebFramework.None && hasJs)
        {
            // package.json が無くても、import から判断できる
            var specifiers = analysis.JsSyntax.Values
                .SelectMany(s => s.Imports)
                .Select(i => i.PackageName)
                .Where(p => p is not null)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            analysis.Framework = specifiers.Contains("react")
                ? WebFramework.React
                : specifiers.Contains("vue") ? WebFramework.Vue : WebFramework.Vanilla;
        }
    }

    /// <summary>
    /// ASP.NET Core の作り方を決める。
    /// 同じ「Web アプリ」でも、Razor Pages・MVC・Blazor・Web API で
    /// 作るフォルダーもファイルも実行の確かめ方も違うので、ここで見分けて手順書に渡す。
    /// </summary>
    internal static void DetectAspNet(AnalysisResult analysis)
    {
        var webProjects = analysis.Projects.Where(p => p.IsWebProject).ToList();
        var hasRazorFiles = analysis.Files.Any(f => f.Language == LanguageKind.Razor);
        if (webProjects.Count == 0 && !hasRazorFiles)
        {
            analysis.AspNet = AspNetStyle.None;
            return;
        }

        foreach (var project in webProjects)
        {
            project.AspNet = DetectAspNetStyle(analysis, project);
        }

        analysis.AspNet = webProjects.Count > 0
            ? webProjects.Select(p => p.AspNet).FirstOrDefault(s => s != AspNetStyle.None)
            : DetectAspNetStyle(analysis, null);

        if (analysis.AspNet == AspNetStyle.None)
        {
            analysis.AspNet = hasRazorFiles ? AspNetStyle.RazorPages : AspNetStyle.MinimalApi;
        }
    }

    /// <summary>1 つの Web プロジェクト（null ならツリー全体）の作り方を見分ける。</summary>
    private static AspNetStyle DetectAspNetStyle(AnalysisResult analysis, ProjectDescriptor? project)
    {
        var prefix = project is null
            ? string.Empty
            : Path.GetDirectoryName(project.ProjectFilePath) ?? string.Empty;

        bool InProject(SourceFileRecord file) =>
            prefix.Length == 0
            || file.RelativePath.StartsWith(prefix + "\\", StringComparison.OrdinalIgnoreCase);

        var files = analysis.Files.Where(InProject).ToList();

        // .razor があれば Blazor。.cshtml の Pages フォルダーなら Razor Pages。
        if (files.Any(f => f.Extension.Equals(".razor", StringComparison.OrdinalIgnoreCase)))
        {
            return AspNetStyle.Blazor;
        }

        var razorPages = files.Where(f => f.Extension.Equals(".cshtml", StringComparison.OrdinalIgnoreCase)).ToList();
        var hasControllers = files.Any(f => f.Role == FileRole.MvcController);

        if (razorPages.Count > 0)
        {
            // Views フォルダー + コントローラー なら MVC、Pages フォルダーなら Razor Pages
            var underViews = razorPages.Count(f =>
                f.RelativePath.Contains("\\Views\\", StringComparison.OrdinalIgnoreCase));
            var underPages = razorPages.Count(f =>
                f.RelativePath.Contains("\\Pages\\", StringComparison.OrdinalIgnoreCase));

            if (hasControllers && underViews >= underPages)
            {
                return AspNetStyle.Mvc;
            }

            return AspNetStyle.RazorPages;
        }

        if (hasControllers)
        {
            return AspNetStyle.WebApi;
        }

        return project is null ? AspNetStyle.None : AspNetStyle.MinimalApi;
    }

    /// <summary>
    /// 画面のプロジェクトで最後まで層が決まらなかったソースは、画面の土台として教える。
    /// Windows フォームはプロジェクト内の残り全部、ASP.NET Core（Razor Pages / MVC）は Pages 配下の残りが対象。
    /// 画面の近くに置かれた補助クラス（画面に出す文章・自動操作の台本・行の表示属性など）は画面と一緒に作る方が分かりやすい。
    /// </summary>
    internal static void MoveLeftoversIntoUiLayer(AnalysisResult analysis)
    {
        // partial で分けたファイル（MainForm.Actions.cs など）は、本体（MainForm.cs）と同じ章で教える。
        // 分割ファイル側には「: Form」が書かれていないので、単独で見ると画面だと分からない
        foreach (var file in analysis.Files.Where(f => f.Role == FileRole.Source))
        {
            var baseName = Path.GetFileNameWithoutExtension(file.FileName);
            var dot = baseName.IndexOf('.');
            if (dot <= 0)
            {
                continue;
            }

            var typeName = baseName[..dot];
            var primary = analysis.Files.FirstOrDefault(f =>
                !ReferenceEquals(f, file)
                && string.Equals(f.FileName, typeName + ".cs", StringComparison.OrdinalIgnoreCase)
                && string.Equals(f.OwningProject, file.OwningProject, StringComparison.OrdinalIgnoreCase)
                && analysis.CSharpSyntax.TryGetValue(f.RelativePath, out var s)
                && s.DeclaredTypeNames.Contains(typeName));
            if (primary is not null && primary.Role is not (FileRole.Test or FileRole.BuildGenerated))
            {
                file.Layer = primary.Layer;
            }
        }

        HashSet<string> ProjectsHaving(Func<FileRole, bool> predicate) => analysis.Files
            .Where(f => f.OwningProject is not null && predicate(f.Role))
            .Select(f => f.OwningProject!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var formProjects = ProjectsHaving(r => r is FileRole.WinFormsForm or FileRole.UserControl);
        var webProjects = ProjectsHaving(r => r is FileRole.RazorPage or FileRole.RazorPageModel or FileRole.MvcController);

        foreach (var file in analysis.Files)
        {
            if (file.Layer != CodeLayer.Other || file.Role != FileRole.Source || file.OwningProject is null)
            {
                continue;
            }

            // Web 版は Pages 配下だけ（プロジェクト直下などの残りは画面と関係ないことがある）
            var isUnderPages = ("\\" + file.RelativePath).Contains("\\Pages\\", StringComparison.OrdinalIgnoreCase);
            if (formProjects.Contains(file.OwningProject)
                || (webProjects.Contains(file.OwningProject) && isUnderPages))
            {
                file.Layer = CodeLayer.UiSupport;
            }
        }
    }

    /// <summary>各ファイルが、どの .csproj のフォルダー配下にあるかを求める。</summary>
    internal static void AssignOwningProjects(AnalysisResult analysis)
    {
        var projectDirectories = analysis.Files
            .Where(f => f.Role is FileRole.ProjectFile or FileRole.PackageManifest)
            .Select(f => (
                Directory: f.DirectoryPath,
                Name: f.Role == FileRole.PackageManifest
                    ? NameOfPackage(analysis, f)
                    : Path.GetFileNameWithoutExtension(f.FileName)))
            .OrderByDescending(p => p.Directory.Length)
            .ToList();

        foreach (var file in analysis.Files)
        {
            foreach (var (directory, name) in projectDirectories)
            {
                if (directory.Length == 0
                    || file.RelativePath.StartsWith(directory + "\\", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(file.DirectoryPath, directory, StringComparison.OrdinalIgnoreCase))
                {
                    file.OwningProject = name;
                    break;
                }
            }
        }
    }

    /// <summary>package.json のプロジェクト名（無ければフォルダー名）。</summary>
    private static string NameOfPackage(AnalysisResult analysis, SourceFileRecord file)
    {
        var project = analysis.Projects.FirstOrDefault(p =>
            string.Equals(p.ProjectFilePath, file.RelativePath, StringComparison.OrdinalIgnoreCase));
        if (project is not null && !string.IsNullOrWhiteSpace(project.Name))
        {
            return project.Name;
        }

        var directory = file.DirectoryPath;
        return directory.Length == 0 ? analysis.ProjectName : directory[(directory.LastIndexOf('\\') + 1)..];
    }

    private static string DetectKind(AnalysisResult analysis)
    {
        if (analysis.Stack is StackKind.JavaScript or StackKind.Mixed)
        {
            return DescribeJsKind(analysis);
        }

        if (analysis.Projects.Count == 0)
        {
            return analysis.Files.Any(f => f.Language == LanguageKind.CSharp) ? "C# ソース（プロジェクトファイルなし）" : "不明";
        }

        var kinds = new List<string>();
        if (analysis.IsAspNet)
        {
            kinds.Add(DescribeAspNetStyle(analysis.AspNet));
        }

        if (analysis.Projects.Any(p => p.UseWindowsForms))
        {
            kinds.Add("Windows フォーム アプリ");
        }

        if (analysis.Projects.Any(p => p.UseWpf))
        {
            kinds.Add("WPF アプリ");
        }

        if (analysis.Projects.Any(p => string.Equals(p.OutputType, "Exe", StringComparison.OrdinalIgnoreCase)
                                       && !p.UseWindowsForms && !p.UseWpf && !p.IsWebProject))
        {
            kinds.Add("コンソール アプリ");
        }

        if (analysis.Projects.Any(p => !p.IsWebProject
                                       && (p.OutputType is null
                                           || string.Equals(p.OutputType, "Library", StringComparison.OrdinalIgnoreCase))))
        {
            kinds.Add("クラス ライブラリ");
        }

        if (analysis.Projects.Any(p => p.IsTestProject))
        {
            kinds.Add("テスト プロジェクト");
        }

        if (analysis.Files.Any(f => f.Role == FileRole.SqlScript))
        {
            kinds.Add("SQL Server 利用");
        }

        return kinds.Count == 0 ? "不明" : string.Join(" + ", kinds.Distinct());
    }

    /// <summary>ASP.NET Core の作り方の日本語名。</summary>
    public static string DescribeAspNetStyle(AspNetStyle style) => style switch
    {
        AspNetStyle.RazorPages => "ASP.NET Core Web アプリ（Razor Pages）",
        AspNetStyle.Mvc => "ASP.NET Core Web アプリ（MVC）",
        AspNetStyle.Blazor => "Blazor アプリ",
        AspNetStyle.WebApi => "ASP.NET Core Web API",
        AspNetStyle.MinimalApi => "ASP.NET Core（最小 API）",
        _ => "ASP.NET Core",
    };

    /// <summary>JavaScript 側の種別（React SPA、Node.js サーバー、…）。</summary>
    private static string DescribeJsKind(AnalysisResult analysis)
    {
        var kinds = new List<string>();

        switch (analysis.Framework)
        {
            case WebFramework.React:
                kinds.Add("React のブラウザーアプリ");
                break;
            case WebFramework.Vue:
                kinds.Add("Vue のブラウザーアプリ");
                break;
            case WebFramework.Vanilla:
                if (analysis.Files.Any(f => f.Role == FileRole.WebPage))
                {
                    kinds.Add("素の JavaScript のブラウザーアプリ");
                }

                break;
        }

        if (analysis.JsProjects.Any(p => p.BuildTool == "vite"))
        {
            kinds.Add("Vite");
        }

        if (analysis.JsProjects.Any(p => p.IsServer)
            || analysis.Files.Any(f => f.Role == FileRole.ServerRoute))
        {
            kinds.Add("Node.js サーバー");
        }

        if (analysis.JsSyntax.Keys.Any(k => k.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                                            || k.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase)))
        {
            kinds.Add("TypeScript");
        }

        if (analysis.Files.Any(f => f.Role == FileRole.SqlScript))
        {
            kinds.Add("SQL Server 利用");
        }

        if (analysis.Stack == StackKind.Mixed)
        {
            kinds.Add("C# も含む");
        }

        if (analysis.Files.Any(f => f.Role == FileRole.Test))
        {
            kinds.Add("テストあり");
        }

        return kinds.Count == 0 ? "JavaScript のプロジェクト" : string.Join(" + ", kinds.Distinct());
    }

    private void DetectTerms(AnalysisResult analysis)
    {
        if (_glossary.Count == 0)
        {
            return;
        }

        var codeText = string.Join("\n", analysis.Files
            .Where(f => f.Language is LanguageKind.CSharp or LanguageKind.Razor
                || JavaScriptParser.IsJavaScriptFamily(f.Language))
            .Select(f => analysis.CSharpSyntax.TryGetValue(f.RelativePath, out var s)
                ? s.MaskedText
                : analysis.JsSyntax.TryGetValue(f.RelativePath, out var js)
                    ? js.MaskedText
                    : analysis.RazorSyntax.TryGetValue(f.RelativePath, out var razor)
                        ? razor.MaskedText
                        : f.Content));
        var sqlText = string.Join("\n", analysis.Files
            .Where(f => f.Language == LanguageKind.Sql)
            .Select(f => f.Content));

        foreach (var term in _glossary)
        {
            if (!IsTermForStack(term, analysis.Stack, analysis.IsAspNet))
            {
                continue;
            }

            var token = term.DetectToken;
            if (string.IsNullOrWhiteSpace(token))
            {
                // 目印のない用語（ソリューション・ビルドなど）は常に採用する
                analysis.DetectedTerms.Add(term);
                continue;
            }

            var found = term.Category == "SQL"
                ? sqlText.Contains(token, StringComparison.OrdinalIgnoreCase)
                  || codeText.Contains(token, StringComparison.Ordinal)
                : codeText.Contains(token, StringComparison.Ordinal);

            if (found)
            {
                analysis.DetectedTerms.Add(term);
            }
        }
    }

    /// <summary>
    /// その用語を、このソースツリーの用語集に載せるか。
    /// Visual Studio の用語を JavaScript の手順書に出しても意味が無いので、分野で振り分ける。
    /// </summary>
    private static bool IsTermForStack(GlossaryEntry term, StackKind stack, bool isAspNet = false) => term.Category switch
    {
        "JS操作" or "React/Vue" or "ブラウザー" => stack is StackKind.JavaScript or StackKind.Mixed,
        "VS操作" => stack is StackKind.DotNet or StackKind.Mixed,
        // ASP.NET の用語は、Web アプリのときだけ載せる（WinForms の手順書に出しても意味が無い）
        "ASP.NET" => isAspNet,
        _ => true,
    };

    /// <summary>ファイル一覧に出す 1 行の要約。</summary>
    internal static string BuildSummary(SourceFileRecord file, CSharpSyntaxSummary? syntax,
        JsSyntaxSummary? jsSyntax = null, RazorSyntaxSummary? razorSyntax = null)
    {
        if (razorSyntax is not null)
        {
            return BuildRazorSummary(file, razorSyntax);
        }

        if (jsSyntax is not null)
        {
            return BuildJsSummary(file, jsSyntax);
        }

        if (syntax is not null)
        {
            var types = syntax.TypeDeclarations.ToList();
            if (types.Count > 0)
            {
                var names = string.Join("、", types.Take(3).Select(t => $"{DescribeKind(t.Kind)} {t.Name}"));
                var suffix = types.Count > 3 ? $" ほか {types.Count - 3} 件" : string.Empty;
                var doc = types[0].DocComment;
                return string.IsNullOrWhiteSpace(doc) ? names + suffix : $"{names}{suffix} — {doc}";
            }

            if (syntax.HasEntryPoint)
            {
                return "アプリの起動処理（最上位ステートメント）";
            }
        }

        if (file.Language == LanguageKind.Sql && file.Elements.Count > 0)
        {
            return $"テーブル {file.Elements.Count} 件を作る SQL スクリプト";
        }

        return FileClassifier.DescribeRole(file.Role);
    }

    /// <summary>Razor のファイル 1 行の要約。</summary>
    private static string BuildRazorSummary(SourceFileRecord file, RazorSyntaxSummary syntax)
    {
        var parts = new List<string>();

        if (file.Role == FileRole.RazorLayout)
        {
            parts.Add(file.FileName switch
            {
                "_Layout.cshtml" => "全ページ共通の枠（ヘッダー・メニュー・読み込む CSS / JS）",
                "_ViewImports.cshtml" => "全ページ共通の @using とタグヘルパーの登録",
                "_ViewStart.cshtml" => "全ページに適用するレイアウトの指定",
                "_Imports.razor" => "全コンポーネント共通の @using",
                _ => "画面の土台（直接 URL では開かない）",
            });
        }
        else if (syntax.IsPage)
        {
            parts.Add(syntax.PageRoute is null ? "Razor ページ（URL はファイルの場所で決まる）" : $"Razor ページ（@page \"{syntax.PageRoute}\"）");
        }
        else
        {
            parts.Add("Razor の部品（部分ビュー・コンポーネント）");
        }

        if (!string.IsNullOrWhiteSpace(syntax.ModelType))
        {
            parts.Add($"モデル {syntax.ModelType}");
        }

        if (syntax.Injects.Count > 0)
        {
            parts.Add($"@inject {syntax.Injects.Count} 件");
        }

        if (syntax.Sections.Count > 0)
        {
            parts.Add($"セクション {string.Join("、", syntax.Sections)}");
        }

        if (syntax.TagHelpers.Count > 0)
        {
            parts.Add($"タグヘルパー {syntax.TagHelpers.Count} 種");
        }

        return string.Join(" — ", parts);
    }

    /// <summary>JavaScript のファイル 1 行の要約。</summary>
    private static string BuildJsSummary(SourceFileRecord file, JsSyntaxSummary syntax)
    {
        if (syntax.Routes.Count > 0)
        {
            var routes = string.Join("、", syntax.Routes.Take(3).Select(r => r.ToString()));
            var more = syntax.Routes.Count > 3 ? $" ほか {syntax.Routes.Count - 3} 件" : string.Empty;
            return $"API のルート {syntax.Routes.Count} 件（{routes}{more}）";
        }

        if (syntax.IsVueSfc)
        {
            var blocks = string.Join(" / ", syntax.VueBlocks);
            return $"Vue の単一ファイルコンポーネント（{blocks}）";
        }

        if (syntax.Components.Count > 0)
        {
            var names = string.Join("、", syntax.Components.Take(3));
            var more = syntax.Components.Count > 3 ? $" ほか {syntax.Components.Count - 3} 件" : string.Empty;
            var hooks = syntax.UsedHooks.Count > 0 ? $" — {string.Join("、", syntax.UsedHooks.Take(3))} を使用" : string.Empty;
            return $"画面部品 {names}{more}{hooks}";
        }

        var declarations = syntax.Elements
            .Where(e => e.Kind is CodeElementKind.Function or CodeElementKind.Class or CodeElementKind.Hook)
            .ToList();
        if (declarations.Count > 0)
        {
            var names = string.Join("、", declarations.Take(3).Select(e => $"{DescribeKind(e.Kind)} {e.Name}"));
            var more = declarations.Count > 3 ? $" ほか {declarations.Count - 3} 件" : string.Empty;
            return names + more;
        }

        if (syntax.Imports.Count > 0)
        {
            return $"{syntax.Imports.Count} 件の import をまとめたモジュール";
        }

        return FileClassifier.DescribeRole(file.Role);
    }

    public static string DescribeKind(CodeElementKind kind) => kind switch
    {
        CodeElementKind.Namespace => "名前空間",
        CodeElementKind.Class => "クラス",
        CodeElementKind.Record => "レコード",
        CodeElementKind.Struct => "構造体",
        CodeElementKind.Interface => "インターフェイス",
        CodeElementKind.Enum => "列挙型",
        CodeElementKind.Delegate => "デリゲート",
        CodeElementKind.Constructor => "コンストラクター",
        CodeElementKind.Method => "メソッド",
        CodeElementKind.Property => "プロパティ",
        CodeElementKind.Field => "フィールド",
        CodeElementKind.Event => "イベント",
        CodeElementKind.EnumMember => "列挙子",
        CodeElementKind.SqlTable => "テーブル",
        CodeElementKind.SqlColumn => "列",
        CodeElementKind.Function => "関数",
        CodeElementKind.Variable => "変数",
        CodeElementKind.UiComponent => "画面部品",
        CodeElementKind.Hook => "カスタムフック",
        CodeElementKind.VueBlock => "ブロック",
        CodeElementKind.Import => "読み込み",
        CodeElementKind.Export => "公開",
        _ => kind.ToString(),
    };
}
