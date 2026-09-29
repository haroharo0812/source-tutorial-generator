namespace SourceTutor.Core.Models;

/// <summary>言語定義の取得元 1 件（Microsoft 公式ドキュメント）。</summary>
public sealed class DefinitionSource
{
    public string SourceKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;

    /// <summary>Keywords / Operators / VersionHistory / ApiReference。</summary>
    public DefinitionSourceKind Kind { get; set; }

    /// <summary>どの技術の定義か（C# / JavaScript / Node.js / React / Vue）。</summary>
    public DefinitionTech Tech { get; set; } = DefinitionTech.CSharp;

    public bool IsEnabled { get; set; } = true;
    public string? Remarks { get; set; }
    public DateTime? LastFetchedAt { get; set; }
    public string? LastStatus { get; set; }

    /// <summary>前回取得した本文の SHA-256。変わっていなければ内容は同じ。</summary>
    public string? LastContentHash { get; set; }

    /// <summary>公式ドキュメント側の更新日（Markdown の ms.date）。</summary>
    public string? DocumentUpdatedOn { get; set; }

    public override string ToString() => $"{Title}（{Kind}）";
}

/// <summary>取得元の種別。</summary>
public enum DefinitionSourceKind
{
    Keywords = 0,
    Operators = 1,
    VersionHistory = 2,
    /// <summary>API の一覧（Node.js のモジュール、React のフック、Vue の API）。</summary>
    ApiReference = 3,
}

/// <summary>
/// どの技術の定義か。
/// C# は Microsoft の 1 か所で済むが、JavaScript は言語仕様（TC39）・説明（MDN）・
/// 実行環境（Node.js）・フレームワーク（React / Vue）で一次情報の場所が違うので、
/// 取得元と定義の両方にこの区分を持たせる。
/// </summary>
public enum DefinitionTech
{
    CSharp = 0,
    JavaScript = 1,
    Node = 2,
    React = 3,
    Vue = 4,
    /// <summary>ASP.NET Core（Razor の書き方・タグヘルパー・ミドルウェア・版とサポート期限）。</summary>
    AspNet = 5,
}

/// <summary>技術区分の表示名。</summary>
public static class DefinitionTechNames
{
    public static string Describe(DefinitionTech tech) => tech switch
    {
        DefinitionTech.CSharp => "C#",
        DefinitionTech.JavaScript => "JavaScript",
        DefinitionTech.Node => "Node.js",
        DefinitionTech.React => "React",
        DefinitionTech.Vue => "Vue",
        DefinitionTech.AspNet => "ASP.NET Core",
        _ => tech.ToString(),
    };

    /// <summary>文字列から戻す（データベースの値の読み取り用）。</summary>
    public static DefinitionTech Parse(string? value) =>
        Enum.TryParse<DefinitionTech>(value, ignoreCase: true, out var tech) ? tech : DefinitionTech.CSharp;
}

/// <summary>キーワード・演算子 1 件。</summary>
public sealed class LanguageKeyword
{
    public int LanguageKeywordId { get; set; }
    public string Keyword { get; set; } = string.Empty;

    /// <summary>Reserved（予約語）/ Contextual（文脈キーワード）/ Operator（演算子）ほか。</summary>
    public KeywordCategory Category { get; set; }

    /// <summary>どの技術の語か。同じ語でも C# と JavaScript で別物として扱う。</summary>
    public DefinitionTech Tech { get; set; } = DefinitionTech.CSharp;

    /// <summary>演算子の分類など、補足。</summary>
    public string? Detail { get; set; }

    public string? DocUrl { get; set; }

    public string SourceKey { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    /// <summary>差分を取るときのキー。技術をまたいで同じ語があるので、技術も含める。</summary>
    public string Key => $"{Tech}:{Category}:{Keyword}";

    public string CategoryLabel => Category switch
    {
        KeywordCategory.Reserved => "予約語",
        KeywordCategory.Contextual => "文脈キーワード",
        KeywordCategory.Operator => "演算子",
        KeywordCategory.Module => "組み込みモジュール",
        KeywordCategory.Api => "API",
        KeywordCategory.Hook => "フック",
        KeywordCategory.Component => "組み込みコンポーネント",
        KeywordCategory.Directive => "ディレクティブ",
        KeywordCategory.TagHelper => "タグヘルパー",
        KeywordCategory.Middleware => "ミドルウェア",
        _ => Category.ToString(),
    };

    public string TechLabel => DefinitionTechNames.Describe(Tech);

    public override string ToString() => $"{TechLabel} {CategoryLabel} {Keyword}";
}

/// <summary>キーワードの種別。</summary>
public enum KeywordCategory
{
    Reserved = 0,
    Contextual = 1,
    Operator = 2,
    /// <summary>Node.js の組み込みモジュール（fs、path …）。</summary>
    Module = 3,
    /// <summary>関数として呼ぶ API（React の createContext、Vue の ref …）。</summary>
    Api = 4,
    /// <summary>React のフック（useState …）。</summary>
    Hook = 5,
    /// <summary>組み込みコンポーネント（&lt;Suspense&gt;、&lt;Teleport&gt; …）。</summary>
    Component = 6,
    /// <summary>Vue のディレクティブ（v-if、v-for …）。Razor の @page なども含む。</summary>
    Directive = 7,
    /// <summary>ASP.NET Core のタグヘルパー（asp-for、&lt;partial&gt; …）。</summary>
    TagHelper = 8,
    /// <summary>ASP.NET Core の組み込みミドルウェア（UseStaticFiles …）。</summary>
    Middleware = 9,
}

/// <summary>言語バージョンで追加された機能 1 件。</summary>
public sealed class LanguageFeature
{
    public int LanguageFeatureId { get; set; }

