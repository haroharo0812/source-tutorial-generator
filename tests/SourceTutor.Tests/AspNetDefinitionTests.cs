using SourceTutor.Core.Analysis;
using SourceTutor.Core.Definitions;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

/// <summary>
/// ASP.NET Core 公式ドキュメント（原典）の解析を確かめる。
/// 記事の構成が変わったときに 0 件になることも、ここで担保する。
/// </summary>
public class AspNetDefinitionTests
{
    [Fact]
    public void Razorのディレクティブを取り出す()
    {
        var keywords = AspNetDocsParser.ParseRazorDirectives(AspNetTestData.RazorDoc, "aspnet-razor");

        Assert.Contains(keywords, k => k.Keyword == "@page");
        Assert.Contains(keywords, k => k.Keyword == "@model");
        Assert.Contains(keywords, k => k.Keyword == "@bind");
        Assert.All(keywords, k => Assert.Equal(DefinitionTech.AspNet, k.Tech));
        Assert.All(keywords, k => Assert.Equal(KeywordCategory.Directive, k.Category));
    }

    [Fact]
    public void ディレクティブ以外の見出しは拾わない()
    {
        var keywords = AspNetDocsParser.ParseRazorDirectives(AspNetTestData.RazorDoc, "aspnet-razor");

        // 「## Razor code blocks」「## Templated Razor delegates」の節は対象外
        Assert.DoesNotContain(keywords, k => k.Keyword.Contains("Templated", StringComparison.Ordinal));
        Assert.DoesNotContain(keywords, k => k.Keyword.Contains("code blocks", StringComparison.Ordinal));
    }

    [Fact]
    public void ディレクティブ属性とBlazor専用を区別する()
    {
        var keywords = AspNetDocsParser.ParseRazorDirectives(AspNetTestData.RazorDoc, "aspnet-razor");

        var bind = keywords.First(k => k.Keyword == "@bind");
        Assert.Contains("ディレクティブ属性", bind.Detail);
        Assert.Contains("Blazor", bind.Detail);

        var page = keywords.First(k => k.Keyword == "@page");
        Assert.StartsWith("ディレクティブ:", page.Detail);
        Assert.DoesNotContain("Blazor", page.Detail);
    }

    [Fact]
    public void 説明にコード断片を混ぜない()
    {
        var keywords = AspNetDocsParser.ParseRazorDirectives(AspNetTestData.RazorDoc, "aspnet-razor");
        var model = keywords.First(k => k.Keyword == "@model");

        Assert.Contains("specifies the type of the model", model.Detail);
        Assert.DoesNotContain("only applies", model.Detail);
    }

    [Fact]
    public void タグヘルパーの一覧を取り出す()
    {
        var keywords = AspNetDocsParser.ParseTagHelpers(AspNetTestData.TagHelperDoc, "aspnet-taghelpers");

        Assert.Equal(3, keywords.Count);
        Assert.Contains(keywords, k => k.Keyword == "Anchor" && k.Detail!.Contains("<a>"));
        Assert.Contains(keywords, k => k.Keyword == "Partial");
        Assert.All(keywords, k => Assert.Equal(KeywordCategory.TagHelper, k.Category));
    }

    [Fact]
    public void タグヘルパー名から対応するタグを決める()
    {
        Assert.Equal("a", AspNetDocsParser.TargetTagOf("Anchor"));
        Assert.Equal("img", AspNetDocsParser.TargetTagOf("Image"));
        Assert.Equal("distributed-cache", AspNetDocsParser.TargetTagOf("Distributed Cache"));
        Assert.Equal("form", AspNetDocsParser.TargetTagOf("Form"));
    }

    [Fact]
    public void 組み込みミドルウェアの表だけを読む()
    {
        var keywords = AspNetDocsParser.ParseMiddleware(AspNetTestData.MiddlewareDoc, "aspnet-middleware");

        Assert.Contains(keywords, k => k.Keyword == "Antiforgery");
        Assert.Contains(keywords, k => k.Keyword == "Static Files");
        // 「## Middleware order」節の表は対象外
        Assert.DoesNotContain(keywords, k => k.Keyword == "Something");
    }

    [Fact]
    public void ミドルウェア名の末尾の句点を落とす()
    {
        var keywords = AspNetDocsParser.ParseMiddleware(AspNetTestData.MiddlewareDoc, "aspnet-middleware");

        Assert.Contains(keywords, k => k.Keyword == "Endpoint Routing");
        Assert.DoesNotContain(keywords, k => k.Keyword.EndsWith('.'));
    }

    [Fact]
    public void ミドルウェアの説明に置く位置を入れる()
    {
        var keywords = AspNetDocsParser.ParseMiddleware(AspNetTestData.MiddlewareDoc, "aspnet-middleware");
        var antiforgery = keywords.First(k => k.Keyword == "Antiforgery");

        Assert.Contains("置く位置", antiforgery.Detail);
    }

    [Fact]
    public void 版とサポート期限を取り出す()
    {
        var features = AspNetDocsParser.ParseReleases(AspNetTestData.ReleasesJson, "aspnet-releases");

        Assert.Equal(2, features.Count);
        var current = features.First(f => f.Version == "10.0");
        Assert.Contains("サポート中", current.Description);
        Assert.Contains("LTS", current.Description);
        Assert.Contains("2028-11-14", current.Description);
        Assert.Equal(DefinitionTech.AspNet, current.Tech);

        var old = features.First(f => f.Version == "7.0");
        Assert.Contains("サポート終了", old.Description);
    }

    [Fact]
    public void 構成が変わったら0件にする()
    {
        // 見出しの構成が変わった（Directives 節が無い）ときは 0 件 → 呼び出し側が「失敗」として扱う
        Assert.Empty(AspNetDocsParser.ParseRazorDirectives("# Razor\n\n## Something else\n\n### `@page`\n", "k"));
        Assert.Empty(AspNetDocsParser.ParseTagHelpers("## Built-in\n\n- Anchor\n", "k"));
        Assert.Empty(AspNetDocsParser.ParseMiddleware("# Middleware\n\n## Other\n\nA | B\n--- | ---\nX | Y\n", "k"));
        Assert.Empty(AspNetDocsParser.ParseReleases("{ \"releases\": [] }", "k"));
        Assert.Empty(AspNetDocsParser.ParseReleases("{ 壊れた", "k"));
    }

    [Fact]
    public void 差分の名前に技術の名前を付ける()
    {
        // 「C# 12 …」と決め打ちにすると、ASP.NET Core の版が C# の版に見えてしまう
        var feature = AspNetDocsParser.ParseReleases(AspNetTestData.ReleasesJson, "aspnet-releases")
            .First(f => f.Version == "10.0");

        Assert.Equal("ASP.NET Core", feature.TechLabel);
        Assert.StartsWith("ASP.NET Core", feature.FeatureName);
    }

    [Fact]
    public void 解析器が知らない書き方を見分ける()
    {
        var keywords = AspNetDocsParser.ParseRazorDirectives(AspNetTestData.RazorDoc, "aspnet-razor");

        Assert.All(keywords, k => Assert.True(RazorParser.IsKnownDirective(k.Keyword), k.Keyword));
        Assert.False(RazorParser.IsKnownDirective("@brandnew"));
    }
}
