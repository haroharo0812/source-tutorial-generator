using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

/// <summary>ASP.NET Core（Razor Pages）のソースツリーを、役割・層・依存・種別まで判定できるかを確かめる。</summary>
public class AspNetAnalysisTests
{
    /// <summary>Razor Pages のプロジェクトを 1 つ組み立てる。</summary>
    internal static ScanResult BuildWebScan()
    {
        var scan = new ScanResult { RootPath = @"C:\work\SampleWeb" };
        void Add(string path, string content)
        {
            var extension = Path.GetExtension(path);
            scan.Files.Add(new SourceFileRecord
            {
                RelativePath = path,
                FileName = Path.GetFileName(path),
                Extension = extension,
                Language = FileClassifier.DetectLanguage(extension),
                Content = content,
                LineCount = content.Count(c => c == '\n') + 1,
                ByteSize = content.Length,
            });
        }

        Add("SampleWeb.csproj", AspNetTestData.WebProject);
        Add("Program.cs", AspNetTestData.ProgramContent);
        Add("appsettings.json", "{ \"ConnectionStrings\": { \"Main\": \"Server=.\\\\SQLEXPRESS\" } }");
        Add("Properties\\launchSettings.json", AspNetTestData.LaunchSettings);
        Add("Pages\\Expense\\SlipList.cshtml", AspNetTestData.SlipListPage);
        Add("Pages\\Expense\\SlipList.cshtml.cs", AspNetTestData.SlipListPageModel);
        Add("Pages\\Shared\\_Layout.cshtml", AspNetTestData.LayoutPage);
        Add("Pages\\_ViewImports.cshtml", AspNetTestData.ViewImports);
        Add("Infrastructure\\SlipService.cs", AspNetTestData.SlipService);
        Add("wwwroot\\css\\site.css", AspNetTestData.SiteCss);
        Add("wwwroot\\js\\site.js", AspNetTestData.SiteJs);
        Add("keys\\key-1b6b1e9a-9f5d-4a1d-8f1d-0f3f9b7a0f00.xml", "<key id=\"1b6b\"></key>");
        return scan;
    }

    internal static AnalysisResult Analyze(IReadOnlyList<GlossaryEntry>? glossary = null) =>
        new SolutionAnalyzer(glossary).Analyze(BuildWebScan());

    [Fact]
    public void RazorPagesのWebアプリだと判定する()
    {
        var analysis = Analyze();

        Assert.Equal(StackKind.DotNet, analysis.Stack);
        Assert.Equal(AspNetStyle.RazorPages, analysis.AspNet);
        Assert.True(analysis.IsAspNet);
        Assert.Contains("ASP.NET Core Web アプリ（Razor Pages）", analysis.DetectedKind);
        Assert.DoesNotContain("コンソール アプリ", analysis.DetectedKind);
    }

    [Fact]
    public void プロジェクトのテンプレート名がASPNETCoreになる()
    {
        var analysis = Analyze();
        var project = Assert.Single(analysis.WebProjects);

        Assert.True(project.IsWebProject);
        Assert.Equal("ASP.NET Core Web アプリ (Razor Pages)", project.TemplateName);
    }

    [Fact]
    public void Razorのファイルに役割と層を割り当てる()
    {
        var analysis = Analyze();

        var page = analysis.FindByPath("Pages\\Expense\\SlipList.cshtml")!;
        Assert.Equal(LanguageKind.Razor, page.Language);
        Assert.Equal(FileRole.RazorPage, page.Role);
        Assert.Equal(CodeLayer.UiForm, page.Layer);

        var model = analysis.FindByPath("Pages\\Expense\\SlipList.cshtml.cs")!;
        Assert.Equal(FileRole.RazorPageModel, model.Role);
        Assert.Equal(CodeLayer.UiForm, model.Layer);

        var layout = analysis.FindByPath("Pages\\Shared\\_Layout.cshtml")!;
        Assert.Equal(FileRole.RazorLayout, layout.Role);
        Assert.Equal(CodeLayer.UiSupport, layout.Layer);

        var imports = analysis.FindByPath("Pages\\_ViewImports.cshtml")!;
        Assert.Equal(FileRole.RazorLayout, imports.Role);
    }

