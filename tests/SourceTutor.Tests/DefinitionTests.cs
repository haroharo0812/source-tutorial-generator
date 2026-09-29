using SourceTutor.Core.Analysis;
using SourceTutor.Core.Definitions;
using SourceTutor.Core.Models;
using SourceTutor.Core.Repositories;
using SourceTutor.Core.Services;

namespace SourceTutor.Tests;

public class MicrosoftDocsParserTests
{
    [Fact]
    public void 公式ドキュメントの更新日を読む()
    {
        Assert.Equal("06/05/2026", MicrosoftDocsParser.ParseDocumentDate(DefinitionFixtures.KeywordsMarkdown));
        Assert.Equal("01/20/2026", MicrosoftDocsParser.ParseDocumentDate(DefinitionFixtures.OperatorsMarkdown));
        Assert.Null(MicrosoftDocsParser.ParseDocumentDate(DefinitionFixtures.VersionHistoryMarkdown));
    }

    [Fact]
    public void 予約語と文脈キーワードを見出しで分ける()
    {
        var keywords = MicrosoftDocsParser.ParseKeywords(DefinitionFixtures.KeywordsMarkdown);

        var reserved = keywords.Where(k => k.Category == KeywordCategory.Reserved).Select(k => k.Keyword).ToList();
        var contextual = keywords.Where(k => k.Category == KeywordCategory.Contextual).Select(k => k.Keyword).ToList();

        Assert.Contains("abstract", reserved);
        Assert.Contains("static", reserved);
        Assert.Contains("void", reserved);
        Assert.DoesNotContain("async", reserved);

        Assert.Contains("async", contextual);
        Assert.Contains("field", contextual);
        Assert.Contains("record", contextual);
        Assert.DoesNotContain("abstract", contextual);
    }

    [Fact]
    public void 注記つきのキーワードも取りこぼさない()
    {
        var keywords = MicrosoftDocsParser.ParseKeywords(DefinitionFixtures.KeywordsMarkdown);

        // 「[`partial` (type)](...)」の形。注記を許さないと partial・where・when が丸ごと抜ける
        Assert.Contains(keywords, k => k.Keyword == "partial");
        Assert.Contains(keywords, k => k.Keyword == "where");
        Assert.Contains(keywords, k => k.Keyword == "when");
    }

    [Fact]
    public void 同じ語が複数行に出たら注記をまとめる()
    {
        var keywords = MicrosoftDocsParser.ParseKeywords(DefinitionFixtures.KeywordsMarkdown);

        var partial = Assert.Single(keywords, k => k.Keyword == "partial");
        Assert.Contains("type", partial.Detail);
        Assert.Contains("member", partial.Detail);

        var where = Assert.Single(keywords, k => k.Keyword == "where");
        Assert.Contains("generic type constraint", where.Detail);
        Assert.Contains("query clause", where.Detail);
    }

    [Fact]
    public void 本文の説明に出てくる語を拾わない()
    {
        var keywords = MicrosoftDocsParser.ParseKeywords(DefinitionFixtures.KeywordsMarkdown);

        // 「such as `partial` and `where`」はリンクではないので、そこからは作らない（重複しない）
        Assert.Equal(1, keywords.Count(k => k.Keyword == "partial"));
        Assert.Equal(1, keywords.Count(k => k.Keyword == "where"));
    }

    [Fact]
    public void 相対リンクを公式サイトのURLに直す()
    {
        var keywords = MicrosoftDocsParser.ParseKeywords(DefinitionFixtures.KeywordsMarkdown);

        var abstractKeyword = Assert.Single(keywords, k => k.Keyword == "abstract");
        Assert.StartsWith("https://learn.microsoft.com/", abstractKeyword.DocUrl);
        Assert.DoesNotContain(".md", abstractKeyword.DocUrl);
    }

