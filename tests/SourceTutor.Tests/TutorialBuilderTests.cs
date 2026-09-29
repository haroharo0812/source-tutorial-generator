using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

public class TutorialBuilderTests
{
    private static TutorialDocument Build(TutorialOptions? options = null)
    {
        var analysis = TestData.BuildAnalysis();
        var builder = new TutorialBuilder(new ItemTemplateResolver(), new CodeExplainer(TestData.BuildGlossary()));
        return builder.Build(analysis, options);
    }

    [Fact]
    public void タイトルと副題が入る()
    {
        var document = Build();
        Assert.Contains("Sample", document.Title);
        Assert.Contains("Visual Studio Community 2022", document.Subtitle);
    }

    [Fact]
    public void 指定したタイトルを使う()
    {
        var document = Build(new TutorialOptions { Title = "独自タイトル" });
        Assert.Equal("独自タイトル", document.Title);
    }

    [Fact]
    public void 手順番号が1から連番になる()
    {
        var document = Build();
        Assert.Equal(Enumerable.Range(1, document.StepCount), document.Steps.Select(s => s.StepNo));
        Assert.All(document.Steps, step => Assert.Equal($"手順 {step.StepNo}", step.StepLabel));
    }

    [Fact]
    public void 章番号が1から連番になる()
    {
        var document = Build();
        var chapters = document.Chapters.Select(c => c.ChapterNo).ToList();
        Assert.Equal(Enumerable.Range(1, chapters.Count), chapters);
    }

    [Fact]
    public void 章の並びが作業順になっている()
    {
        var document = Build();
        var titles = document.Chapters.Select(c => c.Title).ToList();

        Assert.Contains(titles, t => t.Contains("この手順書で作るもの"));
        Assert.Contains(titles, t => t.Contains("開発環境を用意する"));
        Assert.Contains(titles, t => t.Contains("ソリューションとプロジェクトを作る"));
        Assert.Contains(titles, t => t.Contains("データベースを作る"));
        Assert.Contains(titles, t => t.Contains("ビルドする"));
        Assert.Contains(titles, t => t.Contains("実行して動きを確かめる"));

        var environmentIndex = titles.FindIndex(t => t.Contains("開発環境"));
        var solutionIndex = titles.FindIndex(t => t.Contains("ソリューションとプロジェクト"));
        var buildIndex = titles.FindIndex(t => t.Contains("ビルドする"));
        var runIndex = titles.FindIndex(t => t.Contains("実行して動きを"));
        Assert.True(environmentIndex < solutionIndex);
        Assert.True(solutionIndex < buildIndex);
        Assert.True(buildIndex < runIndex);
    }

    [Fact]
    public void 環境準備を省ける()
    {
        var document = Build(new TutorialOptions { IncludeEnvironmentChapter = false });
        Assert.DoesNotContain(document.Chapters, c => c.Title.Contains("開発環境"));
    }

    [Fact]
    public void 作業の流れに全章が並ぶ()
    {
        var document = Build();
        var flow = document.Steps.First(s => s.Title.Contains("作業の流れ"));
        Assert.NotNull(flow.Body);
        foreach (var (_, title, _) in document.Chapters)
        {
            Assert.Contains(title, flow.Body!);
        }
    }

    [Fact]
    public void 概要に規模が入る()
    {
        var document = Build();
        var overview = document.Steps.First();
        Assert.Contains("自分で書くファイル", overview.Body);
        Assert.Contains("自動生成されるファイル", overview.Body);
        Assert.Contains("データベースのテーブル: 2 個", overview.Body);
    }

    [Fact]
    public void プロジェクト作成手順が参照される側から並ぶ()
    {
        var document = Build();
        var creates = document.Steps.Where(s => s.Kind == StepKind.CreateProject).ToList();
        Assert.Equal(3, creates.Count);
        var core = creates.FindIndex(s => s.Title.Contains("Sample.Core"));
        var app = creates.FindIndex(s => s.Title.Contains("Sample.App"));
        Assert.True(core < app);
    }

    [Fact]
    public void NuGet手順に用途が入る()
    {
        var document = Build();
        var step = document.Steps.First(s => s.Kind == StepKind.AddPackage);
        Assert.Contains("Microsoft.Data.SqlClient", step.Body);
        Assert.Contains("SQL Server", step.Body);
        Assert.Contains(step.IdeOperations, o => o.Contains("NuGet パッケージの管理"));
    }

    [Fact]
    public void プロジェクト参照の手順がある()
    {
        var document = Build();
        var step = document.Steps.First(s => s.Kind == StepKind.AddProjectReference);
        Assert.Contains("Sample.Core", step.Title);
        Assert.Contains(step.IdeOperations, o => o.Contains("プロジェクト参照の追加"));
    }

