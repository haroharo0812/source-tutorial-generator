using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

public class DependencyAnalyzerTests
{
    [Theory]
    [InlineData(@"src\App\App.csproj", @"..\Core\Core.csproj", @"src\Core\Core.csproj")]
    [InlineData(@"src\App\App.csproj", @"..\..\tests\T\T.csproj", @"tests\T\T.csproj")]
    [InlineData(@"App.csproj", @"Core\Core.csproj", @"Core\Core.csproj")]
    public void 相対パスをルート基準に直す(string from, string reference, string expected)
    {
        Assert.Equal(expected, DependencyAnalyzer.ResolveRelative(from, reference));
    }

    [Fact]
    public void 依存先が先に来るように並べ替える()
    {
        var items = new[] { "c", "a", "b" };
        var dependencies = new Dictionary<string, string[]>
        {
            ["a"] = ["b"],
            ["b"] = ["c"],
            ["c"] = [],
        };

        var sorted = DependencyAnalyzer.TopologicalSort(items, x => dependencies[x], x => x, out var cycles);
        Assert.Equal(new[] { "c", "b", "a" }, sorted);
        Assert.Empty(cycles);
    }

    [Fact]
    public void 循環参照があっても全件返す()
    {
        var items = new[] { "a", "b" };
        var dependencies = new Dictionary<string, string[]>
        {
            ["a"] = ["b"],
            ["b"] = ["a"],
        };

        var sorted = DependencyAnalyzer.TopologicalSort(items, x => dependencies[x], x => x, out var cycles);
        Assert.Equal(2, sorted.Count);
        Assert.NotEmpty(cycles);
    }

    [Fact]
    public void 型名からファイルを引ける索引を作る()
    {
        var analysis = TestData.BuildAnalysis();
        var index = DependencyAnalyzer.BuildTypeIndex(analysis.Files);
        Assert.Equal(@"src\Sample.Core\Models\Customer.cs", index["Customer"].RelativePath);
        Assert.Equal(@"src\Sample.Core\Repositories\CustomerRepository.cs", index["CustomerRepository"].RelativePath);
    }

    [Fact]
    public void partialの手書き側を索引に採用する()
    {
        var analysis = TestData.BuildAnalysis();
        var index = DependencyAnalyzer.BuildTypeIndex(analysis.Files);
        Assert.Equal(@"src\Sample.App\Forms\MainForm.cs", index["MainForm"].RelativePath);
    }

    [Fact]
    public void 型参照から依存関係を作る()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.Contains(analysis.Dependencies, d =>
            d.Kind == DependencyKind.TypeReference
            && d.FromPath == @"src\Sample.App\Forms\MainForm.cs"
            && d.ToPath == @"src\Sample.Core\Repositories\CustomerRepository.cs");
    }

    [Fact]
    public void 自分自身への参照は作らない()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.DoesNotContain(analysis.Dependencies, d => d.FromPath == d.ToPath);
    }

    [Fact]
    public void プロジェクト参照とパッケージ参照を依存に含める()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.Contains(analysis.Dependencies, d => d.Kind == DependencyKind.ProjectReference);
        Assert.Contains(analysis.Dependencies, d =>
            d.Kind == DependencyKind.PackageReference && d.Detail!.StartsWith("Microsoft.Data.SqlClient"));
    }

    [Fact]
    public void 教える順番は層の順になる()
    {
        var analysis = TestData.BuildAnalysis();
        var ordered = analysis.TeachOrderedFiles.ToList();
        var layers = ordered.Select(f => (int)f.Layer).ToList();
        Assert.Equal(layers.OrderBy(x => x), layers);
        Assert.All(ordered, file => Assert.True(file.TeachOrder > 0));
    }

    [Fact]
    public void モデルはリポジトリより先に作る()
    {
        var analysis = TestData.BuildAnalysis();
        var model = analysis.FindByPath(@"src\Sample.Core\Models\Customer.cs")!;
        var repository = analysis.FindByPath(@"src\Sample.Core\Repositories\CustomerRepository.cs")!;
        var form = analysis.FindByPath(@"src\Sample.App\Forms\MainForm.cs")!;
        var program = analysis.FindByPath(@"src\Sample.App\Program.cs")!;
        Assert.True(model.TeachOrder < repository.TeachOrder);
        Assert.True(repository.TeachOrder < form.TeachOrder);
        Assert.True(form.TeachOrder < program.TeachOrder);
    }

    [Fact]
    public void ソリューションとプロジェクトファイルが最初に来る()
    {
        var analysis = TestData.BuildAnalysis();
        var first = analysis.TeachOrderedFiles.First();
        Assert.Equal(FileRole.Solution, first.Role);
    }

    [Fact]
    public void 参照されるプロジェクトが先にビルドされる順になる()
    {
        var analysis = TestData.BuildAnalysis();
        var core = analysis.FindByPath(@"src\Sample.Core\Sample.Core.csproj")!;
        var app = analysis.FindByPath(@"src\Sample.App\Sample.App.csproj")!;
        Assert.True(core.TeachOrder < app.TeachOrder);
    }
}

