using SourceTutor.Core.Definitions;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

/// <summary>
/// JavaScript 側の公式ドキュメント（MDN / TC39 / Node.js / React / Vue）の解析。
/// 記事の構成が変わったときに気付けるよう、実際の書式をそのまま縮めたものを入力にしている。
/// </summary>
public class JsDefinitionTests
{
    [Fact]
    public void MDNから予約語を取り出す()
    {
        var keywords = JsDocsParser.ParseKeywords(JavaScriptTestData.MdnLexicalGrammar, "js-keywords");

        Assert.All(keywords, k => Assert.Equal(DefinitionTech.JavaScript, k.Tech));

        // {{jsxref("Statements/break", "break")}} 形式
        var breakWord = Assert.Single(keywords, k => k.Keyword == "break");
        Assert.Equal(KeywordCategory.Reserved, breakWord.Category);
        Assert.Contains("Statements/break", breakWord.DocUrl);

        // {{jsxref("delete")}} 形式
        Assert.Contains(keywords, k => k.Keyword == "delete");

        // [`extends`](/en-US/...) 形式（相対パスは絶対 URL になる）
        var extends = Assert.Single(keywords, k => k.Keyword == "extends");
        Assert.StartsWith("https://developer.mozilla.org/", extends.DocUrl);

        // `enum` 形式
        Assert.Contains(keywords, k => k.Keyword == "enum");
    }

    [Fact]
    public void 同じページ内へのリンクはURLにしない()
    {
        var keywords = JsDocsParser.ParseKeywords(JavaScriptTestData.MdnLexicalGrammar, "js-keywords");
        var falseWord = Assert.Single(keywords, k => k.Keyword == "false");
        Assert.Null(falseWord.DocUrl);
        Assert.Null(falseWord.Detail);
    }

    [Fact]
    public void 予約される条件を補足に書く()
    {
        var keywords = JsDocsParser.ParseKeywords(JavaScriptTestData.MdnLexicalGrammar, "js-keywords");

        Assert.Contains("strict モード", Assert.Single(keywords, k => k.Keyword == "let").Detail);
        Assert.Contains("古い規格", Assert.Single(keywords, k => k.Keyword == "abstract").Detail);
        Assert.Contains("将来のための予約語", Assert.Single(keywords, k => k.Keyword == "enum").Detail);
    }

    [Fact]
    public void 文脈キーワードを見分ける()
    {
        var keywords = JsDocsParser.ParseKeywords(JavaScriptTestData.MdnLexicalGrammar, "js-keywords");
        Assert.Equal(KeywordCategory.Contextual, Assert.Single(keywords, k => k.Keyword == "arguments").Category);
        Assert.Equal(KeywordCategory.Contextual, Assert.Single(keywords, k => k.Keyword == "as").Category);
    }

    [Fact]
    public void MDNから演算子と説明を取り出す()
    {
        var operators = JsDocsParser.ParseOperators(JavaScriptTestData.MdnOperators, "js-operators");

        Assert.All(operators, o => Assert.Equal(KeywordCategory.Operator, o.Category));

        var optional = Assert.Single(operators, o => o.Keyword == "?.");
        Assert.Contains("左辺の式", optional.Detail);
        Assert.Contains("optional chaining", optional.Detail, StringComparison.OrdinalIgnoreCase);

        var thisWord = Assert.Single(operators, o => o.Keyword == "this");
        Assert.Contains("基本の式", thisWord.Detail);
    }

    [Fact]
    public void TC39から版ごとの機能を取り出す()
    {
        var features = JsDocsParser.ParseVersionHistory(JavaScriptTestData.Tc39Proposals, "js-versions");

        Assert.Equal(3, features.Count);
        Assert.All(features, f => Assert.Equal(DefinitionTech.JavaScript, f.Tech));

        var isError = Assert.Single(features, f => f.FeatureName.Contains("Error.isError", StringComparison.Ordinal));
        Assert.Equal("ES2026", isError.Version);
        Assert.Contains("Jordan Harband", isError.Description);
        Assert.Equal("https://github.com/tc39/proposal-is-error", isError.DocUrl);

        // <br /> で区切られた複数の提案者も読める
        var temporal = Assert.Single(features, f => f.FeatureName == "Temporal");
        Assert.Equal("ES2027", temporal.Version);
        Assert.Contains("Shane Carr", temporal.Description);
    }

