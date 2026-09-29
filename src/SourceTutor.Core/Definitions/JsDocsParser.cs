using System.Text.Json;
using System.Text.RegularExpressions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Definitions;

/// <summary>
/// JavaScript 側の公式ドキュメント（原典）を解析する。
///
/// C# は Microsoft の 1 か所で済むが、JavaScript は一次情報の持ち主が分かれている。
///   ・言語仕様　　… TC39（tc39/proposals）… どの版で何が入ったか
///   ・言語の説明　… MDN（mdn/content）… 予約語・演算子
///   ・実行環境　　… Node.js（nodejs/node、nodejs/Release）… 組み込みモジュールと版
///   ・フレームワーク… React（reactjs/react.dev）、Vue（vuejs/docs）… API の一覧
/// いずれも「ブラウザーで見る HTML」ではなく、その元になっている Markdown / JSON を読む。
/// </summary>
public static class JsDocsParser
{
    private const string MdnBase = "https://developer.mozilla.org";
    private const string MdnJsReference = MdnBase + "/en-US/docs/Web/JavaScript/Reference";

    /* ==================================================================
       MDN: 予約語・文脈キーワード（lexical grammar）
       ================================================================== */

    /// <summary>
    /// MDN の「Lexical grammar」から予約語を取り出す。
    /// 箇条書きは 3 つの書き方が混ざっている。
    ///   - {{jsxref("Statements/break", "break")}}
    ///   - {{jsxref("delete")}}
    ///   - [`extends`](/en-US/docs/Web/JavaScript/Reference/Classes/extends)
    ///   - `enum`
    /// </summary>
    public static List<LanguageKeyword> ParseKeywords(string content, string sourceKey)
    {
        var results = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        var lines = content.Replace("\r\n", "\n").Split('\n');
        var section = string.Empty;
        var note = string.Empty;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                section = line[3..].Trim();
                note = string.Empty;
                continue;
            }

            if (line.StartsWith("#", StringComparison.Ordinal))
            {
                var heading = line.TrimStart('#').Trim();
                if (heading.Contains("Reserved words", StringComparison.OrdinalIgnoreCase)
                    || heading.Contains("Future reserved words", StringComparison.OrdinalIgnoreCase)
                    || heading.Contains("special meanings", StringComparison.OrdinalIgnoreCase))
                {
                    section = heading;
                    note = string.Empty;
                }
                else if (!heading.Contains("Keywords", StringComparison.OrdinalIgnoreCase))
                {
                    section = heading;
                }

                continue;
            }

            // 「The following are only reserved when …」のような但し書きを覚えておく
            if (line.StartsWith("The following", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("These are always reserved", StringComparison.OrdinalIgnoreCase))
            {
                note = line.Trim().TrimEnd(':').Trim();
                continue;
            }

            if (!line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
            {
                continue;
            }

            if (!IsKeywordSection(section))
            {
                continue;
            }

            var item = line.TrimStart()[2..].Trim();
            var (name, url) = ExtractNameAndUrl(item);
            if (name is null || !IsIdentifierLike(name))
            {
                continue;
            }

            var category = section.Contains("special meanings", StringComparison.OrdinalIgnoreCase)
                ? KeywordCategory.Contextual
                : KeywordCategory.Reserved;

            var detail = BuildKeywordDetail(section, note, item);

            results.Add(new LanguageKeyword
            {
                Keyword = name,
                Category = category,
                Detail = detail,
                DocUrl = url,
                SourceKey = sourceKey,
                Tech = DefinitionTech.JavaScript,
            });
        }

        return Deduplicate(results);
    }

    private static bool IsKeywordSection(string section) =>
        section.Contains("Reserved words", StringComparison.OrdinalIgnoreCase)
        || section.Contains("special meanings", StringComparison.OrdinalIgnoreCase);

