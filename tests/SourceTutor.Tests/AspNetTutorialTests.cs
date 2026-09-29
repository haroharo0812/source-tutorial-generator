using SourceTutor.Core.Analysis;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

/// <summary>ASP.NET Core の手順書が、Web アプリ向けの章・操作・確認になっているかを確かめる。</summary>
public class AspNetTutorialTests
{
    private static TutorialDocument Build()
    {
        var analysis = AspNetAnalysisTests.Analyze();
        return new TutorialBuilder().Build(analysis);
    }

    private static TutorialStep Find(TutorialDocument document, string titlePart) =>
        document.Steps.First(s => s.Title.Contains(titlePart, StringComparison.Ordinal));

    [Fact]
    public void 環境の章にWeb開発のワークロードが入る()
    {
        var document = Build();
        var step = Find(document, AspNetGuide.WorkloadName);

        Assert.Equal(StepKind.Environment, step.Kind);
        Assert.Contains(step.IdeOperations, o => o.Contains("ワークロード", StringComparison.Ordinal));
        Assert.Contains("dev-certs", string.Join('\n', step.IdeOperations));
    }

    [Fact]
    public void プロジェクト作成でASPNETCoreのテンプレートを選ばせる()
    {
        var document = Build();
        var step = Find(document, "プロジェクト SampleWeb を作る");

        Assert.Contains("ASP.NET Core Web アプリ (Razor Pages)", step.Title);
        var operations = string.Join('\n', step.IdeOperations);
        Assert.Contains("[認証の種類]", operations);
        Assert.Contains("HTTPS", operations);
    }

    [Fact]
    public void 画面の章がRazorページになる()
    {
        var document = Build();

        Assert.Contains(document.Steps, s => s.ChapterTitle.Contains("画面（Razor ページ）を作る", StringComparison.Ordinal));
        Assert.Contains(document.Steps, s => s.ChapterTitle.Contains("画面の土台（レイアウト・静的ファイル）", StringComparison.Ordinal));
        Assert.DoesNotContain(document.Steps, s => s.ChapterTitle.Contains("画面（フォーム）", StringComparison.Ordinal));
    }

    [Fact]
    public void 画面とその処理を続けて作らせる()
    {
        var document = Build();
        var page = Find(document, "SlipList.cshtml を作る");
        var model = Find(document, "SlipList.cshtml.cs を作る");

        // .cshtml の直後に .cshtml.cs が来る
        Assert.Equal(page.StepNo + 1, model.StepNo);
        Assert.Contains("2 つが同時に作られる", string.Join('\n', page.IdeOperations));
        Assert.Contains("次の手順で続けて書きます", page.Body);
        Assert.Contains("Razor ページ - 空", string.Join('\n', page.IdeOperations));
    }

    [Fact]
    public void 画面の解説にモデルとタグヘルパーを書く()
    {
        var document = Build();
        var page = Find(document, "SlipList.cshtml を作る");

        Assert.Contains("@page", page.Explanation);
        Assert.Contains("Model という名前で使います", page.Explanation);
        Assert.Contains("asp-for", page.Explanation);
        Assert.Contains("セクション", page.Explanation);
    }

    [Fact]
    public void ページの処理の解説にハンドラーの決まりを書く()
    {
        var document = Build();
        var model = Find(document, "SlipList.cshtml.cs を作る");

        Assert.Contains("OnGet", model.Explanation);
        Assert.Contains("BindProperty", model.Explanation);
    }

    [Fact]
    public void 実行章はブラウザーで確かめる形にする()
    {
        var document = Build();
        var run = Find(document, "実行する（F5）");

        Assert.Contains("実行してブラウザーで確かめる", run.ChapterTitle);
        Assert.Contains("Kestrel", run.Body);
        // launchSettings.json から読み取った URL を出す
        Assert.Contains("http://localhost:5190", run.Body);
        Assert.Contains("http://localhost:5190", string.Join('\n', run.IdeOperations));
        Assert.Contains(run.CheckPoints, c => c.Contains("Now listening on", StringComparison.Ordinal));
    }

    [Fact]
    public void ページごとのURLを一覧にする()
    {
        var document = Build();
        var verify = Find(document, "画面ごとの動作確認");

        Assert.Contains("http://localhost:5190/Expense/SlipList", verify.Body);
    }

    [Fact]
    public void Webアプリのつまずきを載せる()
    {
        var document = Build();
        var issues = Find(document, "うまく動かないときの調べ方");

        Assert.Contains("404", issues.Body);
        Assert.Contains("UseStaticFiles", issues.Body);
        Assert.Contains("Unable to resolve service", issues.Body);
    }

    [Fact]
    public void 自動生成の章にWebアプリの分を足す()
    {
        var document = Build();
        var step = Find(document, "何が自動で作られるのか");

        Assert.Contains("launchSettings.json", step.Body);
        Assert.Contains("wwwroot\\lib", step.Body);
    }

    [Fact]
    public void 静的ファイルはwwwrootへ置く案内にする()
    {
        var document = Build();
        var css = Find(document, "wwwroot\\css\\site.css を作る");

        var operations = string.Join('\n', css.IdeOperations);
        Assert.Contains("wwwroot", operations);
        Assert.DoesNotContain("npm", operations);
    }

    [Fact]
    public void 用語集にASPNETCoreの語が出る()
    {
        // 用語集の章は、用語マスタがあるときに出る
        var analysis = AspNetAnalysisTests.Analyze(TestData.BuildGlossary());
        var keywords = new List<LanguageKeyword>
        {
            new()
            {
                Keyword = "@page", Category = KeywordCategory.Directive, Tech = DefinitionTech.AspNet,
                Detail = "ディレクティブ", DocUrl = "https://learn.microsoft.com/",
            },
            new()
            {
                Keyword = "Form", Category = KeywordCategory.TagHelper, Tech = DefinitionTech.AspNet,
                Detail = "タグヘルパー", DocUrl = "https://learn.microsoft.com/",
            },
            new()
            {
                Keyword = "Static Files", Category = KeywordCategory.Middleware, Tech = DefinitionTech.AspNet,
                Detail = "ミドルウェア", DocUrl = "https://learn.microsoft.com/",
            },
            new()
            {
                Keyword = "Response Compression", Category = KeywordCategory.Middleware, Tech = DefinitionTech.AspNet,
                Detail = "使っていないミドルウェア", DocUrl = "https://learn.microsoft.com/",
            },
        };

        var document = new TutorialBuilder(languageKeywords: keywords).Build(analysis);
        var step = document.Steps.First(s => s.Title.Contains("キーワード・API", StringComparison.Ordinal));

        Assert.Contains("@page", step.Body);
        Assert.Contains("Form", step.Body);
        Assert.Contains("Static Files", step.Body);
        // Program.cs に出てこないミドルウェアは載せない
        Assert.DoesNotContain("Response Compression", step.Body);
    }
}