    [Fact]
    public void csprojとslnは自動生成として扱う()
    {
        var document = Build();
        var configs = document.Steps.Where(s => s.Kind == StepKind.ConfigureProject).ToList();
        Assert.NotEmpty(configs);
        Assert.All(configs, step =>
        {
            Assert.True(step.IsIdeGenerated);
            Assert.Contains("自動生成", step.Body);
            Assert.False(string.IsNullOrWhiteSpace(step.CodeBlock));
        });
    }

    [Fact]
    public void フォルダー作成手順がある()
    {
        var document = Build();
        var steps = document.Steps.Where(s => s.Kind == StepKind.CreateFolder).ToList();
        Assert.NotEmpty(steps);
        Assert.Contains(steps, s => s.IdeOperations.Any(o => o.Contains("新しいフォルダー")));
    }

    [Fact]
    public void データベース手順にSQL全文が入る()
    {
        var document = Build();
        var step = document.Steps.First(s => s.Kind == StepKind.Database && s.TargetPath is not null);
        Assert.Equal("sql", step.CodeLanguage);
        Assert.Contains("CREATE TABLE dbo.t_customer", step.CodeBlock);
        Assert.Contains(step.IdeOperations, o => o.Contains("SSMS"));
    }

    [Fact]
    public void ソースファイルごとに手順ができる()
    {
        var document = Build();
        var paths = document.Steps.Where(s => s.Kind == StepKind.AddFile).Select(s => s.TargetPath).ToList();
        Assert.Contains(@"src\Sample.Core\Models\Customer.cs", paths);
        Assert.Contains(@"src\Sample.Core\Repositories\CustomerRepository.cs", paths);
        Assert.Contains(@"src\Sample.App\Forms\MainForm.cs", paths);
        Assert.Contains(@"src\Sample.App\Program.cs", paths);
    }

    [Fact]
    public void ファイル手順にコードと解説と操作が揃う()
    {
        var document = Build();
        var step = document.Steps.First(s => s.TargetPath == @"src\Sample.Core\Models\Customer.cs");
        Assert.Equal(TestData.CustomerModelContent, step.CodeBlock);
        Assert.Equal("csharp", step.CodeLanguage);
        Assert.NotEmpty(step.IdeOperations);
        Assert.False(string.IsNullOrWhiteSpace(step.Explanation));
        Assert.NotEmpty(step.CheckPoints);
    }

    [Fact]
    public void ファイル手順が教える順番どおりに並ぶ()
    {
        var document = Build();
        var steps = document.Steps.Where(s => s.Kind == StepKind.AddFile).ToList();
        var model = steps.FindIndex(s => s.TargetPath!.EndsWith("Customer.cs"));
        var repository = steps.FindIndex(s => s.TargetPath!.EndsWith("CustomerRepository.cs"));
        var form = steps.FindIndex(s => s.TargetPath!.EndsWith("MainForm.cs"));
        var program = steps.FindIndex(s => s.TargetPath!.EndsWith("Program.cs"));
        Assert.True(model < repository);
        Assert.True(repository < form);
        Assert.True(form < program);
    }

    [Fact]
    public void Designerとresxは自動生成の手順として出る()
    {
        var document = Build();
        var designer = document.Steps.First(s => s.TargetPath == @"src\Sample.App\Forms\MainForm.Designer.cs");
        Assert.Equal(StepKind.IdeGenerated, designer.Kind);
        Assert.True(designer.IsIdeGenerated);
        Assert.Contains("手で作らない", designer.Title);
        Assert.Contains("自動生成", designer.Body);

        Assert.Contains(document.Steps, s => s.TargetPath == @"src\Sample.App\Forms\MainForm.resx");
    }

    [Fact]
    public void Designerの手順はフォームの直後に来る()
    {
        var document = Build();
        var form = document.Steps.First(s => s.TargetPath == @"src\Sample.App\Forms\MainForm.cs");
        var designer = document.Steps.First(s => s.TargetPath == @"src\Sample.App\Forms\MainForm.Designer.cs");
        Assert.Equal(form.StepNo + 1, designer.StepNo);
    }

    [Fact]
    public void ビルドで生成されるファイルの章がある()
    {
        var document = Build();
        var step = document.Steps.First(s => s.Kind == StepKind.IdeGenerated && s.TargetPath is null);
        Assert.Contains("GlobalUsings.g.cs", step.Body);
        Assert.Contains("obj フォルダー", step.Body);
        Assert.Contains("bin フォルダー", step.Body);
        Assert.Contains(step.Pitfalls, p => p.Contains(".gitignore"));
    }

    [Fact]
    public void 自動生成の章を省ける()
    {
        var document = Build(new TutorialOptions { IncludeIdeGeneratedChapter = false });
        Assert.DoesNotContain(document.Chapters, c => c.Title.Contains("ビルドで自動生成"));
    }

