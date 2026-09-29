using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>
/// ファイル 1 件の「言語・役割・IDE が自動生成したものか・どの層か」を判定する。
/// 手順書は判定結果を見て、手で書く手順か、自動生成されるので触らない旨の注記かを切り替える。
/// </summary>
public static class FileClassifier
{
    /// <summary>ビルドやデザイナーが自動生成するファイル名の目印。</summary>
    private static readonly (string Suffix, string Reason)[] GeneratedSuffixes =
    [
        (".Designer.cs", "フォームデザイナー／リソースデザイナーが自動生成する部分。画面に部品を置く操作に合わせて書き換えられる。"),
        (".g.cs", "ビルド時にコードジェネレーターが生成する。手で編集しても次のビルドで消える。"),
        (".g.i.cs", "ビルド時に生成される中間ファイル。"),
        (".generated.cs", "自動生成されたコード。"),
        (".AssemblyInfo.cs", "ビルド時に obj フォルダーへ生成されるアセンブリ情報。バージョンなどは .csproj に書く。"),
        (".AssemblyAttributes.cs", "ビルド時に obj フォルダーへ生成されるアセンブリ属性。"),
        (".GlobalUsings.g.cs", "ImplicitUsings を有効にしたときに生成される共通 using。.csproj の設定で内容が決まる。"),
    ];

    private static readonly string[] BuildDirectories = ["obj", "bin", "TestResults", ".vs"];

    /// <summary>ツールが入れるフォルダー（中身は手で書かない）。</summary>
    private static readonly (string Path, string Reason)[] ToolManagedPaths =
    [
        ("wwwroot\\lib",
            "ライブラリ マネージャー（LibMan）や ASP.NET Core のテンプレートが入れる外部ライブラリ（Bootstrap・jQuery など）。"
            + "libman.json に書いた内容から復元されるので、手で書き換えない。"),
    ];

    /// <summary>npm / バンドラーが作るフォルダー。中身は手で作らない。</summary>
    private static readonly (string Name, string Reason)[] NodeGeneratedDirectories =
    [
        ("node_modules", "npm install で作られるフォルダー。package.json に書いた依存パッケージの実体が入る。ソース管理にも入れない。"),
        ("dist", "npm run build が作る配布物。手で書かず、ビルドのたびに作り直す。"),
        (".vite", "Vite が作るキャッシュ。消しても次の起動で作り直される。"),
        (".next", "Next.js のビルド出力。"),
        ("coverage", "テストのカバレッジ計測が作る出力。"),
    ];

    /// <summary>npm が管理するファイル。手で書き換えない。</summary>
    private static readonly (string Name, string Reason)[] NodeGeneratedFiles =
    [
        ("package-lock.json", "npm install が作る「実際に入れた版の記録」。手で書かず、npm のコマンドで更新する。ソース管理には入れる。"),
        ("yarn.lock", "yarn が作る依存の記録。手では書き換えない。"),
        ("pnpm-lock.yaml", "pnpm が作る依存の記録。手では書き換えない。"),
    ];

    public static LanguageKind DetectLanguage(string extension) => extension.ToLowerInvariant() switch
    {
        ".cs" => LanguageKind.CSharp,
        ".sql" => LanguageKind.Sql,
        ".json" => LanguageKind.Json,
        ".csproj" or ".vbproj" or ".props" or ".targets" => LanguageKind.MsBuild,
        ".sln" => LanguageKind.Solution,
        ".resx" => LanguageKind.Resx,
        ".xml" or ".config" or ".settings" => LanguageKind.Xml,
        ".md" => LanguageKind.Markdown,
        ".txt" => LanguageKind.Text,
        ".ps1" => LanguageKind.PowerShell,
        ".bat" or ".cmd" => LanguageKind.Batch,
        ".html" => LanguageKind.Html,
        ".cshtml" or ".razor" => LanguageKind.Razor,
        ".css" or ".scss" or ".sass" or ".less" => LanguageKind.Css,
        ".js" or ".mjs" or ".cjs" => LanguageKind.JavaScript,
        ".ts" or ".mts" or ".cts" => LanguageKind.TypeScript,
        ".jsx" => LanguageKind.Jsx,
        ".tsx" => LanguageKind.Tsx,
        ".vue" => LanguageKind.Vue,
        _ => LanguageKind.Unknown,
    };

