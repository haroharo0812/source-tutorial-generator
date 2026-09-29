using System.Text.RegularExpressions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Definitions;

/// <summary>
/// Microsoft 公式ドキュメント（dotnet/docs・dotnet/csharplang の Markdown 原典）から、
/// C# の言語定義を取り出す。
///
/// learn.microsoft.com の HTML ではなく、その元になっている Markdown を読む。
/// HTML はテンプレートが変わると壊れやすいが、Markdown は記事の構造そのものなので安定している。
/// </summary>
public static class MicrosoftDocsParser
{
    /// <summary>
    /// 記事の中の [`名前`](リンク) を拾う。
    /// 「[`partial` (type)](partial-type.md)」のように、バッククォートの後ろに注記が付く形もあるので、
    /// 閉じ括弧までを注記として受け取る（これを許さないと partial・where・when を取りこぼす）。
    /// </summary>
    private static readonly Regex LinkedCodeRegex =
        new(@"\[`(?<name>[^`]+)`(?<qualifier>[^\]]*)\]\((?<url>[^)]+)\)", RegexOptions.Compiled);

    /// <summary>Markdown 先頭の ms.date（公式ドキュメントの更新日）。</summary>
    private static readonly Regex DocDateRegex =
        new(@"(?m)^ms\.date:\s*""?(?<date>[^""\r\n]+)""?\s*$", RegexOptions.Compiled);

    /// <summary>「## Contextual keywords」の見出しで、前半（予約語）と後半（文脈キーワード）に割る。</summary>
    private static readonly Regex ContextualHeadingRegex =
        new(@"(?m)^##\s+Contextual keywords\s*$", RegexOptions.Compiled);

    /// <summary>バージョン履歴の見出し。「# C# 14.0 - .NET 10 and …」または「# [C# 7.2](url) - …」。</summary>
    private static readonly Regex VersionHeadingRegex =
        new(@"(?m)^#\s+(?:\[)?C#\s*(?<version>[0-9]+(?:\.[0-9]+)?)(?:\]\([^)]*\))?\s*(?<label>.*)$",
            RegexOptions.Compiled);

    /// <summary>機能の箇条書き。「- [名前](url): 説明」。</summary>
    private static readonly Regex FeatureRegex =
        new(@"(?m)^\s*[-*]\s+\[(?<name>[^\]]+)\]\((?<url>[^)]*)\)\s*(?::\s*(?<description>.*))?$",
            RegexOptions.Compiled);

    /// <summary>公式ドキュメントの更新日（ms.date）。無ければ null。</summary>
    public static string? ParseDocumentDate(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return null;
        }

