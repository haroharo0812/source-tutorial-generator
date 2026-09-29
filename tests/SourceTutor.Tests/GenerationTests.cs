using SourceTutor.Core.Analysis;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

public class CodeExplainerTests
{
    private static (CodeExplainer Explainer, AnalysisResult Analysis) Create()
    {
        var analysis = TestData.BuildAnalysis();
        return (new CodeExplainer(TestData.BuildGlossary()), analysis);
    }

    [Fact]
    public void クラスの解説に役割とメンバーが入る()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.Core\Repositories\CustomerRepository.cs")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("■ このファイルの役割", text);
        Assert.Contains("クラス CustomerRepository", text);
        Assert.Contains("顧客テーブルの読み書き。", text);
        Assert.Contains("メソッド GetAll", text);
    }

    [Fact]
    public void usingの説明が入る()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.Core\Repositories\CustomerRepository.cs")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("using Microsoft.Data.SqlClient;", text);
        Assert.Contains("SQL Server への接続", text);
    }

    [Fact]
    public void 継承元の意味を説明する()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.App\Forms\MainForm.cs")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("1 つのウィンドウになる", text);
        Assert.Contains("同じ型を複数ファイルに分けて書いている", text);
    }

    [Fact]
    public void 依存している自作の型を挙げる()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.App\Forms\MainForm.cs")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("CustomerRepository", text);
        Assert.Contains("この手順より前に作成済み", text);
    }

    [Fact]
    public void 行ごとの読み進め方に行番号が入る()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.Core\Models\Customer.cs")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("■ 行ごとの読み進め方", text);
        Assert.Contains("行目", text);
    }

    [Fact]
    public void 骨格のみの指定では行ごとの解説とメンバー一覧を省く()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.Core\Models\Customer.cs")!;
        var options = new TutorialOptions { Depth = TeachingDepth.Outline, IncludeLineExplanations = false };

        var text = explainer.Explain(file, analysis, options);

        Assert.DoesNotContain("■ 行ごとの読み進め方", text);
        Assert.DoesNotContain("- プロパティ CustomerId", text);
    }

    [Fact]
    public void 列挙型は選択肢を並べる()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.Core\Models\Customer.cs")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("選択肢（3 件）: Normal、Gold、Platinum", text);
    }

    [Fact]
    public void ソース内の文法だけを列挙する()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.Core\Repositories\CustomerRepository.cs")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("ADO.NET", text);
        Assert.DoesNotContain("存在しない文法", text);
    }

    [Fact]
    public void SQLの解説にテーブルと列が入る()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"db\01_schema.sql")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("データベースを作る: SampleDb", text);
        Assert.Contains("dbo.t_customer", text);
        Assert.Contains("IDENTITY で連番を自動採番します", text);
        Assert.Contains("GO は", text);
    }

    [Fact]
    public void csprojの解説に設定の意味が入る()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.App\Sample.App.csproj")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("プロジェクトファイル（.csproj）とは", text);
        Assert.Contains("Windows 専用", text);
        Assert.Contains("コンソールウィンドウを出さない", text);
    }

    [Fact]
    public void slnの解説に含まれるプロジェクトが出る()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath("Sample.sln")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("手で書くファイルではない", text);
        Assert.Contains(@"src\Sample.Core\Sample.Core.csproj", text);
    }

    [Fact]
    public void appsettingsの解説に注意点が入る()
    {
        var (explainer, analysis) = Create();
        var file = analysis.FindByPath(@"src\Sample.App\appsettings.json")!;

        var text = explainer.Explain(file, analysis, TutorialOptions.Default);

        Assert.Contains("出力ディレクトリにコピー", text);
        Assert.Contains("末尾のカンマは書けません", text);
    }

    [Theory]
    [InlineData("public sealed", "どこからでも使える／これ以上継承させない")]
    [InlineData("static", "インスタンスを作らずに使う")]
    [InlineData("private readonly", "そのクラスの中だけで使える／作った後は書き換えられない")]
    public void 修飾子の意味を日本語にする(string modifiers, string expected)
    {
        Assert.Equal(expected, CodeExplainer.DescribeModifiers(modifiers));
    }

    [Theory]
    [InlineData("GetAll", "値を取り出す処理")]
    [InlineData("SaveChanges", "保存する処理")]
    [InlineData("Button1_Click", "ボタンが押されたときに呼ばれる処理")]
    [InlineData("TextChanged", "値が変わったときに呼ばれる処理")]
    public void メソッド名から役割を推測する(string name, string expected)
    {
        var element = new CodeElementNode { Kind = CodeElementKind.Method, Name = name };
        Assert.Equal(expected, CodeExplainer.DescribeByName(element));
    }

    [Fact]
    public void 知らない名前空間にも説明を返す()
    {
        Assert.Contains("基本の型", CodeExplainer.DescribeNamespace("System"));
        Assert.Contains("Repositories", CodeExplainer.DescribeNamespace("Sample.Core.Repositories"));
    }

    [Fact]
    public void インターフェイス実装の意味を説明する()
    {
        Assert.Contains("Dispose で後片付けが必要", CodeExplainer.DescribeBaseTypes(new[] { "IDisposable" }));
        Assert.Contains("IThing で決められたメンバーを必ず持つ", CodeExplainer.DescribeBaseTypes(new[] { "IThing" }));
    }
}

public class VisualStudioGuideTests
{
    [Fact]
    public void インストール手順にワークロードが入る()
    {
        var steps = VisualStudioGuide.InstallVisualStudio(needsSqlServer: true, needsWindowsForms: true);
        Assert.Contains(steps, s => s.Contains(".NET デスクトップ開発"));
        Assert.Contains(steps, s => s.Contains("データの保存と処理"));
    }