    [Fact]
    public void 演算子を優先順位の分類つきで読む()
    {
        var operators = MicrosoftDocsParser.ParseOperators(DefinitionFixtures.OperatorsMarkdown);

        Assert.All(operators, o => Assert.Equal(KeywordCategory.Operator, o.Category));
        Assert.Contains(operators, o => o.Keyword == "x.y" && o.Detail == "Primary");
        Assert.Contains(operators, o => o.Keyword == "x * y" && o.Detail == "Multiplicative");
        Assert.DoesNotContain(operators, o => o.Keyword == "Operators");
    }

    [Fact]
    public void HTML実体参照の演算子も戻す()
    {
        var operators = MicrosoftDocsParser.ParseOperators(DefinitionFixtures.OperatorsMarkdown);

        Assert.Contains(operators, o => o.Keyword == "+x");
        Assert.Contains(operators, o => o.Keyword == "!x");
    }

    [Fact]
    public void 言語バージョンごとの機能を読む()
    {
        var features = MicrosoftDocsParser.ParseVersionHistory(DefinitionFixtures.VersionHistoryMarkdown);

        Assert.Equal(new[] { "14.0", "14.0", "11.0", "11.0", "7.0" }, features.Select(f => f.Version));
        Assert.Contains(features, f => f.FeatureName == "Extension methods and properties" && f.Version == "14.0");
        Assert.Contains(features, f => f.FeatureName.Contains("required") && f.Version == "11.0");
    }

    [Fact]
    public void リンク形式の見出しからも版を読む()
    {
        var features = MicrosoftDocsParser.ParseVersionHistory(DefinitionFixtures.VersionHistoryMarkdown);

        var old = Assert.Single(features, f => f.Version == "7.0");
        Assert.Equal("Out variables", old.FeatureName);
        Assert.Contains("Visual Studio 2017", old.VersionLabel);
    }

    [Fact]
    public void 機能の説明とリンクを持つ()
    {
        var features = MicrosoftDocsParser.ParseVersionHistory(DefinitionFixtures.VersionHistoryMarkdown);

        var field = Assert.Single(features, f => f.Version == "14.0" && f.FeatureName.Contains("field"));
        Assert.Contains("backing field", field.Description);
        Assert.StartsWith("https://github.com/dotnet/csharplang/", field.DocUrl);
        Assert.Contains("field", field.KeywordList);
    }

    [Fact]
    public void 空の入力でも落ちない()
    {
        Assert.Empty(MicrosoftDocsParser.ParseKeywords(string.Empty));
        Assert.Empty(MicrosoftDocsParser.ParseOperators(string.Empty));
        Assert.Empty(MicrosoftDocsParser.ParseVersionHistory(string.Empty));
        Assert.Null(MicrosoftDocsParser.ParseDocumentDate(string.Empty));
    }

    [Fact]
    public void 記事の構成が変わったら0件になる()
    {
        // 見出しも表も無い文書。壊れた結果で上書きしないよう、0 件になることを確かめる
        const string broken = "# Something else\n\nNo tables, no keyword links here.";
        Assert.Empty(MicrosoftDocsParser.ParseKeywords(broken));
        Assert.Empty(MicrosoftDocsParser.ParseOperators(broken));
        Assert.Empty(MicrosoftDocsParser.ParseVersionHistory(broken));
    }

    [Theory]
    [InlineData("abstract", true)]
    [InlineData("partial", true)]
    [InlineData("Primary", false)]
    [InlineData("x.y", false)]
    [InlineData("", false)]
    public void キーワードらしい文字列かを判定する(string value, bool expected)
    {
        Assert.Equal(expected, MicrosoftDocsParser.IsKeywordLike(value));
    }

    [Fact]
    public void 解析器のキーワード表が公式の抜粋を網羅している()
    {
        var keywords = MicrosoftDocsParser.ParseKeywords(DefinitionFixtures.KeywordsMarkdown)
            .Select(k => k.Keyword);

        Assert.All(keywords, k => Assert.Contains(k, CSharpParser.ReviewedKeywords));
    }
}

