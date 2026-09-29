using SourceTutor.Core.Analysis;
using SourceTutor.Core.Definitions;
using SourceTutor.Core.Models;
using SourceTutor.Core.Repositories;

namespace SourceTutor.Core.Services;

/// <summary>
/// C# の言語定義を Microsoft 公式から取り込む。
///
/// 流れは「取得 → 解析 → 差分の提示 → （ボタンで）反映」の 2 段階。
/// いきなり書き換えず差分を見せるのは、公式側の記事構成が変わったときに
/// おかしな内容で上書きしてしまわないようにするため。
/// </summary>
public sealed class LanguageDefinitionService
{
    private readonly LanguageDefinitionRepository _definitions;
    private readonly MasterRepository _master;
    private readonly Func<int, string, IDefinitionDownloader> _downloaderFactory;

    public LanguageDefinitionService(LanguageDefinitionRepository definitions, MasterRepository master,
        Func<int, string, IDefinitionDownloader>? downloaderFactory = null)
    {
        _definitions = definitions;
        _master = master;
        _downloaderFactory = downloaderFactory
                             ?? ((timeout, userAgent) => new HttpDefinitionDownloader(timeout, userAgent));
    }

    public List<DefinitionSource> GetSources() => _definitions.GetSources();

    public List<LanguageKeyword> GetKeywords() => _definitions.GetKeywords();

    public List<LanguageFeature> GetFeatures() => _definitions.GetFeatures();

    public List<(DateTime UpdatedAt, string SourceKey, int Added, int Changed, int Removed, string? Message)>
        GetUpdateLogs(int maxRows = 100) => _definitions.GetUpdateLogs(maxRows);