    [Fact]
    public void ソリューション作成手順に名前が入る()
    {
        var steps = VisualStudioGuide.CreateSolution("MySolution", null);
        Assert.Contains(steps, s => s.Contains("MySolution"));
        Assert.Contains(steps, s => s.Contains("空のソリューション"));
    }

    [Fact]
    public void WinFormsプロジェクト作成でひな形の削除を案内する()
    {
        var project = ProjectFileParser.ParseProject(@"src\A\A.csproj", TestData.AppProjectContent);
        var steps = VisualStudioGuide.CreateProject(project, "Sample");
        Assert.Contains(steps, s => s.Contains("Windows フォーム アプリ"));
        Assert.Contains(steps, s => s.Contains("Form1.cs"));
        Assert.Contains(steps, s => s.Contains("net10.0-windows"));
    }

    [Fact]
    public void テストプロジェクト作成でUnitTest1の削除を案内する()
    {
        var project = ProjectFileParser.ParseProject(@"tests\T\T.csproj", TestData.TestProjectContent);
        var steps = VisualStudioGuide.CreateProject(project, "Sample");
        Assert.Contains(steps, s => s.Contains("UnitTest1.cs"));
    }

    [Fact]
    public void NuGet手順にコマンド版も載る()
    {
        var package = new PackageReferenceInfo { PackageId = "Dapper", Version = "2.1.35" };
        var steps = VisualStudioGuide.AddPackage("Sample.Core", package);
        Assert.Contains(steps, s => s.Contains("NuGet パッケージの管理"));
        Assert.Contains(steps, s => s.Contains("dotnet add package Dapper --version 2.1.35"));
    }

    [Fact]
    public void 入れ子のフォルダーは階層ごとに作る()
    {
        var steps = VisualStudioGuide.CreateFolder("Sample.App", @"Views\Parts");
        Assert.Equal(2, steps.Count);
        Assert.Contains("Views", steps[0]);
        Assert.Contains("Parts", steps[1]);
    }

    [Fact]
    public void フォーム追加で付随ファイルを説明する()
    {
        var file = new SourceFileRecord
        {
            RelativePath = @"src\Sample.App\Forms\MainForm.cs",
            FileName = "MainForm.cs",
            Role = FileRole.WinFormsForm,
            Language = LanguageKind.CSharp,
        };
        var rule = new ItemTemplateRule
        {
            TemplateName = "フォーム (Windows フォーム)",
            DialogPath = "[C#] > [Windows Forms] > [フォーム (Windows フォーム)]",
        };

        var steps = VisualStudioGuide.AddFile(file, rule, "Sample.App");

        Assert.Contains(steps, s => s.Contains("Forms フォルダー"));
        Assert.Contains(steps, s => s.Contains(".Designer.cs"));
        Assert.Contains(steps, s => s.Contains("MainForm.cs"));
    }

    [Fact]
    public void SQL実行手順に文字コードの注意が入る()
    {
        var steps = VisualStudioGuide.RunSqlScript("01_schema.sql", "SampleDb");
        Assert.Contains(steps, s => s.Contains("-f 65001"));
        Assert.Contains(steps, s => s.Contains("SSMS"));
    }

    [Fact]
    public void ビルドと実行の手順がある()
    {
        Assert.Contains(VisualStudioGuide.Build(), s => s.Contains("Ctrl+Shift+B"));
        Assert.Contains(VisualStudioGuide.Run("Sample.App"), s => s.Contains("F5"));
        Assert.Contains(VisualStudioGuide.RunTests("Sample.Tests"), s => s.Contains("テスト エクスプローラー"));
    }

    [Fact]
    public void よくあるエラーの一覧がある()
    {
        var errors = VisualStudioGuide.CommonBuildErrors();
        Assert.Contains(errors, e => e.Message.Contains("CS0246"));
        Assert.All(errors, e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.Cause));
            Assert.False(string.IsNullOrWhiteSpace(e.Fix));
        });
    }

    [Fact]
    public void SQLを使うときだけDB関連のつまずきを出す()
    {
        Assert.Contains(VisualStudioGuide.CommonRuntimeIssues(true), i => i.Symptom.Contains("SqlException"));
        Assert.DoesNotContain(VisualStudioGuide.CommonRuntimeIssues(false), i => i.Symptom.Contains("SqlException"));
    }

    [Theory]
    [InlineData("net10.0-windows", "10")]
    [InlineData("net8.0", "8")]
    [InlineData(null, "8")]
    public void 対象フレームワークからバージョンを取り出す(string? framework, string expected)
    {
        Assert.Equal(expected, VisualStudioGuide.ExtractDotNetVersion(framework));
    }

    [Theory]
    [InlineData(@"src\Sample.App\Forms", "Sample.App", "Forms")]
    [InlineData(@"src\Sample.App", "Sample.App", "")]
    [InlineData("", "Sample.App", "")]
    public void プロジェクト名より上の階層を落とす(string folder, string project, string expected)
    {
        Assert.Equal(expected, VisualStudioGuide.StripProjectPrefix(folder, project));
    }

    [Fact]
    public void ショートカット一覧がある()
    {
        var shortcuts = VisualStudioGuide.Shortcuts();
        Assert.Contains(shortcuts, s => s.Key == "F5");
        Assert.Contains(shortcuts, s => s.Key == "Ctrl+Shift+B");
    }
}