    [Fact]
    public void まだ作っていない型があると確認欄に注意が出る()
    {
        var document = Build();
        var step = document.Steps.First(s => s.TargetPath == @"src\Sample.App\Forms\MainForm.cs");
        Assert.Contains(step.CheckPoints, c => c.Contains("ビルド"));
    }

    [Fact]
    public void つまずきやすい点が生成される()
    {
        var document = Build();
        var form = document.Steps.First(s => s.TargetPath == @"src\Sample.App\Forms\MainForm.cs");
        Assert.Contains(form.Pitfalls, p => p.Contains("partial"));
        Assert.Contains(form.Pitfalls, p => p.Contains("InitializeComponent"));
    }

    [Fact]
    public void 日本語を含むファイルには文字コードの注意が付く()
    {
        var document = Build();
        var step = document.Steps.First(s => s.TargetPath == @"src\Sample.Core\Models\Customer.cs");
        Assert.Contains(step.Pitfalls, p => p.Contains("UTF-8"));
    }

    [Fact]
    public void テストの章がある()
    {
        var document = Build();
        Assert.Contains(document.Chapters, c => c.Title.Contains("単体テスト"));
        Assert.Contains(document.Steps, s => s.TargetPath == @"tests\Sample.Tests\CustomerTests.cs");
    }

    [Fact]
    public void テストを除外できる()
    {
        var document = Build(new TutorialOptions { IncludeTests = false });
        Assert.DoesNotContain(document.Chapters, c => c.Title.Contains("単体テスト"));
        Assert.DoesNotContain(document.Steps, s => s.TargetPath == @"tests\Sample.Tests\CustomerTests.cs");
    }

    [Fact]
    public void 用語集の章に検出した用語が入る()
    {
        var document = Build();
        Assert.Contains(document.Chapters, c => c.Title.Contains("用語集"));
        Assert.Contains(document.Terms, t => t.Term == "クラス");
        Assert.DoesNotContain(document.Terms, t => t.Term == "存在しない文法");
    }

    [Fact]
    public void 用語集を省ける()
    {
        var document = Build(new TutorialOptions { IncludeGlossary = false });
        Assert.DoesNotContain(document.Chapters, c => c.Title.Contains("用語集"));
        Assert.Empty(document.Terms);
    }

    [Fact]
    public void ビルドエラーと実行時エラーの章がある()
    {
        var document = Build();
        var steps = document.Steps.Where(s => s.Kind == StepKind.Troubleshoot).ToList();
        Assert.Equal(2, steps.Count);
        Assert.Contains(steps, s => s.Body!.Contains("CS0246"));
        Assert.Contains(steps, s => s.Body!.Contains("SqlException"));
    }

    [Fact]
    public void 実行手順に接続文字列の確認が入る()
    {
        var document = Build();
        var step = document.Steps.First(s => s.Title.Contains("接続文字列"));
        Assert.Contains(step.IdeOperations, o => o.Contains("SQLEXPRESS"));
    }

    [Fact]
    public void 画面ごとの動作確認がある()
    {
        var document = Build();
        var step = document.Steps.First(s => s.Title.Contains("画面ごとの動作確認"));
        Assert.Contains("MainForm", step.Body);
    }

    [Fact]
    public void オプションがJSONとして残る()
    {
        var document = Build();
        Assert.Contains("IncludeGlossary", document.OptionsJson);
    }

    [Fact]
    public void ドキュメントは既定では手順にしない()
    {
        var options = TutorialOptions.Default;
        var file = new SourceFileRecord { Role = FileRole.Document };
        Assert.False(TutorialBuilder.IsCodeStepTarget(file, options));
        Assert.True(TutorialBuilder.IsCodeStepTarget(file, new TutorialOptions { IncludeDocuments = true }));
    }

    [Fact]
    public void 既定の名前空間を推定する()
    {
        var analysis = TestData.BuildAnalysis();
        var file = analysis.FindByPath(@"src\Sample.App\Forms\MainForm.cs")!;
        Assert.Equal("Sample.App.Forms", TutorialBuilder.BuildExpectedNamespace(analysis, file));
    }

    [Fact]
    public void フォームに付随するファイルを見つける()
    {
        var analysis = TestData.BuildAnalysis();
        var form = analysis.FindByPath(@"src\Sample.App\Forms\MainForm.cs")!;
        var companions = TutorialBuilder.FindCompanions(analysis, form);
        Assert.Equal(2, companions.Count);
        Assert.Equal(FileRole.Designer, companions[0].Role);
    }

    [Fact]
    public void 解析結果がnullなら例外になる()
    {
        var builder = new TutorialBuilder();
        Assert.Throws<ArgumentNullException>(() => builder.Build(null!));
    }
}