    /// <summary>公式から取得して、いまの定義との差分を作る。データベースはまだ書き換えない。</summary>
    public async Task<DefinitionUpdatePlan> FetchAsync(IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var plan = new DefinitionUpdatePlan();
        var sources = _definitions.GetSources(onlyEnabled: true);
        if (sources.Count == 0)
        {
            return plan;
        }

        var settings = LoadSettingsSafely();
        var timeout = MasterRepository.GetInt(settings, "definition.timeout_seconds", 60);
        var userAgent = settings.TryGetValue("definition.user_agent", out var agent) && !string.IsNullOrWhiteSpace(agent)
            ? agent!
            : "SourceTutor/1.0 (+definition-updater)";

        var downloader = _downloaderFactory(timeout, userAgent);
        try
        {
            foreach (var source in sources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report($"取得中: {source.Title}");
                plan.Results.Add(await FetchOneAsync(downloader, source, plan, cancellationToken));
            }
        }
        finally
        {
            if (downloader is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        progress?.Report("いまの定義と突き合わせています…");
        BuildChanges(plan);
        BuildUnknownToParser(plan);

        progress?.Report(plan.HasChanges ? $"差分あり: {plan.Summary}" : "差分はありません");
        return plan;
    }

    private async Task<DefinitionFetchResult> FetchOneAsync(IDefinitionDownloader downloader, DefinitionSource source,
        DefinitionUpdatePlan plan, CancellationToken cancellationToken)
    {
        try
        {
            var content = await downloader.DownloadAsync(source.Url, cancellationToken);
            if (string.IsNullOrWhiteSpace(content))
            {
                return new DefinitionFetchResult { Source = source, Succeeded = false, Error = "中身が空でした。" };
            }

            var hash = HttpDefinitionDownloader.ComputeHash(content);
            var documentDate = MicrosoftDocsParser.ParseDocumentDate(content);

            var result = new DefinitionFetchResult
            {
                Source = source,
                Succeeded = true,
                ContentHash = hash,
                DocumentUpdatedOn = documentDate,
                ByteCount = content.Length,
                Unchanged = string.Equals(hash, source.LastContentHash, StringComparison.OrdinalIgnoreCase),
            };

            Parse(source, content, result);

            if (result.ItemCount == 0)
            {
                // 取れたのに 0 件なら、記事の構成が変わった可能性が高い。書き換えずに知らせる
                return new DefinitionFetchResult
                {
                    Source = source,
                    Succeeded = false,
                    ContentHash = hash,
                    DocumentUpdatedOn = documentDate,
                    ByteCount = content.Length,
                    Error = "取得できましたが、解析結果が 0 件でした。公式の記事構成が変わった可能性があります。",
                };
            }

            plan.Keywords.AddRange(result.Keywords);
            plan.Features.AddRange(result.Features);
            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new DefinitionFetchResult { Source = source, Succeeded = false, Error = ex.Message };
        }
    }

    /// <summary>
    /// 取得した本文を、取得元の「技術」と「種別」に合わせて解析する。
    /// C# は Microsoft のドキュメント、JavaScript 側は MDN / TC39 / Node.js / React / Vue の原典。
    /// </summary>
    private static void Parse(DefinitionSource source, string content, DefinitionFetchResult result)
    {
        switch (source.Tech)
        {
            case DefinitionTech.CSharp:
                switch (source.Kind)
                {
                    case DefinitionSourceKind.Keywords:
                        result.Keywords.AddRange(MicrosoftDocsParser.ParseKeywords(content, source.SourceKey));
                        break;
                    case DefinitionSourceKind.Operators:
                        result.Keywords.AddRange(MicrosoftDocsParser.ParseOperators(content, source.SourceKey));
                        break;
                    case DefinitionSourceKind.VersionHistory:
                        result.Features.AddRange(MicrosoftDocsParser.ParseVersionHistory(content, source.SourceKey));
                        break;
                }

                break;

            case DefinitionTech.JavaScript:
                switch (source.Kind)
                {
                    case DefinitionSourceKind.Keywords:
                        result.Keywords.AddRange(JsDocsParser.ParseKeywords(content, source.SourceKey));
                        break;
                    case DefinitionSourceKind.Operators:
                        result.Keywords.AddRange(JsDocsParser.ParseOperators(content, source.SourceKey));
                        break;
                    case DefinitionSourceKind.VersionHistory:
                        result.Features.AddRange(JsDocsParser.ParseVersionHistory(content, source.SourceKey));
                        break;
                }

                break;

            case DefinitionTech.Node:
                if (source.Kind == DefinitionSourceKind.VersionHistory)
                {
                    result.Features.AddRange(JsDocsParser.ParseNodeReleases(content, source.SourceKey));
                }
                else
                {
                    result.Keywords.AddRange(JsDocsParser.ParseNodeModules(content, source.SourceKey));
                }

                break;

            case DefinitionTech.React:
                result.Keywords.AddRange(JsDocsParser.ParseReactApi(content, source.SourceKey));
                break;

            case DefinitionTech.Vue:
                result.Keywords.AddRange(JsDocsParser.ParseVueApi(content, source.SourceKey, source.Url));
                break;

            case DefinitionTech.AspNet:
                switch (source.Kind)
                {
                    case DefinitionSourceKind.Keywords:
                        result.Keywords.AddRange(AspNetDocsParser.ParseRazorDirectives(content, source.SourceKey));
                        break;
                    case DefinitionSourceKind.VersionHistory:
                        result.Features.AddRange(AspNetDocsParser.ParseReleases(content, source.SourceKey));
                        break;
                    default:
                        // API 一覧は「タグヘルパー」と「ミドルウェア」の 2 種類。取得元の URL で見分ける
                        result.Keywords.AddRange(
                            source.Url.Contains("middleware", StringComparison.OrdinalIgnoreCase)
                                ? AspNetDocsParser.ParseMiddleware(content, source.SourceKey)
                                : AspNetDocsParser.ParseTagHelpers(content, source.SourceKey));
                        break;
                }

                break;
        }
    }

    /// <summary>いまの定義と取得した定義を突き合わせて、追加・変更・削除を並べる。</summary>
    private void BuildChanges(DefinitionUpdatePlan plan)
    {
        var succeeded = plan.Results.Where(r => r.Succeeded).Select(r => r.Source.SourceKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (succeeded.Count == 0)
        {
            return;
        }

        var currentKeywords = _definitions.GetKeywords()
            .Where(k => succeeded.Contains(k.SourceKey))
            .ToDictionary(k => k.Key, StringComparer.Ordinal);
        var currentFeatures = _definitions.GetFeatures()
            .Where(f => succeeded.Contains(f.SourceKey))
            .ToDictionary(f => f.Key, StringComparer.Ordinal);

        foreach (var keyword in plan.Keywords)
        {
            if (!currentKeywords.TryGetValue(keyword.Key, out var before))
            {
                plan.Changes.Add(new DefinitionChange
                {
                    Kind = DefinitionChangeKind.Added,
                    ItemType = keyword.CategoryLabel,
                    Name = keyword.Keyword,
                    After = DescribeKeyword(keyword),
                    SourceKey = keyword.SourceKey,
                });
                continue;
            }

            var beforeText = DescribeKeyword(before);
            var afterText = DescribeKeyword(keyword);
            if (!string.Equals(beforeText, afterText, StringComparison.Ordinal))
            {
                plan.Changes.Add(new DefinitionChange
                {
                    Kind = DefinitionChangeKind.Changed,
                    ItemType = keyword.CategoryLabel,
                    Name = keyword.Keyword,
                    Before = beforeText,
                    After = afterText,
                    SourceKey = keyword.SourceKey,
                });
            }
        }

        var newKeywordKeys = plan.Keywords.Select(k => k.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var removed in currentKeywords.Values.Where(k => !newKeywordKeys.Contains(k.Key)))
        {
            plan.Changes.Add(new DefinitionChange
            {
                Kind = DefinitionChangeKind.Removed,
                ItemType = removed.CategoryLabel,
                Name = removed.Keyword,
                Before = DescribeKeyword(removed),
                SourceKey = removed.SourceKey,
            });
        }

        foreach (var feature in plan.Features)
        {
            if (!currentFeatures.TryGetValue(feature.Key, out var before))
            {
                plan.Changes.Add(new DefinitionChange
                {
                    Kind = DefinitionChangeKind.Added,
                    ItemType = "機能",
                    Name = DescribeFeature(feature),
                    After = feature.Description,
                    SourceKey = feature.SourceKey,
                });
                continue;
            }

            if (!string.Equals(before.Description, feature.Description, StringComparison.Ordinal))
            {
                plan.Changes.Add(new DefinitionChange
                {
                    Kind = DefinitionChangeKind.Changed,
                    ItemType = "機能",
                    Name = DescribeFeature(feature),
                    Before = before.Description,
                    After = feature.Description,
                    SourceKey = feature.SourceKey,
                });
            }
        }

        var newFeatureKeys = plan.Features.Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var removed in currentFeatures.Values.Where(f => !newFeatureKeys.Contains(f.Key)))
        {
            plan.Changes.Add(new DefinitionChange
            {
                Kind = DefinitionChangeKind.Removed,
                ItemType = "機能",
                Name = DescribeFeature(removed),
                Before = removed.Description,
                SourceKey = removed.SourceKey,
            });
        }
    }

    /// <summary>差分一覧に出す機能の表示名（技術ごとに頭を変える）。</summary>
    private static string DescribeFeature(LanguageFeature feature) =>
        feature.FeatureName.StartsWith(feature.TechLabel, StringComparison.Ordinal)
            ? feature.FeatureName
            : $"{feature.TechLabel} {feature.Version} {feature.FeatureName}";

    /// <summary>解析器がまだ知らないキーワードを拾う（＝仕様追従が要るかもしれない箇所）。</summary>
    private static void BuildUnknownToParser(DefinitionUpdatePlan plan)
    {
        foreach (var keyword in plan.Keywords
                     .Where(k => k.Category is KeywordCategory.Reserved or KeywordCategory.Contextual
                         || (k.Tech == DefinitionTech.AspNet && k.Category == KeywordCategory.Directive))
                     .Where(IsUnknownToParser)
                     .OrderBy(k => k.Tech)
                     .ThenBy(k => k.Keyword, StringComparer.Ordinal))
        {
            plan.UnknownToParser.Add(keyword);
        }
    }

    /// <summary>
    /// その語を、このアプリの解析器が把握しているか。
    /// C# と JavaScript は自作パーサーがあるので、そこに無い語は「追従が要るかもしれない」と出す。
    /// フレームワークの API（React / Vue）や Node.js のモジュールは、解析器の知識とは無関係なので対象外。
    /// </summary>
    private static bool IsUnknownToParser(LanguageKeyword keyword) => keyword.Tech switch
    {
        DefinitionTech.CSharp => !CSharpParser.ReviewedKeywords.Contains(keyword.Keyword),
        DefinitionTech.JavaScript => !JavaScriptParser.ReviewedKeywords.Contains(keyword.Keyword),
        // Razor は @page のように @ 付きで載り、@bind:culture のような修飾子つきもある
        DefinitionTech.AspNet => keyword.Category == KeywordCategory.Directive
                                 && !RazorParser.IsKnownDirective(keyword.Keyword),
        _ => false,
    };

    internal static string DescribeKeyword(LanguageKeyword keyword)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(keyword.Detail))
        {
            parts.Add(keyword.Detail!);
        }

        return parts.Count == 0 ? keyword.CategoryLabel : string.Join(" / ", parts);
    }