    [Fact]
    public void Nodeの組み込みモジュールを取り出す()
    {
        var modules = JsDocsParser.ParseNodeModules(JavaScriptTestData.NodeApiIndex, "node-modules");

        Assert.All(modules, m => Assert.Equal(KeywordCategory.Module, m.Category));
        Assert.All(modules, m => Assert.Equal(DefinitionTech.Node, m.Tech));

        var fs = Assert.Single(modules, m => m.Keyword == "node:fs");
        Assert.Equal("File system", fs.Detail);
        Assert.Equal("https://nodejs.org/api/fs.html", fs.DocUrl);

        // 案内ページ（About this documentation）は定義に含めない
        Assert.DoesNotContain(modules, m => m.Keyword.Contains("documentation", StringComparison.Ordinal));
    }

    [Fact]
    public void Nodeの版とサポート期限を取り出す()
    {
        var releases = JsDocsParser.ParseNodeReleases(JavaScriptTestData.NodeReleaseReadme, "node-releases");

        Assert.Equal(2, releases.Count);
        var lts = Assert.Single(releases, r => r.Version == "Node 24");
        Assert.Contains("長期サポート中", lts.Description);
        Assert.Contains("Krypton", lts.Description);
        Assert.Contains("2028-04-30", lts.Description);
    }

    [Fact]
    public void ReactのフックとコンポーネントとAPIを見分ける()
    {
        var api = JsDocsParser.ParseReactApi(JavaScriptTestData.ReactSidebar, "react-api");

        Assert.All(api, k => Assert.Equal(DefinitionTech.React, k.Tech));

        var useState = Assert.Single(api, k => k.Keyword == "useState");
        Assert.Equal(KeywordCategory.Hook, useState.Category);
        Assert.Equal("https://react.dev/reference/react/useState", useState.DocUrl);

        Assert.Equal(KeywordCategory.Component, Assert.Single(api, k => k.Keyword == "<Suspense>").Category);
        Assert.Equal(KeywordCategory.Api, Assert.Single(api, k => k.Keyword == "createContext").Category);

        // 見出しだけのページ（Hooks / Components / APIs）は定義にしない
        Assert.DoesNotContain(api, k => k.Keyword is "Hooks" or "Components" or "APIs");
    }

    [Fact]
    public void Vueのディレクティブを取り出す()
    {
        var api = JsDocsParser.ParseVueApi(JavaScriptTestData.VueDirectivesPage, "vue-directives",
            "https://raw.githubusercontent.com/vuejs/docs/main/src/api/built-in-directives.md");

        var vIf = Assert.Single(api, k => k.Keyword == "v-if");
        Assert.Equal(KeywordCategory.Directive, vIf.Category);
        Assert.Equal(DefinitionTech.Vue, vIf.Tech);
        Assert.Contains("Conditionally render", vIf.Detail);
        Assert.Equal("https://ja.vuejs.org/api/built-in-directives.html#v-if", vIf.DocUrl);

        Assert.Contains(api, k => k.Keyword == "v-for");
    }

    [Fact]
    public void Vueの組み込みコンポーネントは山かっこを残す()
    {
        var api = JsDocsParser.ParseVueApi(JavaScriptTestData.VueComponentsPage, "vue-components",
            "https://raw.githubusercontent.com/vuejs/docs/main/src/api/built-in-components.md");

        Assert.Equal(2, api.Count);
        var transition = Assert.Single(api, k => k.Keyword == "<Transition>");
        Assert.Equal(KeywordCategory.Component, transition.Category);

        // <sup class="vt-badge experimental" /> のような印は落とす
        Assert.Contains(api, k => k.Keyword == "<Suspense>");
    }

    [Fact]
    public void 解析できない中身なら0件を返す()
    {
        Assert.Empty(JsDocsParser.ParseKeywords("# 見出しだけの文書", "js-keywords"));
        Assert.Empty(JsDocsParser.ParseNodeModules(string.Empty, "node-modules"));
        Assert.Empty(JsDocsParser.ParseReactApi("これは JSON ではない", "react-api"));
    }

    [Fact]
    public void 技術が違えば同じ語でも別扱いになる()
    {
        var csharpClass = new LanguageKeyword
        {
            Keyword = "class",
            Category = KeywordCategory.Reserved,
            Tech = DefinitionTech.CSharp,
        };
        var jsClass = new LanguageKeyword
        {
            Keyword = "class",
            Category = KeywordCategory.Reserved,
            Tech = DefinitionTech.JavaScript,
        };

        Assert.NotEqual(csharpClass.Key, jsClass.Key);
    }
}