    /// <summary>markdown のコードフェンスに書く言語名。</summary>
    public static string ToFenceLanguage(LanguageKind language) => language switch
    {
        LanguageKind.CSharp => "csharp",
        LanguageKind.Sql => "sql",
        LanguageKind.Json => "json",
        LanguageKind.MsBuild or LanguageKind.Resx or LanguageKind.Xml => "xml",
        LanguageKind.Markdown => "markdown",
        LanguageKind.PowerShell => "powershell",
        LanguageKind.Batch => "bat",
        LanguageKind.Html => "html",
        LanguageKind.Razor => "cshtml",
        LanguageKind.Css => "css",
        LanguageKind.JavaScript => "javascript",
        LanguageKind.TypeScript => "typescript",
        LanguageKind.Jsx => "jsx",
        LanguageKind.Tsx => "tsx",
        LanguageKind.Vue => "vue",
        LanguageKind.Solution => "text",
        _ => "text",
    };

    /// <summary>言語の日本語名（画面と手順書の表示用）。</summary>
    public static string DescribeLanguage(LanguageKind language) => language switch
    {
        LanguageKind.CSharp => "C#",
        LanguageKind.Sql => "SQL",
        LanguageKind.Json => "JSON",
        LanguageKind.MsBuild => "プロジェクトファイル",
        LanguageKind.Solution => "ソリューション",
        LanguageKind.Resx => "リソース",
        LanguageKind.Xml => "XML",
        LanguageKind.Markdown => "Markdown",
        LanguageKind.Text => "テキスト",
        LanguageKind.PowerShell => "PowerShell",
        LanguageKind.Batch => "バッチ",
        LanguageKind.Html => "HTML",
        LanguageKind.Razor => "Razor（HTML + C#）",
        LanguageKind.Css => "CSS",
        LanguageKind.JavaScript => "JavaScript",
        LanguageKind.TypeScript => "TypeScript",
        LanguageKind.Jsx => "JavaScript（JSX）",
        LanguageKind.Tsx => "TypeScript（JSX）",
        LanguageKind.Vue => "Vue（単一ファイルコンポーネント）",
        _ => "不明",
    };

