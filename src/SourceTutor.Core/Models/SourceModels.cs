namespace SourceTutor.Core.Models;

/// <summary>取り込んだ 1 つのソースツリー（= 登録プロジェクト）。</summary>
public sealed class SourceProject
{
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public string RootPath { get; set; } = string.Empty;
    public string? Note { get; set; }
    /// <summary>WinForms / Console / ClassLibrary など、解析で推定した種別。</summary>
    public string? DetectedKind { get; set; }
    public int FileCount { get; set; }
    public int TotalLines { get; set; }
    public long TotalBytes { get; set; }
    public DateTime ScannedAt { get; set; } = DateTime.Now;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public override string ToString() => $"{ProjectName}（{FileCount} ファイル / {TotalLines:N0} 行）";
}

/// <summary>取り込んだ 1 ファイル。本文もそのまま保持する。</summary>
public sealed class SourceFileRecord
{
    public int SourceFileId { get; set; }
    public int ProjectId { get; set; }
    /// <summary>ルートからの相対パス（区切りは \）。</summary>
    public string RelativePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public LanguageKind Language { get; set; } = LanguageKind.Unknown;
    public FileRole Role { get; set; } = FileRole.Unknown;
    public bool IsIdeGenerated { get; set; }
    public string? IdeReason { get; set; }
    /// <summary>このファイルが属する .csproj の名前（拡張子なし）。</summary>
    public string? OwningProject { get; set; }
    public int LineCount { get; set; }
    public long ByteSize { get; set; }
    public string? Sha256 { get; set; }
    public string Content { get; set; } = string.Empty;
    public int TeachOrder { get; set; }
    public CodeLayer Layer { get; set; } = CodeLayer.Other;
    public string? Summary { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.Now;

    /// <summary>解析で取り出した構造の根（名前空間や SQL のテーブル）。入れ子は Children にぶら下がる。</summary>
    public List<CodeElementNode> Elements { get; } = new();

    /// <summary>入れ子をすべて平らに並べた構造一覧。</summary>
    public IEnumerable<CodeElementNode> AllElements
    {
        get
        {
            IEnumerable<CodeElementNode> Walk(CodeElementNode node)
            {
                yield return node;
                foreach (var child in node.Children)
                {
                    foreach (var descendant in Walk(child))
                    {
                        yield return descendant;
                    }
                }
            }

            return Elements.SelectMany(Walk);
        }
    }

    /// <summary>このファイルが宣言している型（名前空間の中にあるものも含む）。</summary>
    public IEnumerable<CodeElementNode> TypeDeclarations => AllElements.Where(e => e.IsTypeDeclaration);

    /// <summary>SQL ファイルで作られるテーブル。</summary>
    public IEnumerable<CodeElementNode> SqlTables =>
        AllElements.Where(e => e.Kind == CodeElementKind.SqlTable);

    public string DirectoryPath
    {
        get
        {
            var index = RelativePath.LastIndexOf('\\');
            return index < 0 ? string.Empty : RelativePath[..index];
        }
    }

    public override string ToString() => RelativePath;
}

/// <summary>クラス・メソッドなど、ソースから取り出した構造 1 件。</summary>
public sealed class CodeElementNode
{
    public int CodeElementId { get; set; }
    public int SourceFileId { get; set; }
    public int? ParentId { get; set; }
    public CodeElementKind Kind { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Signature { get; set; }
    public string? Modifiers { get; set; }
    /// <summary>継承元・実装インターフェイス（, 区切り）。</summary>
    public string? BaseTypes { get; set; }
    public int StartLine { get; set; }
    public int EndLine { get; set; }
    public int Depth { get; set; }
    /// <summary>直前の /// コメントから取り出した説明。</summary>
    public string? DocComment { get; set; }
    /// <summary>生成した日本語解説。</summary>
    public string? Explanation { get; set; }

    public List<CodeElementNode> Children { get; } = new();

    public bool IsTypeDeclaration => Kind is CodeElementKind.Class or CodeElementKind.Record
        or CodeElementKind.Struct or CodeElementKind.Interface or CodeElementKind.Enum
        or CodeElementKind.Delegate;

    public IEnumerable<string> BaseTypeList =>
        string.IsNullOrWhiteSpace(BaseTypes)
            ? Array.Empty<string>()
            : BaseTypes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public override string ToString() => $"{Kind} {Name}";
}

/// <summary>ファイル間の依存 1 件。</summary>
public sealed class FileDependency
{
    public int FileDependencyId { get; set; }
    public int ProjectId { get; set; }
    public int FromFileId { get; set; }
    public int? ToFileId { get; set; }
    public DependencyKind Kind { get; set; }
    public string? Detail { get; set; }