public class SolutionAnalyzerTests
{
    [Fact]
    public void 全ファイルを解析結果に取り込む()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.Equal(13, analysis.Files.Count);
        Assert.Equal("Sample", analysis.ProjectName);
    }

    [Fact]
    public void プロジェクトとソリューションを読み取る()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.Equal(3, analysis.Projects.Count);
        Assert.NotNull(analysis.Solution);
        Assert.Equal("Sample", analysis.Solution!.Name);
    }

    [Fact]
    public void 種別を推定する()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.Contains("Windows フォーム アプリ", analysis.DetectedKind);
        Assert.Contains("SQL Server 利用", analysis.DetectedKind);
    }

    [Fact]
    public void 所属プロジェクトを割り当てる()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.Equal("Sample.Core", analysis.FindByPath(@"src\Sample.Core\Models\Customer.cs")!.OwningProject);
        Assert.Equal("Sample.App", analysis.FindByPath(@"src\Sample.App\Forms\MainForm.cs")!.OwningProject);
        Assert.Equal("Sample.Tests", analysis.FindByPath(@"tests\Sample.Tests\CustomerTests.cs")!.OwningProject);
    }

    [Fact]
    public void フォルダー一覧を浅い順に並べる()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.Contains(@"src\Sample.Core", analysis.Folders);
        Assert.Contains(@"src\Sample.Core\Models", analysis.Folders);
        var depths = analysis.Folders.Select(f => f.Count(c => c == '\\')).ToList();
        Assert.Equal(depths.OrderBy(x => x), depths);
    }

    [Fact]
    public void IDE生成ファイルに理由が付く()
    {
        var analysis = TestData.BuildAnalysis();
        var designer = analysis.FindByPath(@"src\Sample.App\Forms\MainForm.Designer.cs")!;
        Assert.True(designer.IsIdeGenerated);
        Assert.Contains("デザイナー", designer.IdeReason);
    }

    [Fact]
    public void SQLファイルからテーブルを構造として取り出す()
    {
        var analysis = TestData.BuildAnalysis();
        var sql = analysis.FindByPath(@"db\01_schema.sql")!;
        Assert.Equal(2, sql.Elements.Count(e => e.Kind == CodeElementKind.SqlTable));
    }

    [Fact]
    public void 要約が全ファイルに入る()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.All(analysis.Files, file => Assert.False(string.IsNullOrWhiteSpace(file.Summary)));
    }

    [Fact]
    public void ソース内にある用語だけを抽出する()
    {
        var analysis = TestData.BuildAnalysis();
        var terms = analysis.DetectedTerms.Select(t => t.Term).ToList();
        Assert.Contains("クラス", terms);
        Assert.Contains("ソリューション", terms);
        Assert.Contains("ADO.NET", terms);
        Assert.Contains("主キー", terms);
        Assert.DoesNotContain("存在しない文法", terms);
    }

    [Fact]
    public void 用語辞書が空でも解析できる()
    {
        var analysis = new SolutionAnalyzer().Analyze(TestData.BuildScanResult(), "Sample");
        Assert.Empty(analysis.DetectedTerms);
        Assert.NotEmpty(analysis.Files);
    }

    [Fact]
    public void ログを残す()
    {
        var analysis = TestData.BuildAnalysis();
        Assert.Contains(analysis.Logs, log => log.Category == "解析");
    }
}
