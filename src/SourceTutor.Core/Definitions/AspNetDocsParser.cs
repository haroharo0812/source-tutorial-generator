using System.Text.Json;
using System.Text.RegularExpressions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Definitions;

/// <summary>
/// ASP.NET Core 側の公式ドキュメント（原典）を解析する。
///
/// C# の言語仕様と同じく Microsoft の一次情報だが、置き場所は別のリポジトリになる。
///   ・Razor の書き方（ディレクティブ）　… dotnet/AspNetCore.Docs の mvc/views/razor.md
///   ・組み込みタグヘルパー　　　　　　　… 同 includes/built-in-TH.md（一覧ページが include している実体）
///   ・組み込みミドルウェア　　　　　　　… 同 fundamentals/middleware/index.md の「Built-in middleware」表
///   ・版とサポート期限　　　　　　　　　… dotnet/core の release-notes/releases-index.json
/// いずれも learn.microsoft.com の HTML ではなく、その元になっている Markdown / JSON を読む。
/// </summary>
public static class AspNetDocsParser
{
    private const string RazorDocUrl = "https://learn.microsoft.com/ja-jp/aspnet/core/mvc/views/razor";
    private const string TagHelperDocUrl = "https://learn.microsoft.com/ja-jp/aspnet/core/mvc/views/tag-helpers/built-in/";
    private const string MiddlewareDocUrl = "https://learn.microsoft.com/ja-jp/aspnet/core/fundamentals/middleware/";
    private const string ReleasesDocUrl = "https://dotnet.microsoft.com/ja-jp/platform/support/policy/dotnet-core";

    /* ==================================================================
       Razor の書き方（ディレクティブ・ディレクティブ属性）
       ================================================================== */

    /// <summary>
    /// razor.md から「## Directives」「## Directive attributes」の節を読み、
    /// 「### `@page`」のような見出しを 1 件ずつ取り出す。
    /// 見出しの直後にある最初の本文を説明として使う。
    /// </summary>
    public static List<LanguageKeyword> ParseRazorDirectives(string content, string sourceKey)
    {
        var results = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        var lines = content.Replace("\r\n", "\n").Split('\n');
        var inDirectiveSection = false;
        string? currentName = null;
        var descriptionLines = new List<string>();
        var isAttribute = false;
        var isBlazorOnly = false;

        void Flush()
        {
            if (currentName is null)
            {
                return;
            }

            var detail = JsDocsParser.CleanInline(string.Join(" ", descriptionLines)).Trim();
            var kind = isAttribute ? "ディレクティブ属性" : "ディレクティブ";
            if (isBlazorOnly)
            {
                kind += "（Blazor のコンポーネント専用）";
            }

            results.Add(new LanguageKeyword
            {
                Keyword = currentName,
                Category = KeywordCategory.Directive,
                Tech = DefinitionTech.AspNet,
                Detail = Compose(kind, detail),
                DocUrl = RazorDocUrl + "#" + Slug(currentName),
                SourceKey = sourceKey,
            });

            currentName = null;
            isBlazorOnly = false;
            descriptionLines.Clear();
        }

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                var heading = line[3..].Trim();
                isAttribute = heading.Equals("Directive attributes", StringComparison.OrdinalIgnoreCase);
                inDirectiveSection = heading.Equals("Directives", StringComparison.OrdinalIgnoreCase) || isAttribute;
                continue;
            }

            if (!inDirectiveSection)
            {
                continue;
            }