    /// <summary>15.0 / 14.0 / 7.3 など。</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>見出しそのまま（.NET 版・Visual Studio 版を含む）。</summary>
    public string? VersionLabel { get; set; }

    public string FeatureName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? DocUrl { get; set; }

    /// <summary>機能名と説明に出てきた C# のキーワード（, 区切り）。一覧の絞り込みに使う。</summary>
    public string? Keywords { get; set; }

    public string SourceKey { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    /// <summary>どの技術の機能か（C# / JavaScript / Node.js …）。</summary>
    public DefinitionTech Tech { get; set; } = DefinitionTech.CSharp;

    public string TechLabel => DefinitionTechNames.Describe(Tech);

    public string Key => $"{Tech}:{Version}:{FeatureName}";

    public IEnumerable<string> KeywordList =>
        string.IsNullOrWhiteSpace(Keywords)
            ? Array.Empty<string>()
            : Keywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public override string ToString() => $"{TechLabel} {Version} {FeatureName}";
}

/// <summary>1 件の取得結果。</summary>
public sealed class DefinitionFetchResult
{
    public DefinitionSource Source { get; init; } = new();
    public bool Succeeded { get; init; }
    public string? Error { get; init; }
    public string? ContentHash { get; init; }
    public string? DocumentUpdatedOn { get; init; }
    public int ByteCount { get; init; }

    /// <summary>前回取得した内容と同じだったか。</summary>
    public bool Unchanged { get; init; }

    public List<LanguageKeyword> Keywords { get; } = new();
    public List<LanguageFeature> Features { get; } = new();

    public int ItemCount => Keywords.Count + Features.Count;

    public string StatusText => Succeeded
        ? Unchanged ? "取得成功（内容は前回と同じ）" : $"取得成功（{ItemCount} 件）"
        : $"失敗: {Error}";
}

/// <summary>差分 1 件。</summary>
public sealed class DefinitionChange
{
    public DefinitionChangeKind Kind { get; init; }

    /// <summary>キーワード / 演算子 / 機能。</summary>
    public string ItemType { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
    public string? Before { get; init; }
    public string? After { get; init; }
    public string SourceKey { get; init; } = string.Empty;

    public string KindLabel => Kind switch
    {
        DefinitionChangeKind.Added => "追加",
        DefinitionChangeKind.Changed => "変更",
        DefinitionChangeKind.Removed => "削除",
        _ => Kind.ToString(),
    };

    public override string ToString() => $"[{KindLabel}] {ItemType} {Name}";
}

public enum DefinitionChangeKind
{
    Added = 0,
    Changed = 1,
    Removed = 2,
}

/// <summary>「取得して差分を出した」状態。ここから適用すると DB が更新される。</summary>
public sealed class DefinitionUpdatePlan
{
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public List<DefinitionFetchResult> Results { get; } = new();
    public List<DefinitionChange> Changes { get; } = new();

    /// <summary>取り込み後のキーワード全件（適用時にそのまま保存する）。</summary>
    public List<LanguageKeyword> Keywords { get; } = new();

    /// <summary>取り込み後の機能全件。</summary>
    public List<LanguageFeature> Features { get; } = new();

    /// <summary>
    /// 公式には載っているが、このアプリの解析器が知らないキーワード。
    /// C# の仕様が更新されたときに、追従が必要な箇所を示す。
    /// </summary>
    public List<LanguageKeyword> UnknownToParser { get; } = new();

    public int AddedCount => Changes.Count(c => c.Kind == DefinitionChangeKind.Added);
    public int ChangedCount => Changes.Count(c => c.Kind == DefinitionChangeKind.Changed);
    public int RemovedCount => Changes.Count(c => c.Kind == DefinitionChangeKind.Removed);

    public bool HasChanges => Changes.Count > 0;

    /// <summary>1 件でも取得できたか。すべて失敗なら適用しない。</summary>
    public bool AnySucceeded => Results.Any(r => r.Succeeded);

    public string Summary =>
        $"追加 {AddedCount} 件 / 変更 {ChangedCount} 件 / 削除 {RemovedCount} 件";
}
