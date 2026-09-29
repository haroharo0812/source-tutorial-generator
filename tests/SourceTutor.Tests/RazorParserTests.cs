using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

/// <summary>.cshtml の読み取り（ディレクティブ・セクション・タグヘルパー・コメント）を確かめる。</summary>
public class RazorParserTests
{
    [Fact]
    public void ページのディレクティブを取り出す()
    {
        var summary = RazorParser.Parse(AspNetTestData.SlipListPage);

        Assert.True(summary.IsPage);
        Assert.Equal("SampleWeb.Pages.Expense.SlipListModel", summary.ModelType);
        Assert.Contains("SampleWeb.Infrastructure.SlipService Slips", summary.Injects);
        Assert.Contains("Scripts", summary.Sections);
        Assert.True(summary.HasCodeBlock);
    }

    [Fact]
    public void コメントの中の指示は拾わない()
    {
        // @* … *@ の中に @page と書かれていても、ディレクティブは 1 回だけ
        var summary = RazorParser.Parse(AspNetTestData.SlipListPage);

        Assert.Equal(1, summary.Directives.Count(d => d.Name == "page"));
    }

    [Fact]
    public void タグヘルパーを集める()
    {
        var summary = RazorParser.Parse(AspNetTestData.SlipListPage);

        Assert.Contains("asp-for", summary.TagHelpers);
        Assert.Contains("asp-page", summary.TagHelpers);
        Assert.Contains("asp-page-handler", summary.TagHelpers);
        Assert.Contains("<partial>", summary.TagHelpers);
    }

    [Fact]
    public void ページのURLを明示しているときはそれを使う()
    {
        var summary = RazorParser.Parse("@page \"/slips/{id:int}\"\n@model Foo\n<h1>x</h1>\n");

        Assert.True(summary.IsPage);
        Assert.Equal("/slips/{id:int}", summary.PageRoute);
    }

    [Fact]
    public void ViewImportsの指定を読み取る()
    {
        var summary = RazorParser.Parse(AspNetTestData.ViewImports);

        Assert.False(summary.IsPage);
        Assert.Contains("SampleWeb", summary.Usings);
        Assert.Equal("SampleWeb.Pages", summary.Namespace);
        Assert.Contains(summary.Directives, d => d.Name == "addTagHelper");
    }

    [Fact]
    public void 式や制御構文はディレクティブにしない()
    {
        var summary = RazorParser.Parse("""
@page
<ul>
@foreach (var row in Model.Rows)
{
    <li>@row.Name</li>
}
</ul>
""");

        Assert.Single(summary.Directives);
        Assert.Equal("page", summary.Directives[0].Name);
    }

    [Fact]
    public void セクションの終わりの行を求める()
    {
        var summary = RazorParser.Parse(AspNetTestData.SlipListPage);
        var section = Assert.Single(summary.Elements, e => e.Kind == CodeElementKind.RazorSection);

        Assert.Equal("Scripts", section.Name);
        Assert.True(section.EndLine > section.StartLine);
    }

    [Fact]
    public void 修飾子つきのディレクティブも把握済みとして扱う()
    {
        Assert.True(RazorParser.IsKnownDirective("@page"));
        Assert.True(RazorParser.IsKnownDirective("@bind:culture"));
        Assert.True(RazorParser.IsKnownDirective("@on{EVENT}:preventDefault"));
        Assert.False(RazorParser.IsKnownDirective("@brandnewdirective"));
    }

    [Fact]
    public void 拡張子から言語を見分ける()
    {
        Assert.Equal(LanguageKind.Razor, FileClassifier.DetectLanguage(".cshtml"));
        Assert.Equal(LanguageKind.Razor, FileClassifier.DetectLanguage(".razor"));
        Assert.Equal(LanguageKind.Html, FileClassifier.DetectLanguage(".html"));
        Assert.Equal("cshtml", FileClassifier.ToFenceLanguage(LanguageKind.Razor));
    }

    [Fact]
    public void launchSettingsから起動URLを読む()
    {
        var profiles = LaunchSettingsParser.Parse(AspNetTestData.LaunchSettings);
        var profile = Assert.Single(profiles);

        Assert.Equal("http", profile.Name);
        Assert.Equal("http://localhost:5190", profile.FirstUrl);
        Assert.Equal("Development", profile.Environment);
        Assert.True(profile.LaunchBrowser);
        Assert.True(LaunchSettingsParser.IsLaunchSettings("Properties\\launchSettings.json"));
    }

    [Fact]
    public void 壊れたlaunchSettingsでも落ちない()
    {
        Assert.Empty(LaunchSettingsParser.Parse("{ \"profiles\": "));
        Assert.Empty(LaunchSettingsParser.Parse(null));
    }
}