            if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                Flush();
                var name = ExtractDirectiveName(line[4..].Trim());
                currentName = name;
                continue;
            }

            if (currentName is null || line.Length == 0)
            {
                continue;
            }

            var text = line.Trim();

            // 「*This scenario only applies to …*」は説明ではなく「どこで使えるか」の但し書き。
            // Razor components（.razor）とだけ書かれていれば Blazor 専用として区分に回し、
            // いずれにしても説明文には入れない
            if (text.Contains("only applies to", StringComparison.OrdinalIgnoreCase))
            {
                isBlazorOnly = text.Contains("Razor components", StringComparison.OrdinalIgnoreCase)
                               && !text.Contains(".cshtml", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            // コード例・注記ブロックは説明に混ぜない
            if (text.StartsWith("```", StringComparison.Ordinal)
                || text.StartsWith(":::", StringComparison.Ordinal)
                || text.StartsWith("> ", StringComparison.Ordinal)
                || text.StartsWith("[!", StringComparison.Ordinal)
                || text.StartsWith("@", StringComparison.Ordinal)
                || text.EndsWith("{", StringComparison.Ordinal))
            {
                continue;
            }

            // 説明は先頭の 1 文だけにする（続きは公式ページで読んでもらう）
            if (descriptionLines.Count == 0)
            {
                descriptionLines.Add(text);
            }
        }

        Flush();
        return Deduplicate(results);
    }

    /// <summary>「`@page`」「`@on{EVENT}`」のような見出しから名前だけを取り出す。</summary>
    private static string? ExtractDirectiveName(string heading)
    {
        var text = JsDocsParser.CleanInline(heading).Trim();
        if (!text.StartsWith('@'))
        {
            return null;
        }

        // 「@bind:culture」「@on{EVENT}:preventDefault」もそのまま 1 件として扱う
        var name = text.Split(' ', ',')[0].Trim();
        return name.Length <= 1 ? null : name;
    }

    /* ==================================================================
       組み込みタグヘルパー
       ================================================================== */

    /// <summary>
    /// built-in-TH.md から「**[Anchor](xref:…)**」の行を読み、タグヘルパーの一覧を作る。
    /// </summary>
    public static List<LanguageKeyword> ParseTagHelpers(string content, string sourceKey)
    {
        var results = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        foreach (var raw in content.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            var match = Regex.Match(line, @"^\*\*\[(?<name>[^\]]+)\]\((?<link>[^)]*)\)\*\*$");
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();
            if (name.Length == 0)
            {
                continue;
            }

            results.Add(new LanguageKeyword
            {
                Keyword = name,
                Category = KeywordCategory.TagHelper,
                Tech = DefinitionTech.AspNet,
                Detail = Compose("タグヘルパー", $"HTML の {DescribeTargetTag(name)} を ASP.NET Core が組み立てる"),
                DocUrl = TagHelperDocUrl,
                SourceKey = sourceKey,
            });
        }

        return Deduplicate(results);
    }

    /// <summary>タグヘルパー名から、対応する HTML のタグ名を決める（判定と表示に使う）。</summary>
    public static string TargetTagOf(string tagHelperName) => tagHelperName.ToLowerInvariant() switch
    {
        "anchor" => "a",
        "image" => "img",
        "form action" => "button",
        "text area" or "textarea" => "textarea",
        "validation message" => "span",
        "validation summary" => "div",
        "partial" => "partial",
        "distributed cache" => "distributed-cache",
        "persist component state" => "persist-component-state",
        var other => other.Replace(' ', '-'),
    };

    private static string DescribeTargetTag(string name) => $"<{TargetTagOf(name)}>";

    /* ==================================================================
       組み込みミドルウェア
       ================================================================== */

    /// <summary>
    /// middleware/index.md の「## Built-in middleware」節にある表を読む。
    /// 表は「Middleware | Description | UI stack | Order」の 4 列。
    /// </summary>
    public static List<LanguageKeyword> ParseMiddleware(string content, string sourceKey)
    {
        var results = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        var inSection = false;
        foreach (var raw in content.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                inSection = line[3..].Trim().Equals("Built-in middleware", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inSection || !line.Contains('|'))
            {
                continue;
            }

            var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
            if (cells.Length < 2 || cells[0].StartsWith("---", StringComparison.Ordinal))
            {
                continue;
            }

            // リンクの文字に句点が入っている行（「Endpoint Routing.」）があるので落とす
            var name = JsDocsParser.CleanInline(cells[0]).TrimEnd('.', '。', ' ');
            if (name.Length == 0
                || name.Equals("Middleware", StringComparison.OrdinalIgnoreCase)
                || name.Contains('<'))
            {
                continue;
            }

            var description = JsDocsParser.CleanInline(cells[1]);
            var order = cells.Length >= 4 ? JsDocsParser.CleanInline(cells[3]) : string.Empty;

            results.Add(new LanguageKeyword
            {
                Keyword = name,
                Category = KeywordCategory.Middleware,
                Tech = DefinitionTech.AspNet,
                Detail = Compose("ミドルウェア", order.Length == 0
                    ? description
                    : $"{description}（置く位置: {order}）"),
                DocUrl = MiddlewareDocUrl,
                SourceKey = sourceKey,
            });
        }

        return Deduplicate(results);
    }

    /* ==================================================================
       版とサポート期限（dotnet/core の releases-index.json）
       ================================================================== */

    /// <summary>
    /// releases-index.json から、.NET（＝ ASP.NET Core）の版ごとの
    /// 「いまどの段階か・最新の修正版・サポート終了日」を取り出す。
    /// ASP.NET Core の版は .NET の版と同じ番号で進むので、この 1 か所で分かる。
    /// </summary>
    public static List<LanguageFeature> ParseReleases(string content, string sourceKey)
    {
        var results = new List<LanguageFeature>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        try
        {
            using var document = JsonDocument.Parse(content);
            if (!document.RootElement.TryGetProperty("releases-index", out var releases)
                || releases.ValueKind != JsonValueKind.Array)
            {
                return results;
            }

            foreach (var release in releases.EnumerateArray())
            {
                var version = GetString(release, "channel-version");
                if (version is null)
                {
                    continue;
                }

                var phase = GetString(release, "support-phase");
                var latest = GetString(release, "latest-release");
                var latestDate = GetString(release, "latest-release-date");
                var eol = GetString(release, "eol-date");
                var releaseType = GetString(release, "release-type");

                var description = new List<string> { $"状態: {TranslatePhase(phase)}" };
                if (releaseType is not null)
                {
                    description.Add($"種別: {TranslateReleaseType(releaseType)}");
                }

                if (latest is not null)
                {
                    description.Add(latestDate is null ? $"最新: {latest}" : $"最新: {latest}（{latestDate}）");
                }

                description.Add(eol is null ? "サポート終了日: 未定" : $"サポート終了日: {eol}");

                results.Add(new LanguageFeature
                {
                    Version = version,
                    VersionLabel = $"ASP.NET Core {version}",
                    FeatureName = $"ASP.NET Core {version}",
                    Description = string.Join(" / ", description),
                    DocUrl = ReleasesDocUrl,
                    Tech = DefinitionTech.AspNet,
                    SourceKey = sourceKey,
                });
            }
        }
        catch (JsonException)
        {
            // 壊れた JSON は「解析 0 件」として扱い、いまの定義は書き換えない
            return new List<LanguageFeature>();
        }

        return results;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string TranslatePhase(string? phase) => phase switch
    {
        "active" => "サポート中",
        "maintenance" => "保守期間（重要な修正のみ）",
        "eol" => "サポート終了",
        "preview" => "プレビュー",
        "go-live" => "Go Live（製品利用可のプレビュー）",
        null => "不明",
        _ => phase,
    };

    private static string TranslateReleaseType(string releaseType) => releaseType switch
    {
        "lts" => "LTS（長期サポート）",
        "sts" => "STS（標準期間サポート）",
        _ => releaseType,
    };

    private static string Compose(string category, string detail) =>
        Truncate(detail.Length == 0 ? category : $"{category}: {detail}", 200);

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];

    /// <summary>見出しからアンカー（#page など）を作る。</summary>
    private static string Slug(string name) =>
        new string(name.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray()).ToLowerInvariant();

    private static List<LanguageKeyword> Deduplicate(IEnumerable<LanguageKeyword> keywords) =>
        keywords
            .GroupBy(k => k.Key, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(k => k.Category)
            .ThenBy(k => k.Keyword, StringComparer.Ordinal)
            .ToList();
}