    /// <summary>IDE / ビルドが自動生成するファイルかどうか。</summary>
    public static bool IsIdeGenerated(string relativePath, out string? reason)
    {
        reason = null;
        var fileName = Path.GetFileName(relativePath);
        var segments = relativePath.Split('\\', StringSplitOptions.RemoveEmptyEntries);

        foreach (var directory in BuildDirectories)
        {
            if (segments.SkipLast(1).Any(s => string.Equals(s, directory, StringComparison.OrdinalIgnoreCase)))
            {
                reason = $"{directory} フォルダーの中身はビルドが作る生成物。ソース管理にも入れないし、手で作る必要もない。";
                return true;
            }
        }

        foreach (var (directory, directoryReason) in NodeGeneratedDirectories)
        {
            if (segments.SkipLast(1).Any(s => string.Equals(s, directory, StringComparison.OrdinalIgnoreCase)))
            {
                reason = directoryReason;
                return true;
            }
        }

        foreach (var (name, fileReason) in NodeGeneratedFiles)
        {
            if (string.Equals(fileName, name, StringComparison.OrdinalIgnoreCase))
            {
                reason = fileReason;
                return true;
            }
        }

        if (IsDataProtectionKey(relativePath))
        {
            reason = "ASP.NET Core のデータ保護（Cookie などの暗号化）が、実行時に自動で作る鍵ファイル。"
                     + "環境ごとに異なる内容になるので、手で作らずソース管理にも入れない。";
            return true;
        }

        foreach (var (path, pathReason) in ToolManagedPaths)
        {
            if (relativePath.Contains("\\" + path + "\\", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith(path + "\\", StringComparison.OrdinalIgnoreCase))
            {
                reason = pathReason;
                return true;
            }
        }

        foreach (var (suffix, suffixReason) in GeneratedSuffixes)
        {
            if (fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                reason = suffixReason;
                return true;
            }
        }

        if (string.Equals(fileName, "AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase))
        {
            reason = "SDK 形式のプロジェクトでは、この内容はビルド時に自動生成される。";
            return true;
        }

        var extension = Path.GetExtension(relativePath);
        if (string.Equals(extension, ".sln", StringComparison.OrdinalIgnoreCase))
        {
            reason = "ソリューションを作成したときに Visual Studio が生成する。以後もプロジェクト追加の操作で自動更新されるので、手で書くファイルではない。";
            return true;
        }

        if (string.Equals(extension, ".csproj", StringComparison.OrdinalIgnoreCase))
        {
            reason = "プロジェクト作成時に生成される。NuGet の追加や参照の追加といった操作でも自動更新されるが、設定の確認と微調整のために中身を読めるようにしておく。";
            return true;
        }

        if (string.Equals(extension, ".resx", StringComparison.OrdinalIgnoreCase))
        {
            reason = "フォームやリソースを追加したときに Visual Studio が一緒に作るファイル。デザイナー経由で編集する。";
            return true;
        }

        return false;
    }

    /// <summary>役割を判定する。C# の場合は解析結果（継承元や Main の有無）も見る。</summary>
    public static FileRole DetectRole(string relativePath, LanguageKind language, CSharpSyntaxSummary? syntax,
        bool isIdeGenerated, JsSyntaxSummary? jsSyntax = null, StackKind stack = StackKind.DotNet)
    {
        var fileName = Path.GetFileName(relativePath);
        var extension = Path.GetExtension(relativePath).ToLowerInvariant();
        var isJsTree = stack is StackKind.JavaScript or StackKind.Mixed;

        // ASP.NET Core（Razor・wwwroot・コントローラー）は JavaScript 判定より先に決める。
        // wwwroot\js\site.js を「JavaScript モジュール」と見てしまうと、npm の章が付いてしまうため。
        if (isIdeGenerated && (IsWebRootPath(relativePath) || IsDataProtectionKey(relativePath)))
        {
            return FileRole.BuildGenerated;
        }

        if (IsWebRootPath(relativePath) && stack != StackKind.JavaScript)
        {
            return FileRole.StaticWebAsset;
        }

        if (language == LanguageKind.Razor)
        {
            return IsRazorSupportFile(relativePath, fileName) ? FileRole.RazorLayout : FileRole.RazorPage;
        }

        if (IsPageModelFileName(fileName))
        {
            return FileRole.RazorPageModel;
        }

        if (language == LanguageKind.CSharp && LooksLikeController(relativePath, fileName, syntax))
        {
            return FileRole.MvcController;
        }

        // JavaScript 系は独自の判定（package.json・設定・画面部品・サーバールート）
        if (JavaScriptParser.IsJavaScriptFamily(language)
            || string.Equals(fileName, "package.json", StringComparison.OrdinalIgnoreCase)
            || IsLockFile(fileName)
            || IsNodeConfigFile(fileName)
            || (isJsTree && language == LanguageKind.Css)
            || (language == LanguageKind.Html && LooksLikeWebRoot(relativePath, fileName)))
        {
            return DetectJsRole(relativePath, fileName, language, jsSyntax, isIdeGenerated);
        }

        switch (extension)
        {
            case ".sln":
                return FileRole.Solution;
            case ".csproj":
                return FileRole.ProjectFile;
            case ".sql":
                return FileRole.SqlScript;
            case ".resx":
                return FileRole.Resource;
            case ".json":
            case ".config":
            case ".settings":
                return FileRole.Config;
            case ".ps1":
            case ".bat":
            case ".cmd":
                return FileRole.Script;
            case ".md":
            case ".txt":
                return FileRole.Document;
            case ".css":
            case ".js":
            case ".ts":
            case ".html":
            case ".cshtml":
            case ".razor":
                return FileRole.Asset;
        }

        if (language != LanguageKind.CSharp)
        {
            return FileRole.Unknown;
        }

        if (fileName.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
        {
            return FileRole.Designer;
        }

        if (isIdeGenerated)
        {
            return FileRole.BuildGenerated;
        }

        if (syntax is not null)
        {
            if (LooksLikeTest(relativePath, syntax))
            {
                return FileRole.Test;
            }

            if (syntax.HasEntryPoint)
            {
                return FileRole.EntryPoint;
            }

            var baseTypes = syntax.TypeDeclarations
                .SelectMany(t => t.BaseTypeList)
                .Select(CSharpParser.StripGenerics)
                .ToList();

            if (baseTypes.Any(b => b is "Form" or "MainForm" || b.EndsWith("Form", StringComparison.Ordinal)))
            {
                return FileRole.WinFormsForm;
            }

            if (baseTypes.Any(b => b is "UserControl" or "ContainerControl" or "Control" or "Panel"))
            {
                return FileRole.UserControl;
            }
        }

        if (string.Equals(fileName, "Program.cs", StringComparison.OrdinalIgnoreCase))
        {
            return FileRole.EntryPoint;
        }

        return FileRole.Source;
    }

    /// <summary>
    /// ASP.NET Core のデータ保護が実行時に作る鍵（keys\key-&lt;GUID&gt;.xml）か。
    /// 中身は環境ごとに違う暗号鍵で、手順として書き写すものではない。
    /// </summary>
    internal static bool IsDataProtectionKey(string relativePath)
    {
        var fileName = Path.GetFileName(relativePath);
        return fileName.StartsWith("key-", StringComparison.OrdinalIgnoreCase)
               && fileName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
               && (relativePath.Contains("\\keys\\", StringComparison.OrdinalIgnoreCase)
                   || relativePath.StartsWith("keys\\", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>wwwroot（ASP.NET Core がそのままブラウザーへ配るフォルダー）の中か。</summary>
    internal static bool IsWebRootPath(string relativePath) =>
        relativePath.StartsWith("wwwroot\\", StringComparison.OrdinalIgnoreCase)
        || relativePath.Contains("\\wwwroot\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Foo.cshtml.cs / Foo.razor.cs（画面の処理を書く相方）か。</summary>
    internal static bool IsPageModelFileName(string fileName) =>
        fileName.EndsWith(".cshtml.cs", StringComparison.OrdinalIgnoreCase)
        || fileName.EndsWith(".razor.cs", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// _Layout.cshtml / _ViewImports.cshtml / Shared 配下など、直接開かない「土台」の Razor ファイルか。
    /// Razor では「_ で始まるファイルは、それ自体を URL で開かない」という約束になっている。
    /// </summary>
    internal static bool IsRazorSupportFile(string relativePath, string fileName) =>
        fileName.StartsWith("_", StringComparison.Ordinal)
        || relativePath.Contains("\\Shared\\", StringComparison.OrdinalIgnoreCase)
        || relativePath.StartsWith("Shared\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>MVC / Web API のコントローラーか。</summary>
    internal static bool LooksLikeController(string relativePath, string fileName, CSharpSyntaxSummary? syntax)
    {
        var baseTypes = syntax?.TypeDeclarations
            .SelectMany(t => t.BaseTypeList)
            .Select(CSharpParser.StripGenerics)
            .ToList() ?? new List<string>();
        if (baseTypes.Any(b => b is "Controller" or "ControllerBase"))
        {
            return true;
        }

        return fileName.EndsWith("Controller.cs", StringComparison.OrdinalIgnoreCase)
               && (relativePath.Contains("\\Controllers\\", StringComparison.OrdinalIgnoreCase)
                   || relativePath.StartsWith("Controllers\\", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>npm が管理する依存の記録ファイルか。</summary>
    internal static bool IsLockFile(string fileName) =>
        string.Equals(fileName, "package-lock.json", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "yarn.lock", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "pnpm-lock.yaml", StringComparison.OrdinalIgnoreCase);

    /// <summary>vite.config.js / tsconfig.json など、npm プロジェクトの設定ファイルか。</summary>
    internal static bool IsNodeConfigFile(string fileName)
    {
        var lower = fileName.ToLowerInvariant();
        return lower is "tsconfig.json" or "jsconfig.json" or ".eslintrc.json" or ".babelrc" or ".npmrc"
                   or "eslint.config.js" or "eslint.config.mjs" or "prettier.config.js" or ".prettierrc"
            || lower.StartsWith("vite.config.", StringComparison.Ordinal)
            || lower.StartsWith("vitest.config.", StringComparison.Ordinal)
            || lower.StartsWith("webpack.config.", StringComparison.Ordinal)
            || lower.StartsWith("jest.config.", StringComparison.Ordinal)
            || lower.StartsWith("rollup.config.", StringComparison.Ordinal)
            || lower.StartsWith("tailwind.config.", StringComparison.Ordinal)
            || lower.StartsWith("postcss.config.", StringComparison.Ordinal);
    }

    /// <summary>ブラウザーが最初に読む index.html かどうか。</summary>
    private static bool LooksLikeWebRoot(string relativePath, string fileName) =>
        string.Equals(fileName, "index.html", StringComparison.OrdinalIgnoreCase)
        && !relativePath.Contains("\\dist\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>JavaScript / TypeScript / Vue のファイルの役割。</summary>
    private static FileRole DetectJsRole(string relativePath, string fileName, LanguageKind language,
        JsSyntaxSummary? syntax, bool isIdeGenerated)
    {
        if (string.Equals(fileName, "package.json", StringComparison.OrdinalIgnoreCase))
        {
            return FileRole.PackageManifest;
        }

        if (IsLockFile(fileName))
        {
            return FileRole.LockFile;
        }

        if (IsNodeConfigFile(fileName))
        {
            return FileRole.BuildConfig;
        }

        if (language == LanguageKind.Html)
        {
            return FileRole.WebPage;
        }

        if (language == LanguageKind.Css)
        {
            return FileRole.StyleSheet;
        }

        if (isIdeGenerated)
        {
            return FileRole.BuildGenerated;
        }

        if (LooksLikeJsTest(relativePath, fileName, syntax))
        {
            return FileRole.Test;
        }

        // 起動ファイル（画面側の main.jsx / サーバー側の index.js・server.js）
        var withoutExtension = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
        if (withoutExtension is "main" or "index" or "server" or "app")
        {
            var directory = "\\" + relativePath.ToLowerInvariant();
            var isEntryFolder = directory.Contains("\\src\\", StringComparison.Ordinal)
                                || !relativePath.Contains('\\');
            if (withoutExtension is "main" or "server" || (isEntryFolder && withoutExtension == "index"))
            {
                // src/index.js が「フォルダーの入口（再輸出）」だけの場合は起動ファイルにしない
                if (syntax is null || syntax.Exports.Count == 0 || withoutExtension != "index")
                {
                    return FileRole.EntryPoint;
                }
            }
        }

        if (syntax?.Routes.Count > 0)
        {
            return FileRole.ServerRoute;
        }

        if (language is LanguageKind.Vue)
        {
            return IsViewPath(relativePath) ? FileRole.WebView : FileRole.Component;
        }

        if (syntax?.Components.Count > 0 || syntax?.HasJsx == true || language is LanguageKind.Jsx or LanguageKind.Tsx)
        {
            return IsViewPath(relativePath) ? FileRole.WebView : FileRole.Component;
        }

        return FileRole.JsModule;
    }

    /// <summary>views / pages 配下、または App.jsx のような「画面そのもの」か。</summary>
    private static bool IsViewPath(string relativePath)
    {
        var haystack = "\\" + relativePath.ToLowerInvariant();
        return haystack.Contains("\\views\\", StringComparison.Ordinal)
               || haystack.Contains("\\pages\\", StringComparison.Ordinal)
               || haystack.Contains("\\screens\\", StringComparison.Ordinal)
               || Path.GetFileNameWithoutExtension(relativePath).Equals("App", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeJsTest(string relativePath, string fileName, JsSyntaxSummary? syntax)
    {
        var haystack = "\\" + relativePath.ToLowerInvariant();
        if (haystack.Contains("\\tests\\", StringComparison.Ordinal)
            || haystack.Contains("\\test\\", StringComparison.Ordinal)
            || haystack.Contains("\\__tests__\\", StringComparison.Ordinal))
        {
            return true;
        }

        var lower = fileName.ToLowerInvariant();
        if (lower.Contains(".test.", StringComparison.Ordinal) || lower.Contains(".spec.", StringComparison.Ordinal))
        {
            return true;
        }

        return syntax is not null
               && (syntax.MaskedText.Contains("describe(", StringComparison.Ordinal)
                   || syntax.MaskedText.Contains("it(", StringComparison.Ordinal)
                   || syntax.MaskedText.Contains("test(", StringComparison.Ordinal))
               && syntax.Imports.Any(i => i.PackageName is "node:test" or "vitest" or "jest" or "@jest/globals");
    }

    /// <summary>ASP.NET Core の画面側で使う土台のクラスか（継承元で見る）。</summary>
    private static bool LooksLikeWebSupport(CSharpSyntaxSummary syntax)
    {
        var baseTypes = syntax.TypeDeclarations
            .SelectMany(t => t.BaseTypeList)
            .Select(CSharpParser.StripGenerics)
            .ToList();

        return baseTypes.Any(b => b is "PageModel" or "Controller" or "ControllerBase" or "TagHelper"
            or "ViewComponent" or "IPageFilter" or "IAsyncPageFilter" or "IActionFilter" or "Hub"
            or "ComponentBase");
    }

    private static bool LooksLikeTest(string relativePath, CSharpSyntaxSummary syntax)
    {
        if (relativePath.Contains("\\tests\\", StringComparison.OrdinalIgnoreCase)
            || relativePath.StartsWith("tests\\", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (Path.GetFileNameWithoutExtension(relativePath).EndsWith("Tests", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return syntax.MaskedText.Contains("[Fact]", StringComparison.Ordinal)
               || syntax.MaskedText.Contains("[Theory]", StringComparison.Ordinal)
               || syntax.MaskedText.Contains("[TestMethod]", StringComparison.Ordinal);
    }

    /// <summary>教える順番を決める層を判定する。</summary>
    public static CodeLayer DetectLayer(string relativePath, FileRole role, CSharpSyntaxSummary? syntax,
        JsSyntaxSummary? jsSyntax = null, bool isAspNet = false)
    {
        switch (role)
        {
            case FileRole.Solution:
                return CodeLayer.Solution;
            case FileRole.ProjectFile:
            case FileRole.PackageManifest:
                return CodeLayer.ProjectFile;
            case FileRole.BuildConfig:
            case FileRole.LockFile:
                return CodeLayer.Configuration;
            case FileRole.WebPage:
                return CodeLayer.EntryPoint;
            case FileRole.StyleSheet:
                return CodeLayer.UiSupport;
            case FileRole.Component:
                return CodeLayer.UiSupport;
            case FileRole.WebView:
                return CodeLayer.UiForm;
            case FileRole.ServerRoute:
                return CodeLayer.Service;
            case FileRole.Config:
                return CodeLayer.Configuration;
            case FileRole.SqlScript:
                return CodeLayer.Database;
            case FileRole.Test:
                return CodeLayer.Test;
            case FileRole.Script:
                return CodeLayer.Script;
            case FileRole.Document:
                return CodeLayer.Document;
            case FileRole.EntryPoint:
                return CodeLayer.EntryPoint;
            case FileRole.WinFormsForm:
            case FileRole.RazorPage:
            case FileRole.RazorPageModel:
            case FileRole.MvcController:
                return CodeLayer.UiForm;
            case FileRole.RazorLayout:
            case FileRole.StaticWebAsset:
                return CodeLayer.UiSupport;
            case FileRole.UserControl:
            case FileRole.Designer:
            case FileRole.Resource:
                return CodeLayer.UiSupport;
            case FileRole.Asset:
                return CodeLayer.UiSupport;
        }

        // ASP.NET Core の画面まわりの土台（PageModel の基底クラス、ページフィルター、タグヘルパーなど）は、
        // 置き場所が Infrastructure でも「データベース接続」ではなく「画面の土台」として教える。
        if (syntax is not null && LooksLikeWebSupport(syntax))
        {
            return CodeLayer.UiSupport;
        }

        // 先頭にも \ を付けて「Models\Foo.cs」のような相対パスでも判定できるようにする
        var haystack = "\\" + relativePath.ToLowerInvariant();

        // ASP.NET Core の Infrastructure フォルダーは、画面を支える共通クラスの置き場であることが多い。
        // データベース接続の章に入れると内容と合わないので、名前に DB らしさが無ければ画面の土台にする
        if (isAspNet && haystack.Contains("\\infrastructure\\", StringComparison.Ordinal))
        {
            var names = string.Join(' ', syntax?.DeclaredTypeNames ?? new List<string>()).ToLowerInvariant();
            if (!names.Contains("repository") && !names.Contains("dbcontext")
                && !names.Contains("database") && !names.Contains("sql"))
            {
                return CodeLayer.UiSupport;
            }
        }
        var typeNames = syntax?.DeclaredTypeNames ?? jsSyntax?.DeclaredNames ?? new List<string>();
        var allNames = string.Join(' ', typeNames).ToLowerInvariant();

        // JavaScript は「フォルダー名」が層をよく表す（api / lib / db / routes / components …）
        if (jsSyntax is not null)
        {
            if (Contains(haystack, "\\api\\", "\\services\\", "\\service\\", "\\routes\\", "\\controllers\\"))
            {
                return CodeLayer.Service;
            }

            if (Contains(haystack, "\\db\\", "\\database\\", "\\repositories\\", "\\dao\\"))
            {
                return CodeLayer.DataAccess;
            }

            if (Contains(haystack, "\\lib\\", "\\utils\\", "\\util\\", "\\helpers\\", "\\common\\"))
            {
                return CodeLayer.Utility;
            }

            // components / hooks（React）/ composables（Vue）/ stores / router は画面の土台
            if (Contains(haystack, "\\components\\", "\\ui\\", "\\hooks\\", "\\composables\\",
                    "\\stores\\", "\\store\\", "\\router\\", "\\layouts\\"))
            {
                return CodeLayer.UiSupport;
            }

            if (Contains(haystack, "\\models\\", "\\types\\", "\\entities\\"))
            {
                return CodeLayer.Model;
            }
        }

        if (Contains(haystack, "\\models\\", "\\model\\", "\\entities\\", "\\dto\\"))
        {
            return CodeLayer.Model;
        }

        if (Contains(haystack, "\\repositories\\", "\\repository\\") || allNames.Contains("repository"))
        {
            return CodeLayer.Repository;
        }

        // 型名は「Database で始まる／終わる」「DbContext で終わる」ときだけ DB 接続とみなす。
        // AlterDatabaseStmt（構文木のノード）のように途中に Database を含むだけの名前は別物
        if (Contains(haystack, "\\data\\", "\\infrastructure\\", "\\persistence\\")
            || (jsSyntax is not null && allNames.Contains("database"))
            || typeNames.Any(n => n.StartsWith("Database", StringComparison.Ordinal)
                                  || n.EndsWith("Database", StringComparison.Ordinal)
                                  || n.EndsWith("DbContext", StringComparison.Ordinal)))
        {
            return CodeLayer.DataAccess;
        }

        if (Contains(haystack, "\\services\\", "\\service\\", "\\application\\") || allNames.Contains("service"))
        {
            return CodeLayer.Service;
        }

        if (Contains(haystack, "\\analysis\\", "\\generation\\", "\\export\\", "\\parsers\\", "\\parsing\\",
                "\\definitions\\", "\\importers\\", "\\converters\\"))
        {
            return CodeLayer.Service;
        }

        if (Contains(haystack, "\\controls\\", "\\views\\", "\\forms\\", "\\ui\\"))
        {
            return CodeLayer.UiSupport;
        }

        // 見た目・配置の共通設定（UiTheme、FormLayout など）は画面の土台として扱う
        if (ContainsAny(haystack, allNames, "theme", "style", "palette", "layout", "uihelper"))
        {
            return CodeLayer.UiSupport;
        }

        if (Contains(haystack, "\\helpers\\", "\\utils\\", "\\utilities\\", "\\common\\", "\\extensions\\"))
        {
            return CodeLayer.Utility;
        }

        // 列挙型やレコードだけのファイルはモデル扱いにする
        if (syntax is not null && syntax.TypeDeclarations.Any()
            && syntax.TypeDeclarations.All(t => t.Kind is CodeElementKind.Enum or CodeElementKind.Record))
        {
            return CodeLayer.Model;
        }

        // 定数だけを持つ static クラス（画面に出す文章など）とインターフェース（処理の約束）はデータの形ではないので対象外
        if (syntax is not null && syntax.TypeDeclarations.Any()
            && syntax.TypeDeclarations.All(t => !IsStatic(t) && t.Kind != CodeElementKind.Interface && t.Children.All(c =>
                c.Kind is CodeElementKind.Property or CodeElementKind.Field or CodeElementKind.EnumMember)))
        {
            return CodeLayer.Model;
        }

        if (syntax is not null && syntax.TypeDeclarations.Any())
        {
            var byType = DetectLayerFromMainType(relativePath, syntax);
            if (byType is not null)
            {
                return byType.Value;
            }
        }

        return CodeLayer.Other;
    }

    /* フォルダー名が層を表していないソース（1 つのクラス ライブラリに全部入っているエンジン類）向けに、
       「そのファイルの主役の型」を見て層を決める。語尾は PascalCase の語で比べる（DateFmt → Fmt） */

    private static readonly string[] RepositoryWords = ["Store", "Storage", "Repository", "Repo"];

    private static readonly string[] ModelWords =
        ["Value", "Values", "Type", "Types", "Info", "Dto", "Entity", "Entities", "Options", "Settings", "Result",
         "Results", "Kind", "Model", "Models", "Config", "Configuration", "Contracts"];

    private static readonly string[] UiWords = ["Ui", "UI", "Dialog", "Dialogs"];

    private static readonly string[] UtilityWords =
        ["Fmt", "Format", "Formats", "Json", "Util", "Utils", "Utility", "Utilities", "Helper", "Helpers",
         "Extensions", "Converter", "Converters", "Math"];

    private static readonly string[] ServiceWords =
        ["Lexer", "Parser", "Tokenizer", "Scanner", "Executor", "Interpreter", "Evaluator", "Compiler", "Planner",
         "Optimizer", "Formatter", "Checker", "Validator", "Analyzer", "Generator", "Builder", "Renderer", "Engine",
         "Server", "Session", "Processor", "Handler", "Manager", "Runner", "Calculator", "Simulator", "Exporter",
         "Importer", "Loader", "Writer", "Reader", "Context", "Dispatcher", "Scheduler", "Worker", "Client",
         "Fetcher", "Downloader", "Collector", "Installer", "Printer", "Sender", "Notifier", "Normalizer",
         "Transformer", "Mapper", "Resolver"];

    /// <summary>メソッドがこれ以上あるファイルは、名前で分からなくても「処理の流れ」とみなす。</summary>
    private const int ServiceMethodThreshold = 8;

    private static CodeLayer? DetectLayerFromMainType(string relativePath, CSharpSyntaxSummary syntax)
    {
        var types = syntax.TypeDeclarations.ToList();
        var fileBase = Path.GetFileNameWithoutExtension(relativePath);
        var firstSegment = fileBase.Split('.')[0]; // Executor.Query.cs → Executor（partial の分割ファイル）
        var main = types.FirstOrDefault(t => t.Name == firstSegment)
                   ?? types.OrderByDescending(t => t.Children.Count).First();
        var mainName = CSharpParser.StripGenerics(main.Name);

        // 例外クラスが主役のファイル（エラーの型と、それを作る関数）は、あちこちから使う共通の道具
        if (main.BaseTypeList.Select(CSharpParser.StripGenerics)
            .Any(b => b.EndsWith("Exception", StringComparison.Ordinal)))
        {
            return CodeLayer.Utility;
        }

        bool NameEndsWith(string[] words) =>
            words.Any(w => mainName.EndsWith(w, StringComparison.Ordinal)
                           || firstSegment.EndsWith(w, StringComparison.Ordinal));

        // 名前の語尾は役割をはっきり表すので、中身の形（メソッドの数）より先に見る
        if (NameEndsWith(RepositoryWords))
        {
            return CodeLayer.Repository;
        }

        if (NameEndsWith(UiWords))
        {
            return CodeLayer.UiSupport;
        }

        if (NameEndsWith(ServiceWords))
        {
            return CodeLayer.Service;
        }

        // 型の過半数が record / struct（Vec3・Tri のような値の型）ならデータの形
        if (types.Count >= 2
            && types.Count(t => t.Kind is CodeElementKind.Record or CodeElementKind.Struct) * 2 > types.Count)
        {
            return CodeLayer.Model;
        }

        if (NameEndsWith(ModelWords))
        {
            return CodeLayer.Model;
        }

        if (IsStatic(main) && NameEndsWith(UtilityWords))
        {
            return CodeLayer.Utility;
        }

        // 型が複数あって、処理（メソッド）が型の数より少ない＝データの入れ物が中心
        var methodCount = types.Sum(t => t.Children.Count(c => c.Kind == CodeElementKind.Method));
        if (types.Count >= 2 && methodCount <= types.Count)
        {
            return CodeLayer.Model;
        }

        if (methodCount >= ServiceMethodThreshold)
        {
            return CodeLayer.Service;
        }

        return null;
    }

    private static bool IsStatic(CodeElementNode type) =>
        (type.Modifiers ?? string.Empty).Split(' ').Contains("static");

    /// <summary>層の日本語名。</summary>
    public static string DescribeLayer(CodeLayer layer) => layer switch
    {
        CodeLayer.Solution => "ソリューション",
        CodeLayer.ProjectFile => "プロジェクト設定",
        CodeLayer.Configuration => "設定ファイル",
        CodeLayer.Database => "データベース",
        CodeLayer.Model => "データの形（モデル）",
        CodeLayer.Utility => "共通の道具",
        CodeLayer.DataAccess => "データベース接続",
        CodeLayer.Repository => "データの出し入れ",
        CodeLayer.Service => "処理の流れ",
        CodeLayer.UiSupport => "画面の部品・土台",
        CodeLayer.UiForm => "画面（フォーム）",
        CodeLayer.EntryPoint => "起動処理",
        CodeLayer.Test => "単体テスト",
        CodeLayer.Script => "補助スクリプト",
        CodeLayer.Document => "ドキュメント",
        _ => "その他",
    };

    /// <summary>役割の日本語名。</summary>
    public static string DescribeRole(FileRole role) => role switch
    {
        FileRole.Solution => "ソリューションファイル",
        FileRole.ProjectFile => "プロジェクトファイル",
        FileRole.EntryPoint => "起動ファイル",
        FileRole.Source => "ソースコード",
        FileRole.WinFormsForm => "画面（フォーム）",
        FileRole.UserControl => "画面部品（ユーザーコントロール）",
        FileRole.Designer => "デザイナー生成コード",
        FileRole.Resource => "リソースファイル",
        FileRole.BuildGenerated => "ビルド生成ファイル",
        FileRole.Config => "設定ファイル",
        FileRole.SqlScript => "SQL スクリプト",
        FileRole.Test => "テストコード",
        FileRole.Script => "スクリプト",
        FileRole.Document => "ドキュメント",
        FileRole.Asset => "添付ファイル",
        FileRole.PackageManifest => "package.json（npm のプロジェクト定義）",
        FileRole.LockFile => "依存の記録（npm が作る）",
        FileRole.BuildConfig => "ビルド設定",
        FileRole.WebPage => "HTML（ブラウザーの入口）",
        FileRole.Component => "画面部品（コンポーネント）",
        FileRole.WebView => "画面（ビュー）",
        FileRole.StyleSheet => "スタイルシート",
        FileRole.JsModule => "JavaScript モジュール",
        FileRole.ServerRoute => "サーバーのルート（API）",
        FileRole.RazorPage => "画面（Razor ページ）",
        FileRole.RazorPageModel => "画面の処理（PageModel）",
        FileRole.RazorLayout => "画面の土台（レイアウト・共通設定）",
        FileRole.MvcController => "コントローラー",
        FileRole.StaticWebAsset => "静的ファイル（wwwroot）",
        _ => "不明",
    };

    private static bool Contains(string haystack, params string[] needles) =>
        needles.Any(n => haystack.Contains(n, StringComparison.Ordinal));

    /// <summary>パスと型名のどちらかに現れたら true。</summary>
    private static bool ContainsAny(string path, string typeNames, params string[] needles) =>
        needles.Any(n => path.Contains(n, StringComparison.Ordinal)
                         || typeNames.Contains(n, StringComparison.Ordinal));
}
