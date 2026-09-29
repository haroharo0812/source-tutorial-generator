using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

/// <summary>
/// フォルダー名が層を表していないソース（1 つのクラス ライブラリにエンジン一式が入っているもの）でも、
/// ファイルが内容に合った章へ振り分けられることを確かめる。
/// </summary>
public class ChapterAssignmentTests
{
    private const string InterpolatedHoleSource = """
        namespace Engine;

        public sealed class StatementResult
        {
            public int RowCount = -1;
            public string Verb;
            public string Feedback => $"{RowCount} row{(RowCount == 1 ? "" : "s")} {Verb}.";
        }

        public sealed partial class Executor
        {
            public void Run() { }
        }
        """;

    [Fact]
    public void 補間文字列の穴の中の文字列を閉じ引用符と誤認しない()
    {
        var masked = CodeMasker.MaskCSharp(InterpolatedHoleSource);
        Assert.Equal(masked.Count(c => c == '{'), masked.Count(c => c == '}'));
        Assert.DoesNotContain("row", masked);
        Assert.Contains("public void Run()", masked);
    }

    [Fact]
    public void 補間文字列があっても起動ファイルと誤判定しない()
    {
        var syntax = CSharpParser.Parse(InterpolatedHoleSource);
        Assert.False(syntax.HasEntryPoint);
        Assert.Contains("StatementResult", syntax.DeclaredTypeNames);
        Assert.Contains("Executor", syntax.DeclaredTypeNames);
    }

    [Theory]
    [InlineData("var a = $@\"C:\\{name}\\\"\"x\"\"\"; class B { }")]
    [InlineData("var a = @$\"{x} \"\"q\"\" {{lit}}\"; class B { }")]
    [InlineData("var a = $\"{{ {(ok ? $\"{n}\" : \"-\")} }}\"; class B { }")]
    [InlineData("var a = $$\"\"\"{ \"x\": {{v}} }\"\"\"; class B { }")]
    public void いろいろな補間文字列の後ろのコードが残る(string source)
    {
        var masked = CodeMasker.MaskCSharp(source);
        Assert.EndsWith("class B { }", masked);
        Assert.Equal(1, masked.Count(c => c == '{'));
    }

    [Fact]
    public void 名前の途中にDatabaseを含むだけの型はデータベース接続にしない()
    {
        var syntax = CSharpParser.Parse("""
            namespace Engine;
            public abstract class Statement { public string Sql; }
            public sealed class AlterDatabaseStmt : Statement { public string Action; }
            public sealed class CreateTableStmt : Statement { public string Name; }
            """);
        Assert.Equal(CodeLayer.Model, FileClassifier.DetectLayer(@"src\Engine\Ast.cs", FileRole.Source, syntax));
    }