    /// <summary>DB に入れる前の解析中だけ使う、相対パスでの参照元・参照先。</summary>
    public string FromPath { get; set; } = string.Empty;
    public string? ToPath { get; set; }

    public override string ToString() => $"{FromPath} -> {ToPath ?? Detail} ({Kind})";
}

/// <summary>.csproj の PackageReference。</summary>
public sealed class PackageReferenceInfo
{
    public int ProjectPackageId { get; set; }
    public int ProjectId { get; set; }
    public string OwningProject { get; set; } = string.Empty;
    public string PackageId { get; set; } = string.Empty;
    public string? Version { get; set; }
    /// <summary>この部品が何のために必要か（解説文）。</summary>
    public string? Purpose { get; set; }

    public override string ToString() => Version is null ? PackageId : $"{PackageId} {Version}";
}

/// <summary>.csproj（または package.json）を読んで得た 1 プロジェクトの設定。</summary>
public sealed class ProjectDescriptor
{
    /// <summary>.csproj / package.json の相対パス。</summary>
    public string ProjectFilePath { get; set; } = string.Empty;

    /// <summary>.NET のプロジェクトか、JavaScript のプロジェクトか。</summary>
    public StackKind Stack { get; set; } = StackKind.DotNet;

    /* ここから下は package.json（JavaScript）のときだけ入る */

    /// <summary>使っている画面フレームワーク。</summary>
    public WebFramework Framework { get; set; } = WebFramework.None;

    /// <summary>"module"（ESM）か "commonjs"。</summary>
    public string? ModuleType { get; set; }

    /// <summary>engines.node に書かれた必要バージョン。</summary>
    public string? NodeEngine { get; set; }

    /// <summary>ビルドツール（vite / webpack / なし）。</summary>
    public string? BuildTool { get; set; }

    /// <summary>ブラウザー側ではなくサーバー側のプロジェクトか。</summary>
    public bool IsServer { get; set; }

    /// <summary>
    /// リポジトリの一番上に置く「まとめ役」の package.json か。
    /// 依存パッケージを持たず、各フォルダーの package.json にコマンドを渡すだけのもの。
    /// </summary>
    public bool IsWorkspaceRoot { get; set; }