    private static string? BuildKeywordDetail(string section, string note, string item)
    {
        var parts = new List<string>();

        if (section.Contains("older standards", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add("古い規格（ECMAScript 1〜3）の予約語");
        }
        else if (section.Contains("Future reserved", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add("将来のための予約語");
        }
        else if (section.Contains("special meanings", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add("文脈によって意味を持つ語");
        }

        if (note.Contains("strict mode", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add("strict モードでのみ予約");
        }
        else if (note.Contains("module code", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add("モジュール／async 関数の中でのみ予約");
        }

        // 「as (`import * as ns from "mod"`)」のような補足があれば添える
        var extra = Regex.Match(item, @"\((?<text>[^()]{3,80})\)\s*$");
        var extraText = extra.Success ? extra.Groups["text"].Value : string.Empty;
        if (extra.Success
            && !extraText.StartsWith("/en-US", StringComparison.Ordinal)
            && !extraText.StartsWith('#')
            && !extraText.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add(CleanInline(extraText));
        }

        return parts.Count == 0 ? null : Truncate(string.Join(" / ", parts), 200);
    }

    /* ==================================================================
       MDN: 演算子・式
       ================================================================== */

    /// <summary>
    /// MDN の「Expressions and operators」から演算子を取り出す。
    /// 「### 分類」の下に「- 名前」「  - : 説明」の組が並んでいる。
    /// </summary>
    public static List<LanguageKeyword> ParseOperators(string content, string sourceKey)
    {
        var results = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        var lines = content.Replace("\r\n", "\n").Split('\n');
        var category = string.Empty;
        string? pendingName = null;
        string? pendingUrl = null;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();

            if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                category = TranslateOperatorCategory(line[4..].Trim());
                continue;
            }

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                // 「## Specifications」などに入ったら以降は対象外
                if (!line.Contains("operators", StringComparison.OrdinalIgnoreCase)
                    && !line.Contains("expressions", StringComparison.OrdinalIgnoreCase))
                {
                    category = string.Empty;
                }

                continue;
            }

            if (category.Length == 0)
            {
                continue;
            }

            var trimmed = line.TrimStart();

            // 説明行（  - : …）
            if (trimmed.StartsWith("- :", StringComparison.Ordinal))
            {
                if (pendingName is not null)
                {
                    results.Add(new LanguageKeyword
                    {
                        Keyword = pendingName,
                        Category = KeywordCategory.Operator,
                        Detail = Truncate($"{category}：{CleanInline(trimmed[3..].Trim())}", 200),
                        DocUrl = pendingUrl,
                        SourceKey = sourceKey,
                        Tech = DefinitionTech.JavaScript,
                    });
                    pendingName = null;
                    pendingUrl = null;
                }

                continue;
            }

            if (trimmed.StartsWith("- ", StringComparison.Ordinal))
            {
                var (name, url) = ExtractNameAndUrl(trimmed[2..].Trim());
                if (name is null || name.Length > 40)
                {
                    pendingName = null;
                    continue;
                }

                pendingName = name;
                pendingUrl = url;
            }
        }

        return Deduplicate(results);
    }

    private static string TranslateOperatorCategory(string category) => category switch
    {
        "Primary expressions" => "基本の式",
        "Left-hand-side expressions" => "左辺の式",
        "Increment and decrement" => "増減",
        "Unary operators" => "単項演算子",
        "Arithmetic operators" => "算術演算子",
        "Relational operators" => "比較演算子",
        "Equality operators" => "等価演算子",
        "Bitwise shift operators" => "ビットシフト",
        "Binary bitwise operators" => "ビット演算子",
        "Binary logical operators" => "論理演算子",
        "Conditional (ternary) operator" => "条件演算子",
        "Assignment operators" => "代入演算子",
        "Yield operators" => "yield",
        "Spread syntax" => "スプレッド構文",
        "Comma operator" => "カンマ演算子",
        _ => category,
    };

    /* ==================================================================
       TC39: ECMAScript の版ごとの追加機能
       ================================================================== */

    /// <summary>
    /// TC39 の finished-proposals.md（表）から「版 → 入った機能」を取り出す。
    /// 表の列は Proposal / Author / Champion / Meeting Notes / Expected Publication Year。
    /// </summary>
    public static List<LanguageFeature> ParseVersionHistory(string content, string sourceKey)
    {
        var results = new List<LanguageFeature>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        // 参照リンク（[key]: url）を集めておき、提案名のリンク先を引けるようにする
        var references = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in Regex.Matches(content, @"^\[(?<key>[^\]]+)\]:\s*(?<url>\S+)",
                     RegexOptions.Multiline))
        {
            references[match.Groups["key"].Value] = match.Groups["url"].Value;
        }

        foreach (var raw in content.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (!line.StartsWith('|') || line.StartsWith("| -", StringComparison.Ordinal)
                                      || line.StartsWith("|-", StringComparison.Ordinal))
            {
                continue;
            }

            var cells = line.Trim('|').Split('|');
            if (cells.Length < 5)
            {
                continue;
            }

            var proposalCell = cells[0].Trim();
            if (proposalCell.Length == 0 || proposalCell.StartsWith("Proposal", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var year = cells[^1].Trim();
            if (!Regex.IsMatch(year, @"^\d{4}$"))
            {
                continue;
            }

            var name = CleanInline(Regex.Replace(proposalCell, @"\[(?<text>[^\]]+)\]\[[^\]]*\]", "${text}"));
            name = CleanInline(Regex.Replace(name, @"\[(?<text>[^\]]+)\]\((?<url>[^)]+)\)", "${text}"));
            if (name.Length == 0)
            {
                continue;
            }

            string? url = null;
            var reference = Regex.Match(proposalCell, @"\[[^\]]+\]\[(?<key>[^\]]+)\]");
            if (reference.Success && references.TryGetValue(reference.Groups["key"].Value, out var found))
            {
                url = found;
            }
            else
            {
                var inline = Regex.Match(proposalCell, @"\]\((?<url>https?://[^)]+)\)");
                if (inline.Success)
                {
                    url = inline.Groups["url"].Value;
                }
            }

            var author = CleanInline(cells[1].Replace("<br />", "、", StringComparison.OrdinalIgnoreCase));

            results.Add(new LanguageFeature
            {
                Version = $"ES{year}",
                VersionLabel = $"ECMAScript {year}（公開予定年）",
                FeatureName = Truncate(name, 280),
                Description = author.Length == 0 ? null : Truncate($"提案者: {author}", 400),
                DocUrl = url,
                Keywords = null,
                SourceKey = sourceKey,
                Tech = DefinitionTech.JavaScript,
            });
        }

        return results
            .GroupBy(f => f.Key, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderByDescending(f => f.Version, StringComparer.Ordinal)
            .ToList();
    }

    /* ==================================================================
       Node.js: 組み込みモジュール一覧 / 版とサポート期限
       ================================================================== */

    /// <summary>nodejs/node の doc/api/index.md（目次）から組み込みモジュールを取り出す。</summary>
    public static List<LanguageKeyword> ParseNodeModules(string content, string sourceKey)
    {
        var results = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        foreach (Match match in Regex.Matches(content, @"^\*\s*\[(?<title>[^\]]+)\]\((?<file>[^)]+)\.md\)",
                     RegexOptions.Multiline))
        {
            var file = match.Groups["file"].Value.Trim();
            var title = match.Groups["title"].Value.Trim();

            // 目次には「About this documentation」のような案内ページも混ざる
            if (file is "documentation" or "synopsis" or "all" or "index")
            {
                continue;
            }

            results.Add(new LanguageKeyword
            {
                Keyword = $"node:{file}",
                Category = KeywordCategory.Module,
                Detail = Truncate(title, 200),
                DocUrl = $"https://nodejs.org/api/{file}.html",
                SourceKey = sourceKey,
                Tech = DefinitionTech.Node,
            });
        }

        return Deduplicate(results);
    }

    /// <summary>nodejs/Release の README.md（表）から版とサポート期限を取り出す。</summary>
    public static List<LanguageFeature> ParseNodeReleases(string content, string sourceKey)
    {
        var results = new List<LanguageFeature>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        foreach (var raw in content.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (!line.StartsWith('|'))
            {
                continue;
            }

            var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
            if (cells.Length < 4)
            {
                continue;
            }

            var versionCell = CleanInline(Regex.Replace(cells[0], @"\[(?<text>[^\]]+)\]\[[^\]]*\]", "${text}"));
            var match = Regex.Match(versionCell, @"^v?(?<major>\d+(?:\.\d+)?)\.x$");
            if (!match.Success)
            {
                continue;
            }

            var status = CleanInline(cells[1]);
            var codename = CleanInline(Regex.Replace(cells[2], @"\[(?<text>[^\]]+)\]\[[^\]]*\]", "${text}"));
            var initial = cells.Length > 3 ? CleanInline(cells[3]) : string.Empty;
            var endOfLife = CleanInline(cells[^1]);

            var description = new List<string> { $"状態: {TranslateNodeStatus(status)}" };
            if (codename.Length > 0 && codename != "-")
            {
                description.Add($"コードネーム: {codename}");
            }

            if (initial.Length > 0 && initial != "-")
            {
                description.Add($"最初のリリース: {initial}");
            }

            if (endOfLife.Length > 0 && endOfLife != "-")
            {
                description.Add($"サポート終了: {endOfLife}");
            }

            results.Add(new LanguageFeature
            {
                Version = $"Node {match.Groups["major"].Value}",
                VersionLabel = $"Node.js {versionCell}",
                FeatureName = $"Node.js {versionCell}",
                Description = Truncate(string.Join(" / ", description), 400),
                DocUrl = "https://nodejs.org/en/about/previous-releases",
                SourceKey = sourceKey,
                Tech = DefinitionTech.Node,
            });
        }

        return results
            .GroupBy(f => f.Key, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToList();
    }

    private static string TranslateNodeStatus(string status)
    {
        var text = status.Replace("*", string.Empty).Trim();
        return text switch
        {
            "Current" => "最新版（Current）",
            "Active LTS" => "長期サポート中（Active LTS）",
            "Maintenance LTS" => "保守のみ（Maintenance LTS）",
            "End-of-Life" => "サポート終了",
            "Pending" => "予定",
            _ => text,
        };
    }

    /* ==================================================================
       React: リファレンスの目次（JSON）
       ================================================================== */

    /// <summary>react.dev の sidebarReference.json から、フック・コンポーネント・API を取り出す。</summary>
    public static List<LanguageKeyword> ParseReactApi(string content, string sourceKey)
    {
        var results = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(content);
        }
        catch (JsonException)
        {
            return results;
        }

        using (document)
        {
            Walk(document.RootElement, section: null);
        }

        return Deduplicate(results);

        void Walk(JsonElement element, string? section)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            var title = element.TryGetProperty("title", out var titleElement)
                        && titleElement.ValueKind == JsonValueKind.String
                ? titleElement.GetString() ?? string.Empty
                : string.Empty;
            var path = element.TryGetProperty("path", out var pathElement)
                       && pathElement.ValueKind == JsonValueKind.String
                ? pathElement.GetString() ?? string.Empty
                : string.Empty;

            var hasChildren = element.TryGetProperty("routes", out var routes)
                              && routes.ValueKind == JsonValueKind.Array;

            if (!hasChildren && title.Length > 0 && path.StartsWith("/reference/", StringComparison.Ordinal))
            {
                var category = ClassifyReactEntry(title, section);
                if (category is not null)
                {
                    results.Add(new LanguageKeyword
                    {
                        Keyword = title,
                        Category = category.Value,
                        Detail = Truncate(section is null ? "React の API" : $"{section}（{DescribeReactSection(section)}）", 200),
                        DocUrl = "https://react.dev" + path,
                        SourceKey = sourceKey,
                        Tech = DefinitionTech.React,
                    });
                }
            }

            if (hasChildren)
            {
                var childSection = title.Length > 0 ? title : section;
                foreach (var child in routes.EnumerateArray())
                {
                    Walk(child, childSection);
                }
            }
        }
    }

    private static KeywordCategory? ClassifyReactEntry(string title, string? section)
    {
        if (title.StartsWith("use", StringComparison.Ordinal) && title.Length > 3 && char.IsUpper(title[3]))
        {
            return KeywordCategory.Hook;
        }

        if (title.StartsWith('<') || (title.Length > 0 && char.IsUpper(title[0]) && !title.Contains(' ')))
        {
            return KeywordCategory.Component;
        }

        if (title.Contains(' ') || title.Contains('/'))
        {
            // 「Rules of React」「Directives」などの読み物ページは定義として持たない
            return null;
        }

        return KeywordCategory.Api;
    }

    private static string DescribeReactSection(string section) => section switch
    {
        "Hooks" => "フック",
        "Components" => "コンポーネント",
        "APIs" => "API",
        "Client APIs" => "ブラウザー側の API",
        "Server APIs" => "サーバー側の API",
        "Static APIs" => "静的生成の API",
        "Directives" => "ディレクティブ",
        _ => section,
    };

    /* ==================================================================
       Vue: API ページ（Markdown の見出し）
       ================================================================== */

    /// <summary>
    /// Vue 公式ドキュメントの API ページから、見出し（## 名前 {#anchor}）を取り出す。
    /// reactivity-core.md / composition-api-lifecycle.md / built-in-directives.md /
    /// built-in-components.md のいずれも同じ形。
    /// </summary>
    public static List<LanguageKeyword> ParseVueApi(string content, string sourceKey, string pageUrl)
    {
        var results = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return results;
        }

        var lines = content.Replace("\r\n", "\n").Split('\n');
        var docBase = BuildVueDocUrl(pageUrl);

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd();
            if (!line.StartsWith("## ", StringComparison.Ordinal))
            {
                continue;
            }

            var anchorMatch = Regex.Match(line, @"\{#(?<anchor>[^}]+)\}");
            var anchor = anchorMatch.Success ? anchorMatch.Groups["anchor"].Value : null;

            var name = line[3..];
            name = Regex.Replace(name, @"\{#[^}]+\}", string.Empty);

            // <sup class="vt-badge" /> のような印だけを外す。
            // <Transition> は名前そのものなので、タグを一律に消してはいけない
            name = Regex.Replace(name, @"<sup\b[^>]*>.*?</sup>", string.Empty);
            name = Regex.Replace(name, @"<sup\b[^>]*/?>", string.Empty);
            name = name.Replace("`", string.Empty).Trim();
            if (name.Length == 0 || name.Length > 60)
            {
                continue;
            }

            // 見出しの下の最初の説明文を拾う
            string? detail = null;
            for (var k = i + 1; k < lines.Length && k < i + 8; k++)
            {
                var text = lines[k].Trim();
                if (text.Length == 0 || text.StartsWith("##", StringComparison.Ordinal))
                {
                    continue;
                }

                if (text.StartsWith('-') || text.StartsWith('>') || text.StartsWith("```", StringComparison.Ordinal)
                    || text.StartsWith(':') || text.StartsWith('<'))
                {
                    break;
                }

                detail = CleanInline(text);
                break;
            }

            results.Add(new LanguageKeyword
            {
                Keyword = name,
                Category = ClassifyVueEntry(name),
                Detail = Truncate(detail ?? "Vue の API", 200),
                DocUrl = anchor is null ? docBase : $"{docBase}#{anchor}",
                SourceKey = sourceKey,
                Tech = DefinitionTech.Vue,
            });
        }

        return Deduplicate(results);
    }

    private static KeywordCategory ClassifyVueEntry(string name)
    {
        if (name.StartsWith("v-", StringComparison.Ordinal))
        {
            return KeywordCategory.Directive;
        }

        if (name.StartsWith('<'))
        {
            return KeywordCategory.Component;
        }

        return KeywordCategory.Api;
    }

    /// <summary>raw の URL（src/api/xxx.md）を、読み手が開ける公式ページの URL に直す。</summary>
    private static string BuildVueDocUrl(string rawUrl)
    {
        var match = Regex.Match(rawUrl, @"/src/api/(?<page>[^/]+)\.md$");
        return match.Success
            ? $"https://ja.vuejs.org/api/{match.Groups["page"].Value}.html"
            : "https://ja.vuejs.org/api/";
    }

    /* ==================================================================
       共通の小道具
       ================================================================== */

    /// <summary>箇条書き 1 件から「名前」と「公式ページの URL」を取り出す。</summary>
    internal static (string? Name, string? Url) ExtractNameAndUrl(string item)
    {
        // `as` ([`import * as ns from "mod"`](...)) のように、
        // 後ろの説明にリンクが入っている場合があるので、先頭が `name` の形ならそれを採る
        var leading = Regex.Match(item, @"^`(?<text>[^`]+)`");
        if (leading.Success)
        {
            return (CleanInline(leading.Groups["text"].Value), null);
        }

        // {{jsxref("Statements/break", "break")}} / {{jsxref("delete")}}
        var jsxref = Regex.Match(item, @"\{\{\s*jsxref\s*\(\s*""(?<first>[^""]+)""(?:\s*,\s*""(?<second>[^""]*)"")?");
        if (jsxref.Success)
        {
            var first = jsxref.Groups["first"].Value;
            var second = jsxref.Groups["second"].Success ? jsxref.Groups["second"].Value : null;
            var name = string.IsNullOrWhiteSpace(second) ? first.Split('/').Last() : second!;
            return (CleanInline(name), $"{MdnJsReference}/{first}");
        }

        // [`extends`](/en-US/docs/…) / [Property accessors](/en-US/docs/…)
        var link = Regex.Match(item, @"\[(?<text>[^\]]+)\]\((?<url>[^)]+)\)");
        if (link.Success)
        {
            var text = CleanInline(link.Groups["text"].Value);
            var url = link.Groups["url"].Value;

            // 同じページ内へのリンク（#boolean_literal）は、単独では開けないので持たない
            if (url.StartsWith('#'))
            {
                return (text, null);
            }

            return (text, url.StartsWith('/') ? MdnBase + url : url);
        }

        // `enum`
        var code = Regex.Match(item, @"^`(?<text>[^`]+)`");
        if (code.Success)
        {
            return (CleanInline(code.Groups["text"].Value), null);
        }

        return (null, null);
    }

    /// <summary>識別子として使える語か（説明文の断片を拾わないための番人）。</summary>
    internal static bool IsIdentifierLike(string name) =>
        Regex.IsMatch(name, @"^[A-Za-z_$][A-Za-z0-9_$]*$") && name.Length <= 30;

    /// <summary>Markdown の飾りと HTML 実体参照を落とす。</summary>
    internal static string CleanInline(string text)
    {
        var result = text.Replace("`", string.Empty).Replace("**", string.Empty);

        // 説明文の中のリンク（[getter function](https://…)）は、文字だけ残す
        result = MarkdownLink.Replace(result, "${text}");
        result = Regex.Replace(result, @"\{\{\s*[A-Za-z_]+\s*\(\s*""(?<text>[^""]*)""[^}]*\}\}", "${text}");
        result = Regex.Replace(result, @"<[^>]+>", string.Empty);
        result = result
            .Replace("&#43;", "+")
            .Replace("&#45;", "-")
            .Replace("&lt;", "<")
            .Replace("&gt;", ">")
            .Replace("&amp;", "&")
            .Replace("&nbsp;", " ")
            .Replace("&#8209;", "-");
        result = Regex.Replace(result, @"&#(\d+);", m =>
            int.TryParse(m.Groups[1].Value, out var code) ? ((char)code).ToString() : m.Value);
        return result.Trim();
    }

    private static readonly Regex MarkdownLink = new(@"\[(?<text>[^\]]*)\]\([^)]*\)", RegexOptions.Compiled);

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max];

    private static List<LanguageKeyword> Deduplicate(IEnumerable<LanguageKeyword> keywords) =>
        keywords
            .GroupBy(k => k.Key, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(k => k.Category)
            .ThenBy(k => k.Keyword, StringComparer.Ordinal)
            .ToList();
}