    /// <summary>差分を反映する。取得に失敗した取得元の分は触らない。</summary>
    public int Apply(DefinitionUpdatePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.AnySucceeded)
        {
            return 0;
        }

        var succeeded = plan.Results.Where(r => r.Succeeded).ToList();
        var keys = succeeded.Select(r => r.Source.SourceKey).ToList();

        _definitions.Replace(keys, plan.Keywords, plan.Features);

        foreach (var result in succeeded)
        {
            var source = result.Source;
            source.LastFetchedAt = DateTime.Now;
            source.LastStatus = result.StatusText;
            source.LastContentHash = result.ContentHash;
            source.DocumentUpdatedOn = result.DocumentUpdatedOn;
            _definitions.UpdateSourceStatus(source);

            var changes = plan.Changes.Where(c =>
                string.Equals(c.SourceKey, source.SourceKey, StringComparison.OrdinalIgnoreCase)).ToList();
            _definitions.AddUpdateLog(source.SourceKey,
                changes.Count(c => c.Kind == DefinitionChangeKind.Added),
                changes.Count(c => c.Kind == DefinitionChangeKind.Changed),
                changes.Count(c => c.Kind == DefinitionChangeKind.Removed),
                $"{result.StatusText}／公式の更新日 {result.DocumentUpdatedOn ?? "不明"}");
        }

        // 失敗した取得元は、状態だけ残して中身は保つ
        foreach (var failed in plan.Results.Where(r => !r.Succeeded))
        {
            var source = failed.Source;
            source.LastFetchedAt = DateTime.Now;
            source.LastStatus = failed.StatusText;
            _definitions.UpdateSourceStatus(source);
        }

        return plan.Changes.Count;
    }

    private Dictionary<string, string?> LoadSettingsSafely()
    {
        try
        {
            return _master.GetSettings();
        }
        catch (Exception)
        {
            return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
