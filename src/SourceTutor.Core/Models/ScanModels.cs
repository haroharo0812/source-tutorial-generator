using SourceTutor.Core.Analysis;

namespace SourceTutor.Core.Models;

/// <summary>フォルダを読み込むときの条件。</summary>
public sealed class ScanOptions
{
    public static readonly string[] DefaultIncludeExtensions =
    [
        ".cs", ".csproj", ".sln", ".sql", ".json", ".config", ".xml", ".resx", ".settings",
        ".md", ".txt", ".ps1", ".bat", ".cmd", ".razor", ".cshtml", ".css", ".js", ".ts", ".html",
        // JavaScript / TypeScript のブラウザーアプリ用
        ".jsx", ".tsx", ".vue", ".mjs", ".cjs", ".scss",
    ];

    public static readonly string[] DefaultExcludeDirectories =
    [
        "bin", "obj", ".git", ".vs", ".vscode", "node_modules", "packages", "TestResults", "dist",
    ];

    public List<string> IncludeExtensions { get; } = new(DefaultIncludeExtensions);
    public List<string> ExcludeDirectories { get; } = new(DefaultExcludeDirectories);
    /// <summary>これより大きいファイルは本文を保存しない（KB）。</summary>
    public int MaxFileKilobytes { get; set; } = 512;
    /// <summary>obj / bin を含める（IDE 生成物も見たいとき）。</summary>
    public bool IncludeBuildOutput { get; set; }

    public bool IsIncludedExtension(string extension) =>
        IncludeExtensions.Any(e => string.Equals(e, extension, StringComparison.OrdinalIgnoreCase));

    public bool IsExcludedDirectory(string directoryName) =>
        !IncludeBuildOutput
        && ExcludeDirectories.Any(d => string.Equals(d, directoryName, StringComparison.OrdinalIgnoreCase));
}

/// <summary>フォルダ走査の結果。</summary>
public sealed class ScanResult
{
    public string RootPath { get; set; } = string.Empty;
    public List<SourceFileRecord> Files { get; } = new();
    public List<ScanLogEntry> Logs { get; } = new();
    public int SkippedFileCount { get; set; }
    public int SkippedDirectoryCount { get; set; }

    public int TotalLines => Files.Sum(f => f.LineCount);
    public long TotalBytes => Files.Sum(f => f.ByteSize);

    public void Log(string level, string category, string message) =>
        Logs.Add(new ScanLogEntry { Level = level, Category = category, Message = message });
}

/// <summary>ソースツリー全体の解析結果。手順書生成はこれだけを入力にする。</summary>
public sealed class AnalysisResult
{
    public string RootPath { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public List<SourceFileRecord> Files { get; } = new();
    public List<ProjectDescriptor> Projects { get; } = new();
    public SolutionDescriptor? Solution { get; set; }
    public List<FileDependency> Dependencies { get; } = new();
    /// <summary>ソース内で見つかった文法・用語（用語集に載せる）。</summary>
    public List<GlossaryEntry> DetectedTerms { get; } = new();
    /// <summary>手順書に出すフォルダ一覧（作成順）。</summary>
    public List<string> Folders { get; } = new();
    public List<ScanLogEntry> Logs { get; } = new();

    /// <summary>
    /// .cs ファイルの解析結果（相対パス → 構文サマリー）。
    /// DB には保存せず、手順書生成のときだけ使う。
    /// </summary>
    public Dictionary<string, CSharpSyntaxSummary> CSharpSyntax { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// .js / .jsx / .ts / .tsx / .vue の解析結果（相対パス → 構文サマリー）。
    /// C# 側と同じく、DB には保存せず手順書生成のときだけ使う。
    /// </summary>
    public Dictionary<string, JsSyntaxSummary> JsSyntax { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// .cshtml / .razor の解析結果（相対パス → 構文サマリー）。
    /// C# 側と同じく、DB には保存せず手順書生成のときだけ使う。
    /// </summary>
    public Dictionary<string, RazorSyntaxSummary> RazorSyntax { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>ASP.NET Core の作り方（Razor Pages / MVC / Blazor / Web API）。</summary>
    public AspNetStyle AspNet { get; set; } = AspNetStyle.None;

    /// <summary>ASP.NET Core のソースを含むか。</summary>
    public bool IsAspNet => AspNet != AspNetStyle.None;

    /// <summary>ASP.NET Core のプロジェクト（Sdk="Microsoft.NET.Sdk.Web"）だけを取り出す。</summary>
    public IEnumerable<ProjectDescriptor> WebProjects => Projects.Where(p => p.IsWebProject);

    /// <summary>推定したソリューション種別。</summary>
    public string DetectedKind { get; set; } = "不明";

    /// <summary>.NET か JavaScript か（手順書の書き方がここで変わる）。</summary>
    public StackKind Stack { get; set; } = StackKind.DotNet;

    /// <summary>JavaScript 側で使っている画面フレームワーク。</summary>
    public WebFramework Framework { get; set; } = WebFramework.None;

    /// <summary>JavaScript のプロジェクト（package.json）だけを取り出す。</summary>
    public IEnumerable<ProjectDescriptor> JsProjects => Projects.Where(p => p.Stack == StackKind.JavaScript);

    /// <summary>.NET のプロジェクト（.csproj）だけを取り出す。</summary>
    public IEnumerable<ProjectDescriptor> DotNetProjects => Projects.Where(p => p.Stack == StackKind.DotNet);

    public IEnumerable<SourceFileRecord> TeachOrderedFiles => Files.OrderBy(f => f.TeachOrder);

    public IEnumerable<SourceFileRecord> IdeGeneratedFiles => Files.Where(f => f.IsIdeGenerated);

    public SourceFileRecord? FindByPath(string relativePath) =>
        Files.FirstOrDefault(f => string.Equals(f.RelativePath, relativePath, StringComparison.OrdinalIgnoreCase));

    public void Log(string level, string category, string message) =>
        Logs.Add(new ScanLogEntry { Level = level, Category = category, Message = message });
}