    [Fact]
    public void wwwrootのファイルは静的ファイルとして扱う()
    {
        var analysis = Analyze();

        var css = analysis.FindByPath("wwwroot\\css\\site.css")!;
        Assert.Equal(FileRole.StaticWebAsset, css.Role);
        Assert.Equal(CodeLayer.UiSupport, css.Layer);

        // wwwroot の JavaScript を「npm のモジュール」と判定すると Node.js の章が付いてしまう
        var js = analysis.FindByPath("wwwroot\\js\\site.js")!;
        Assert.Equal(FileRole.StaticWebAsset, js.Role);
        Assert.Equal(StackKind.DotNet, analysis.Stack);
    }

    [Fact]
    public void データ保護の鍵は自動生成として扱う()
    {
        var analysis = Analyze();
        var key = analysis.FindByPath("keys\\key-1b6b1e9a-9f5d-4a1d-8f1d-0f3f9b7a0f00.xml")!;

        Assert.True(key.IsIdeGenerated);
        Assert.Equal(FileRole.BuildGenerated, key.Role);
        Assert.Contains("データ保護", key.IdeReason);
    }

    [Fact]
    public void 画面の土台になるクラスは画面側の層にする()
    {
        // Infrastructure フォルダーでも、Web アプリでは「データベース接続」ではなく画面の土台
        var analysis = Analyze();
        var service = analysis.FindByPath("Infrastructure\\SlipService.cs")!;

        Assert.Equal(CodeLayer.UiSupport, service.Layer);
    }

    [Fact]
    public void 画面とその処理を依存としてつなぐ()
    {
        var analysis = Analyze();

        var pageToModel = analysis.Dependencies.FirstOrDefault(d =>
            d.FromPath == "Pages\\Expense\\SlipList.cshtml"
            && d.ToPath == "Pages\\Expense\\SlipList.cshtml.cs");
        Assert.NotNull(pageToModel);

        // @inject で受け取るサービスも依存になる
        var injected = analysis.Dependencies.FirstOrDefault(d =>
            d.FromPath == "Pages\\Expense\\SlipList.cshtml"
            && d.ToPath == "Infrastructure\\SlipService.cs");
        Assert.NotNull(injected);
    }

    [Fact]
    public void ページの要約にルートとモデルを出す()
    {
        var analysis = Analyze();
        var page = analysis.FindByPath("Pages\\Expense\\SlipList.cshtml")!;

        Assert.Contains("Razor ページ", page.Summary);
        Assert.Contains("SlipListModel", page.Summary);
        Assert.Contains("Scripts", page.Summary);
    }

    [Fact]
    public void MVCの構成はMVCとして判定する()
    {
        var scan = new ScanResult { RootPath = @"C:\work\Mvc" };
        void Add(string path, string content, LanguageKind? language = null)
        {
            var extension = Path.GetExtension(path);
            scan.Files.Add(new SourceFileRecord
            {
                RelativePath = path,
                FileName = Path.GetFileName(path),
                Extension = extension,
                Language = language ?? FileClassifier.DetectLanguage(extension),
                Content = content,
            });
        }

        Add("Mvc.csproj", AspNetTestData.WebProject);
        Add("Controllers\\HomeController.cs",
            "using Microsoft.AspNetCore.Mvc;\npublic class HomeController : Controller\n{\n    public IActionResult Index() => View();\n}\n");
        Add("Views\\Home\\Index.cshtml", "@{ ViewData[\"Title\"] = \"Home\"; }\n<h1>Home</h1>\n");
        Add("Views\\Shared\\_Layout.cshtml", AspNetTestData.LayoutPage);

        var analysis = new SolutionAnalyzer().Analyze(scan);

        Assert.Equal(AspNetStyle.Mvc, analysis.AspNet);
        Assert.Equal(FileRole.MvcController, analysis.FindByPath("Controllers\\HomeController.cs")!.Role);
        Assert.Contains("MVC", analysis.DetectedKind);
    }

    [Fact]
    public void ASPNETでないプロジェクトはこれまでどおり判定する()
    {
        var scan = new ScanResult { RootPath = @"C:\work\App" };
        scan.Files.Add(new SourceFileRecord
        {
            RelativePath = "App.csproj",
            FileName = "App.csproj",
            Extension = ".csproj",
            Language = LanguageKind.MsBuild,
            Content = TestData.AppProjectContent,
        });
        scan.Files.Add(new SourceFileRecord
        {
            RelativePath = "Program.cs",
            FileName = "Program.cs",
            Extension = ".cs",
            Language = LanguageKind.CSharp,
            Content = TestData.ProgramContent,
        });

        var analysis = new SolutionAnalyzer().Analyze(scan);

        Assert.False(analysis.IsAspNet);
        Assert.Equal(AspNetStyle.None, analysis.AspNet);
    }
}