    [Theory]
    [InlineData("Parser.cs", "public sealed partial class Parser { void A() { } }", CodeLayer.Service)]
    [InlineData("Parser.Query.cs", "public sealed partial class Parser { void A() { } }", CodeLayer.Service)]
    [InlineData("SqlPlusFormatter.cs",
        "public sealed class SqlPlusSettings { public int X; } public static class SqlPlusFormatter { static void A() { } }",
        CodeLayer.Service)]
    [InlineData("ProgressStore.cs", "sealed class ProgressStore { public void Save() { } public void Load() { } }",
        CodeLayer.Repository)]
    [InlineData("DateFmt.cs", "public static class DateFmt { public static string F() { return null; } }",
        CodeLayer.Utility)]
    [InlineData("OracleException.cs",
        "public class OracleException : Exception { public int Code { get; } } public static class Ora { public static void E() { } }",
        CodeLayer.Utility)]
    [InlineData("Vec.cs",
        "public readonly record struct Vec3(double X); public readonly record struct Vec2(double X); public static class Polygon2 { public static void A() { } }",
        CodeLayer.Model)]
    [InlineData("Ui.cs", "internal static class Ui { public static void A() { } }", CodeLayer.UiSupport)]
    public void 主役の型の名前と形から層を決める(string fileName, string body, CodeLayer expected)
    {
        var syntax = CSharpParser.Parse("namespace Engine;\n" + body);
        Assert.Equal(expected, FileClassifier.DetectLayer(@"src\Engine\" + fileName, FileRole.Source, syntax));
    }

    [Fact]
    public void メソッドが多いクラスは名前で分からなくても処理の流れにする()
    {
        var methods = string.Concat(Enumerable.Range(1, 8).Select(i => $"public void M{i}() {{ }} "));
        var syntax = CSharpParser.Parse("namespace Engine;\npublic sealed class Plsql { " + methods + "}");
        Assert.Equal(CodeLayer.Service, FileClassifier.DetectLayer(@"src\Engine\Plsql.cs", FileRole.Source, syntax));
    }

    [Fact]
    public void 定数だけのstaticクラスとインターフェースはモデルにしない()
    {
        var text = CSharpParser.Parse("namespace App;\ninternal static class ReferenceText { public const string Body = \"x\"; }");
        Assert.NotEqual(CodeLayer.Model, FileClassifier.DetectLayer(@"src\App\ReferenceText.cs", FileRole.Source, text));

        var engine = CSharpParser.Parse("namespace Core;\npublic interface IOcrEngine { string Name { get; } }");
        Assert.Equal(CodeLayer.Service, FileClassifier.DetectLayer(@"src\Core\IOcrEngine.cs", FileRole.Source, engine));
    }

    [Fact]
    public void partialで分けた画面のファイルは本体と同じ章になり_画面プロジェクトの残りは画面の土台になる()
    {
        var scan = new ScanResult { RootPath = @"C:\work\Sim" };
        Add(scan, @"src\Sim.App\Sim.App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
        Add(scan, @"src\Sim.App\MainForm.cs",
            "namespace Sim.App;\npublic sealed partial class MainForm : Form { public MainForm() { } }");
        Add(scan, @"src\Sim.App\MainForm.Actions.cs",
            "namespace Sim.App;\npublic sealed partial class MainForm { void OnRun() { } }");
        Add(scan, @"src\Sim.App\Tour.cs", "namespace Sim.App;\ninternal static class Tour { public static void Run() { } }");
        Add(scan, @"src\Sim.Engine\Sim.Engine.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
        Add(scan, @"src\Sim.Engine\Tour2.cs", "namespace Sim.Engine;\ninternal static class Tour2 { public static void Run() { } }");

        var analysis = new SolutionAnalyzer().Analyze(scan, "Sim");
        CodeLayer LayerOf(string path) => analysis.Files.Single(f => f.RelativePath == path).Layer;

        Assert.Equal(CodeLayer.UiForm, LayerOf(@"src\Sim.App\MainForm.cs"));
        Assert.Equal(CodeLayer.UiForm, LayerOf(@"src\Sim.App\MainForm.Actions.cs"));
        Assert.Equal(CodeLayer.UiSupport, LayerOf(@"src\Sim.App\Tour.cs"));
        // 画面を持たないプロジェクトの残りは「その他」のまま
        Assert.Equal(CodeLayer.Other, LayerOf(@"src\Sim.Engine\Tour2.cs"));
    }

    [Fact]
    public void Web版はPages配下の残りだけを画面の土台に寄せる()
    {
        var scan = new ScanResult { RootPath = @"C:\work\Web" };
        Add(scan, @"Web.App\Web.App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk.Web\"></Project>");
        Add(scan, @"Web.App\Pages\Index.cshtml", "@page\n@model IndexModel\n<h1>Hello</h1>");
        Add(scan, @"Web.App\Pages\Index.cshtml.cs",
            "namespace Web.App.Pages;\npublic class IndexModel : PageModel { public void OnGet() { } }");
        Add(scan, @"Web.App\Pages\Procurement\RowAttrs.cs",
            "namespace Web.App.Pages;\npublic static class RowAttrs { public static string For(int s) { return null; } }");
        Add(scan, @"Web.App\Misc.cs", "namespace Web.App;\ninternal static class Misc { public static void Run() { } }");

        var analysis = new SolutionAnalyzer().Analyze(scan, "Web");
        CodeLayer LayerOf(string path) => analysis.Files.Single(f => f.RelativePath == path).Layer;

        Assert.Equal(CodeLayer.UiSupport, LayerOf(@"Web.App\Pages\Procurement\RowAttrs.cs"));
        // Pages の外の残りは画面と関係ないことがあるので「その他」のまま
        Assert.Equal(CodeLayer.Other, LayerOf(@"Web.App\Misc.cs"));
    }

    private static void Add(ScanResult scan, string relativePath, string content)
    {
        var extension = Path.GetExtension(relativePath).ToLowerInvariant();
        scan.Files.Add(new SourceFileRecord
        {
            RelativePath = relativePath,
            FileName = Path.GetFileName(relativePath),
            Extension = extension,
            Language = FileClassifier.DetectLanguage(extension),
            Content = content,
            LineCount = CodeMasker.SplitLines(content).Length,
            ByteSize = content.Length,
            Sha256 = SourceScanner.ComputeSha256(content),
        });
    }
}