/// <summary>取得のたびに通信しないよう、用意した文字列を返すだけの取得役。</summary>
internal sealed class FakeDownloader : IDefinitionDownloader
{
    private readonly Dictionary<string, string> _byUrl;
    private readonly HashSet<string> _failing;

    public FakeDownloader(Dictionary<string, string> byUrl, IEnumerable<string>? failingUrls = null)
    {
        _byUrl = byUrl;
        _failing = (failingUrls ?? Array.Empty<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public List<string> RequestedUrls { get; } = new();

    public Task<string> DownloadAsync(string url, CancellationToken cancellationToken = default)
    {
        RequestedUrls.Add(url);
        if (_failing.Contains(url))
        {
            throw new HttpRequestException("接続できません（テスト）。");
        }

        return Task.FromResult(_byUrl.TryGetValue(url, out var value) ? value : string.Empty);
    }
}

[Collection("database")]
public class LanguageDefinitionServiceTests
{
    private readonly DatabaseFixture _fixture;

    public LanguageDefinitionServiceTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private void SkipIfUnavailable() =>
        Assert.True(_fixture.IsAvailable,
            $"SQL Server の SQLEXPRESS インスタンスに接続できません。{_fixture.SkipReason}");

    private const string KeywordUrl =
        "https://raw.githubusercontent.com/dotnet/docs/main/docs/csharp/language-reference/keywords/index.md";

    private const string OperatorUrl =
        "https://raw.githubusercontent.com/dotnet/docs/main/docs/csharp/language-reference/operators/index.md";

    private const string VersionUrl =
        "https://raw.githubusercontent.com/dotnet/csharplang/main/Language-Version-History.md";

    /* JavaScript 側の取得元（m_definition_source に入っている URL と同じもの） */

    private const string JsKeywordUrl =
        "https://raw.githubusercontent.com/mdn/content/main/files/en-us/web/javascript/reference/lexical_grammar/index.md";

    private const string JsOperatorUrl =
        "https://raw.githubusercontent.com/mdn/content/main/files/en-us/web/javascript/reference/operators/index.md";

    private const string JsVersionUrl = "https://raw.githubusercontent.com/tc39/proposals/main/finished-proposals.md";

    private const string NodeModuleUrl = "https://raw.githubusercontent.com/nodejs/node/main/doc/api/index.md";

    private const string NodeReleaseUrl = "https://raw.githubusercontent.com/nodejs/Release/main/README.md";

    private const string ReactApiUrl =
        "https://raw.githubusercontent.com/reactjs/react.dev/main/src/sidebarReference.json";

    private const string VueReactivityUrl =
        "https://raw.githubusercontent.com/vuejs/docs/main/src/api/reactivity-core.md";

    private const string VueLifecycleUrl =
        "https://raw.githubusercontent.com/vuejs/docs/main/src/api/composition-api-lifecycle.md";

    private const string VueDirectiveUrl =
        "https://raw.githubusercontent.com/vuejs/docs/main/src/api/built-in-directives.md";

    private const string VueComponentUrl =
        "https://raw.githubusercontent.com/vuejs/docs/main/src/api/built-in-components.md";

    /* ASP.NET Core 側の取得元 */

    private const string AspNetRazorUrl =
        "https://raw.githubusercontent.com/dotnet/AspNetCore.Docs/main/aspnetcore/mvc/views/razor.md";

    private const string AspNetTagHelperUrl =
        "https://raw.githubusercontent.com/dotnet/AspNetCore.Docs/main/aspnetcore/includes/built-in-TH.md";

    private const string AspNetMiddlewareUrl =
        "https://raw.githubusercontent.com/dotnet/AspNetCore.Docs/main/aspnetcore/fundamentals/middleware/index.md";

    private const string AspNetReleaseUrl =
        "https://raw.githubusercontent.com/dotnet/core/main/release-notes/releases-index.json";

    private static Dictionary<string, string> Documents(string? keywordsOverride = null) => new()
    {
        [KeywordUrl] = keywordsOverride ?? DefinitionFixtures.KeywordsMarkdown,
        [OperatorUrl] = DefinitionFixtures.OperatorsMarkdown,
        [VersionUrl] = DefinitionFixtures.VersionHistoryMarkdown,

        // JavaScript / Node.js / React / Vue も同じ仕組みで取りに行く
        [JsKeywordUrl] = JavaScriptTestData.MdnLexicalGrammar,
        [JsOperatorUrl] = JavaScriptTestData.MdnOperators,
        [JsVersionUrl] = JavaScriptTestData.Tc39Proposals,
        [NodeModuleUrl] = JavaScriptTestData.NodeApiIndex,
        [NodeReleaseUrl] = JavaScriptTestData.NodeReleaseReadme,
        [ReactApiUrl] = JavaScriptTestData.ReactSidebar,
        [VueReactivityUrl] = JavaScriptTestData.VueReactivityPage,
        [VueLifecycleUrl] = JavaScriptTestData.VueLifecyclePage,
        [VueDirectiveUrl] = JavaScriptTestData.VueDirectivesPage,
        [VueComponentUrl] = JavaScriptTestData.VueComponentsPage,

        // ASP.NET Core（Razor の書き方・タグヘルパー・ミドルウェア・版）
        [AspNetRazorUrl] = AspNetTestData.RazorDoc,
        [AspNetTagHelperUrl] = AspNetTestData.TagHelperDoc,
        [AspNetMiddlewareUrl] = AspNetTestData.MiddlewareDoc,
        [AspNetReleaseUrl] = AspNetTestData.ReleasesJson,
    };

    private LanguageDefinitionService CreateService(IDefinitionDownloader downloader)
    {
        var repository = new LanguageDefinitionRepository(_fixture.Database!);
        var master = new MasterRepository(_fixture.Database!);
        return new LanguageDefinitionService(repository, master, (_, _) => downloader);
    }

    private void ClearDefinitions()
    {
        _fixture.Database!.Execute(
            "DELETE FROM dbo.m_language_keyword; DELETE FROM dbo.m_language_feature; " +
            "DELETE FROM dbo.t_definition_update_log; " +
            "UPDATE dbo.m_definition_source SET last_fetched_at = NULL, last_status = NULL, " +
            "last_content_hash = NULL, document_updated_on = NULL;");
    }

    [Fact]
    public async Task 取得元をすべて読みに行く()
    {
        SkipIfUnavailable();
        ClearDefinitions();
        var downloader = new FakeDownloader(Documents());

        var plan = await CreateService(downloader).FetchAsync();

        // 取得元マスタに入っているものを、すべて読みに行く（C# と JavaScript の両方）
        Assert.Equal(Documents().Count, plan.Results.Count);
        Assert.All(plan.Results, r => Assert.True(r.Succeeded, r.Error));
        Assert.Contains(KeywordUrl, downloader.RequestedUrls);
        Assert.Contains(OperatorUrl, downloader.RequestedUrls);
        Assert.Contains(VersionUrl, downloader.RequestedUrls);
        Assert.Contains(JsKeywordUrl, downloader.RequestedUrls);
        Assert.Contains(ReactApiUrl, downloader.RequestedUrls);
    }

    [Fact]
    public async Task 技術ごとに定義を取り込む()
    {
        SkipIfUnavailable();
        ClearDefinitions();

        var plan = await CreateService(new FakeDownloader(Documents())).FetchAsync();

        Assert.Contains(plan.Keywords, k => k.Tech == DefinitionTech.CSharp && k.Keyword == "abstract");
        Assert.Contains(plan.Keywords, k => k.Tech == DefinitionTech.JavaScript && k.Keyword == "break");
        Assert.Contains(plan.Keywords, k => k.Tech == DefinitionTech.Node && k.Keyword == "node:fs");
        Assert.Contains(plan.Keywords, k => k.Tech == DefinitionTech.React && k.Keyword == "useState");
        Assert.Contains(plan.Keywords, k => k.Tech == DefinitionTech.Vue && k.Keyword == "v-if");
        Assert.Contains(plan.Keywords, k => k.Tech == DefinitionTech.AspNet && k.Keyword == "@page");
        Assert.Contains(plan.Keywords, k => k.Tech == DefinitionTech.AspNet
                                            && k.Category == KeywordCategory.TagHelper);
        Assert.Contains(plan.Keywords, k => k.Tech == DefinitionTech.AspNet
                                            && k.Category == KeywordCategory.Middleware);
        Assert.Contains(plan.Features, f => f.Tech == DefinitionTech.JavaScript && f.Version == "ES2026");
        Assert.Contains(plan.Features, f => f.Tech == DefinitionTech.Node && f.Version == "Node 24");
        Assert.Contains(plan.Features, f => f.Tech == DefinitionTech.AspNet && f.Version == "10.0");

        // 同じ綴りでも技術が違えば別の定義として扱う
        var classKeywords = plan.Keywords.Where(k => k.Keyword == "class").ToList();
        Assert.Equal(classKeywords.Select(k => k.Key).Distinct().Count(), classKeywords.Count);
    }

    [Fact]
    public async Task 初回はすべて追加の差分になる()
    {
        SkipIfUnavailable();
        ClearDefinitions();

        var plan = await CreateService(new FakeDownloader(Documents())).FetchAsync();

        Assert.True(plan.HasChanges);
        Assert.Equal(plan.Changes.Count, plan.AddedCount);
        Assert.Equal(0, plan.ChangedCount);
        Assert.Equal(0, plan.RemovedCount);
    }

    [Fact]
    public async Task 反映すると保存され二回目は差分が無くなる()
    {
        SkipIfUnavailable();
        ClearDefinitions();
        var service = CreateService(new FakeDownloader(Documents()));

        var first = await service.FetchAsync();
        service.Apply(first);

        Assert.NotEmpty(service.GetKeywords());
        Assert.NotEmpty(service.GetFeatures());

        var second = await CreateService(new FakeDownloader(Documents())).FetchAsync();

        Assert.False(second.HasChanges);
        Assert.Equal(0, second.AddedCount);
    }

    [Fact]
    public async Task 公式に語が増えたら追加として出る()
    {
        SkipIfUnavailable();
        ClearDefinitions();
        var service = CreateService(new FakeDownloader(Documents()));
        service.Apply(await service.FetchAsync());

        // 公式ドキュメントに新しい文脈キーワードが 1 つ増えた状況を作る
        var updated = DefinitionFixtures.KeywordsMarkdown.Replace(
            "[`record`](record.md)",
            "[`record`](record.md)\n        [`brandnew`](brandnew.md)");

        var plan = await CreateService(new FakeDownloader(Documents(updated))).FetchAsync();

        Assert.Equal(1, plan.AddedCount);
        Assert.Contains(plan.Changes, c => c.Name == "brandnew" && c.Kind == DefinitionChangeKind.Added);
    }

    [Fact]
    public async Task 解析器が知らない語を知らせる()
    {
        SkipIfUnavailable();
        ClearDefinitions();

        var updated = DefinitionFixtures.KeywordsMarkdown.Replace(
            "[`record`](record.md)",
            "[`record`](record.md)\n        [`brandnew`](brandnew.md)");

        var plan = await CreateService(new FakeDownloader(Documents(updated))).FetchAsync();

        var unknown = Assert.Single(plan.UnknownToParser);
        Assert.Equal("brandnew", unknown.Keyword);
    }

    [Fact]
    public async Task 公式から語が消えたら削除として出る()
    {
        SkipIfUnavailable();
        ClearDefinitions();
        var service = CreateService(new FakeDownloader(Documents()));
        service.Apply(await service.FetchAsync());

        var removed = DefinitionFixtures.KeywordsMarkdown
            .Replace("[`record`](record.md)", string.Empty);

        var plan = await CreateService(new FakeDownloader(Documents(removed))).FetchAsync();

        Assert.Contains(plan.Changes, c => c.Name == "record" && c.Kind == DefinitionChangeKind.Removed);
    }

    [Fact]
    public async Task 取得に失敗した取得元の定義は消さない()
    {
        SkipIfUnavailable();
        ClearDefinitions();
        var service = CreateService(new FakeDownloader(Documents()));
        service.Apply(await service.FetchAsync());
        var before = service.GetFeatures().Count;
        Assert.True(before > 0);

        // バージョン履歴だけ取得できない状況
        var failing = new FakeDownloader(Documents(), new[] { VersionUrl });
        var plan = await CreateService(failing).FetchAsync();
        CreateService(failing).Apply(plan);

        Assert.Contains(plan.Results, r => !r.Succeeded && r.Source.Url == VersionUrl);
        Assert.Equal(before, service.GetFeatures().Count);
    }

    [Fact]
    public async Task 記事構成が変わって0件なら失敗として扱う()
    {
        SkipIfUnavailable();
        ClearDefinitions();

        var plan = await CreateService(new FakeDownloader(Documents("# 何も無い記事\n\n本文だけ。"))).FetchAsync();

        var keywordResult = Assert.Single(plan.Results, r => r.Source.Url == KeywordUrl);
        Assert.False(keywordResult.Succeeded);
        Assert.Contains("0 件", keywordResult.Error);
    }

    [Fact]
    public async Task 取得元の状態と更新履歴を残す()
    {
        SkipIfUnavailable();
        ClearDefinitions();
        var service = CreateService(new FakeDownloader(Documents()));

        service.Apply(await service.FetchAsync());

        var sources = service.GetSources();
        Assert.All(sources, s => Assert.NotNull(s.LastFetchedAt));
        Assert.Contains(sources, s => s.DocumentUpdatedOn == "06/05/2026");
        Assert.NotEmpty(service.GetUpdateLogs());
    }

    [Fact]
    public async Task 二回目の取得は内容が同じだと分かる()
    {
        SkipIfUnavailable();
        ClearDefinitions();
        var service = CreateService(new FakeDownloader(Documents()));
        service.Apply(await service.FetchAsync());

        var plan = await CreateService(new FakeDownloader(Documents())).FetchAsync();

        Assert.All(plan.Results, r => Assert.True(r.Unchanged));
    }

    [Fact]
    public async Task 取り込んだキーワードが手順書の用語一覧に出る()
    {
        SkipIfUnavailable();
        ClearDefinitions();
        var service = CreateService(new FakeDownloader(Documents()));
        service.Apply(await service.FetchAsync());

        var repository = new LanguageDefinitionRepository(_fixture.Database!);
        var tutorials = new TutorialService(
            new ProjectRepository(_fixture.Database!),
            new TutorialRepository(_fixture.Database!),
            new MasterRepository(_fixture.Database!),
            repository);

        var document = tutorials.Generate(TestData.BuildAnalysis(TestData.BuildGlossary()));

        var step = Assert.Single(document.Steps, s => s.Title.Contains("使っている C# のキーワード"));
        Assert.Contains("予約語", step.Body);
        Assert.Contains("class", step.Body);
        Assert.Contains("https://learn.microsoft.com/", step.Body);
    }

    [Fact]
    public async Task 定義が無いときは用語一覧の手順を作らない()
    {
        SkipIfUnavailable();
        ClearDefinitions();

        var tutorials = new TutorialService(
            new ProjectRepository(_fixture.Database!),
            new TutorialRepository(_fixture.Database!),
            new MasterRepository(_fixture.Database!),
            new LanguageDefinitionRepository(_fixture.Database!));

        var document = tutorials.Generate(TestData.BuildAnalysis(TestData.BuildGlossary()));

        Assert.DoesNotContain(document.Steps, s => s.Title.Contains("使っている C# のキーワード"));
        await Task.CompletedTask;
    }
}