    /// <summary>npm scripts（"dev" → "vite" など）。</summary>
    public Dictionary<string, string> Scripts { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>開発時だけ使うパッケージ（devDependencies）の名前。</summary>
    public HashSet<string> DevPackages { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>拡張子を除いたプロジェクト名。</summary>
    public string Name { get; set; } = string.Empty;
    public string? TargetFramework { get; set; }
    /// <summary>Library / Exe / WinExe。</summary>
    public string? OutputType { get; set; }
    public bool UseWindowsForms { get; set; }
    public bool UseWpf { get; set; }
    public bool IsTestProject { get; set; }
    public string? RootNamespace { get; set; }
    public string? AssemblyName { get; set; }
    public bool ImplicitUsings { get; set; }
    public string? Nullable { get; set; }
    public string? LangVersion { get; set; }
    public string? Sdk { get; set; }

    /// <summary>Sdk="Microsoft.NET.Sdk.Web"（ASP.NET Core のプロジェクト）か。</summary>
    public bool IsWebProject =>
        Sdk is not null && Sdk.EndsWith(".Web", StringComparison.OrdinalIgnoreCase);

    /// <summary>ASP.NET Core のときの作り方（Razor Pages / MVC / Blazor / Web API）。</summary>
    public AspNetStyle AspNet { get; set; } = AspNetStyle.None;
    /// <summary>その他の PropertyGroup の値（そのまま表に出す）。</summary>
    public Dictionary<string, string> Properties { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<PackageReferenceInfo> Packages { get; } = new();
    /// <summary>参照している他プロジェクト（.csproj の相対パス）。</summary>
    public List<string> ProjectReferences { get; } = new();
    /// <summary>Compile Include で取り込んでいる外部ソース。</summary>
    public List<string> CompileIncludes { get; } = new();

    /// <summary>Visual Studio の「新しいプロジェクトの作成」で選ぶテンプレート名。</summary>
    public string TemplateName
    {
        get
        {
            if (Stack == StackKind.JavaScript)
            {
                if (IsWorkspaceRoot)
                {
                    return "まとめ役（ルートの package.json）";
                }

                return Framework switch
                {
                    WebFramework.React => "React（Vite）",
                    WebFramework.Vue => "Vue（Vite）",
                    _ => IsServer ? "Node.js サーバー" : "JavaScript（npm）",
                };
            }

            if (IsTestProject)
            {
                return "xUnit テスト プロジェクト";
            }

            if (IsWebProject)
            {
                return AspNet switch
                {
                    AspNetStyle.RazorPages => "ASP.NET Core Web アプリ (Razor Pages)",
                    AspNetStyle.Mvc => "ASP.NET Core Web アプリ (Model-View-Controller)",
                    AspNetStyle.Blazor => "Blazor Web App",
                    AspNetStyle.WebApi => "ASP.NET Core Web API",
                    _ => "ASP.NET Core 空",
                };
            }

            if (UseWindowsForms)
            {
                return "Windows フォーム アプリ";
            }

            if (UseWpf)
            {
                return "WPF アプリケーション";
            }

            return string.Equals(OutputType, "Library", StringComparison.OrdinalIgnoreCase) || OutputType is null
                ? "クラス ライブラリ"
                : "コンソール アプリ";
        }
    }

    public override string ToString() => $"{Name} ({TemplateName})";
}

/// <summary>.sln を読んで得た情報。</summary>
public sealed class SolutionDescriptor
{
    public string SolutionFilePath { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>.sln に並んでいるプロジェクトの相対パス。</summary>
    public List<string> ProjectPaths { get; } = new();
}

/// <summary>用語集の 1 件。</summary>
public sealed class GlossaryEntry
{
    public int GlossaryId { get; set; }
    public string Term { get; set; } = string.Empty;
    public string? Reading { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    /// <summary>ソース内にこの文字列があれば採用する。</summary>
    public string? DetectToken { get; set; }

    public override string ToString() => Term;
}

/// <summary>項目テンプレートのマスタ 1 件。</summary>
public sealed class ItemTemplateRule
{
    public int ItemTemplateId { get; set; }
    /// <summary>extension / filename / role</summary>
    public string MatchKind { get; set; } = string.Empty;
    public string MatchValue { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string DialogPath { get; set; } = string.Empty;
    public int Priority { get; set; } = 100;
    public string? Remarks { get; set; }
}

/// <summary>スキャン時のログ 1 行。</summary>
public sealed class ScanLogEntry
{
    public int ScanLogId { get; set; }
    public int? ProjectId { get; set; }
    public DateTime LoggedAt { get; set; } = DateTime.Now;
    public string Level { get; set; } = "INFO";
    public string Category { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    public override string ToString() => $"{LoggedAt:HH:mm:ss} [{Level}] {Category} {Message}";
}