        var match = DocDateRegex.Match(markdown);
        return match.Success ? match.Groups["date"].Value.Trim() : null;
    }

    /// <summary>
    /// キーワードの記事を読む。
    /// 「## Contextual keywords」より前が予約語、後ろが文脈キーワード。
    /// </summary>
    public static List<LanguageKeyword> ParseKeywords(string markdown, string sourceKey = "csharp-keywords")
    {
        var result = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return result;
        }

        var body = StripFrontMatter(markdown);
        var split = ContextualHeadingRegex.Split(body);
        var reserved = split[0];
        var contextual = split.Length > 1 ? string.Join("\n", split.Skip(1)) : string.Empty;

        Collect(reserved, KeywordCategory.Reserved);
        Collect(contextual, KeywordCategory.Contextual);
        return result;

        void Collect(string section, KeywordCategory category)
        {
            // 同じキーワードが複数行に出ることがある（partial は type と member の 2 行）。
            // 先に出たものを残し、注記だけを足していく
            var byName = new Dictionary<string, LanguageKeyword>(StringComparer.Ordinal);
            foreach (var match in LinkedCodeRegex.Matches(section).Cast<Match>())
            {
                var name = match.Groups["name"].Value.Trim();
                if (!IsKeywordLike(name))
                {
                    continue;
                }

                var qualifier = CleanMarkdown(match.Groups["qualifier"].Value).Trim('(', ')', ' ');

                if (byName.TryGetValue(name, out var existing))
                {
                    if (qualifier.Length > 0 && !string.IsNullOrEmpty(existing.Detail)
                        && !existing.Detail.Contains(qualifier, StringComparison.OrdinalIgnoreCase))
                    {
                        existing.Detail = $"{existing.Detail} / {qualifier}";
                    }
                    else if (qualifier.Length > 0 && string.IsNullOrEmpty(existing.Detail))
                    {
                        existing.Detail = qualifier;
                    }

                    continue;
                }

                var keyword = new LanguageKeyword
                {
                    Keyword = name,
                    Category = category,
                    Detail = qualifier.Length == 0 ? null : qualifier,
                    DocUrl = ToAbsoluteDocUrl(match.Groups["url"].Value,
                        "https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/"),
                    SourceKey = sourceKey,
                };
                byName[name] = keyword;
                result.Add(keyword);
            }
        }
    }

    /// <summary>
    /// 演算子の記事から、優先順位表を読む。
    /// 「| 演算子の並び | 分類 |」の 2 列の表になっている。
    /// </summary>
    public static List<LanguageKeyword> ParseOperators(string markdown, string sourceKey = "csharp-operators")
    {
        var result = new List<LanguageKeyword>();
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var text = line.Trim();
            if (!text.StartsWith('|') || text.Contains("---"))
            {
                continue;
            }

            var columns = text.Trim('|').Split('|');
            if (columns.Length < 2)
            {
                continue;
            }

            var operators = columns[0];
            var category = CleanMarkdown(columns[1]);
            if (category.Equals("Category or name", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var name in ExtractCodeSpans(operators))
            {
                if (!seen.Add(name))
                {
                    continue;
                }

                result.Add(new LanguageKeyword
                {
                    Keyword = name,
                    Category = KeywordCategory.Operator,
                    Detail = category,
                    DocUrl = "https://learn.microsoft.com/dotnet/csharp/language-reference/operators/",
                    SourceKey = sourceKey,
                });
            }
        }

        return result;
    }

    /// <summary>
    /// 言語バージョン履歴を読む。
    /// 「# C# 14.0 - .NET 10 …」の見出しごとに、「- [機能名](url): 説明」を集める。
    /// </summary>
    public static List<LanguageFeature> ParseVersionHistory(string markdown, string sourceKey = "csharp-versions")
    {
        var result = new List<LanguageFeature>();
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return result;
        }

        var text = markdown.Replace("\r\n", "\n");
        var headings = VersionHeadingRegex.Matches(text).Cast<Match>().ToList();

        for (var i = 0; i < headings.Count; i++)
        {
            var heading = headings[i];
            var start = heading.Index + heading.Length;
            var end = i + 1 < headings.Count ? headings[i + 1].Index : text.Length;
            var section = text[start..end];

            var version = heading.Groups["version"].Value.Trim();
            var label = ("C# " + version + " " + heading.Groups["label"].Value).Trim();

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var feature in FeatureRegex.Matches(section).Cast<Match>())
            {
                var name = CleanMarkdown(feature.Groups["name"].Value);
                if (name.Length == 0 || !seen.Add(name))
                {
                    continue;
                }

                var description = CleanMarkdown(feature.Groups["description"].Value);
                var keywords = ExtractCodeSpans(feature.Groups["name"].Value + " " + feature.Groups["description"].Value)
                    .Where(IsKeywordLike)
                    .Distinct(StringComparer.Ordinal)
                    .Take(12)
                    .ToList();

                result.Add(new LanguageFeature
                {
                    Version = version,
                    VersionLabel = Truncate(label, 200),
                    FeatureName = Truncate(name, 300)!,
                    Description = Truncate(description, 1200),
                    DocUrl = Truncate(feature.Groups["url"].Value.Trim(), 600),
                    Keywords = keywords.Count == 0 ? null : Truncate(string.Join(", ", keywords), 400),
                    SourceKey = sourceKey,
                });
            }
        }

        return result;
    }

    /// <summary>--- で囲まれた先頭のメタデータを外す。</summary>
    internal static string StripFrontMatter(string markdown)
    {
        var text = markdown.Replace("\r\n", "\n");
        if (!text.StartsWith("---\n", StringComparison.Ordinal))
        {
            return text;
        }

        var end = text.IndexOf("\n---", 3, StringComparison.Ordinal);
        return end < 0 ? text : text[(end + 4)..];
    }

    /// <summary>`x` と &lt;code&gt;x&lt;/code&gt; の中身を取り出す（HTML 実体参照も戻す）。</summary>
    internal static List<string> ExtractCodeSpans(string text)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            return result;
        }

        foreach (var match in Regex.Matches(text, @"<code>(?<value>.*?)</code>").Cast<Match>())
        {
            var value = DecodeEntities(match.Groups["value"].Value).Trim();
            if (value.Length > 0)
            {
                result.Add(value);
            }
        }

        var withoutHtml = Regex.Replace(text, @"<code>.*?</code>", " ");
        foreach (var match in Regex.Matches(withoutHtml, @"`(?<value>[^`]+)`").Cast<Match>())
        {
            var value = DecodeEntities(match.Groups["value"].Value).Trim();
            if (value.Length > 0)
            {
                result.Add(value);
            }
        }

        return result;
    }

    /// <summary>&amp;#43; のような 10 進の実体参照を文字に戻す。</summary>
    internal static string DecodeEntities(string text) =>
        Regex.Replace(text, @"&#(?<code>\d+);",
            m => ((char)int.Parse(m.Groups["code"].Value)).ToString());

    /// <summary>リンクや装飾を落として、素の文にする。</summary>
    internal static string CleanMarkdown(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var result = DecodeEntities(text);
        result = Regex.Replace(result, @"<code>(.*?)</code>", "$1");
        result = Regex.Replace(result, @"\[([^\]]+)\]\([^)]*\)", "$1");
        result = result.Replace("`", string.Empty).Replace("**", string.Empty);
        result = Regex.Replace(result, @"\s+", " ");
        return result.Trim().TrimEnd('.', ' ');
    }

    /// <summary>キーワードらしい文字列か（演算子の形も許す）。</summary>
    internal static bool IsKeywordLike(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 40)
        {
            return false;
        }

        // 英小文字と _ だけで書かれていれば、C# のキーワードとみなす
        return value.All(c => char.IsLower(c) || c == '_');
    }

    /// <summary>相対リンクを learn.microsoft.com の URL に直す。</summary>
    internal static string ToAbsoluteDocUrl(string url, string baseUrl)
    {
        var text = url.Trim();
        if (text.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return text;
        }

        // ../operators/is.md#... → ベース URL からの相対として組み立てる
        try
        {
            var combined = new Uri(new Uri(baseUrl), text).ToString();
            return combined.Replace(".md", string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        catch (UriFormatException)
        {
            return baseUrl;
        }
    }

    private static string? Truncate(string? text, int maxLength) =>
        string.IsNullOrEmpty(text) ? null : text.Length <= maxLength ? text : text[..maxLength];
}
