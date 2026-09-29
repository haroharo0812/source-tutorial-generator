using SourceTutor.Core.Analysis;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

public class ExplainerDetailTests
{
    [Theory]
    [InlineData("ToString", "To", true)]
    [InlineData("TotalLines", "To", false)]
    [InlineData("ScannedAt", "Scan", false)]
    [InlineData("Scan", "Scan", true)]
    [InlineData("CreatedAt", "Create", false)]
    [InlineData("CreateProject", "Create", true)]
    [InlineData("Is", "Is", true)]
    public void 語の切れ目まで見て前方一致を判定する(string name, string prefix, bool expected)
    {
        Assert.Equal(expected, CodeExplainer.StartsWithWord(name, prefix));
    }

    [Theory]
    [InlineData("TotalLines")]
    [InlineData("ScannedAt")]
    [InlineData("CreatedAt")]
    public void プロパティに動詞の推測を当てない(string name)
    {
        var element = new CodeElementNode { Kind = CodeElementKind.Property, Name = name };
        Assert.Equal("この型が持つ値の出し入れ口", CodeExplainer.DescribeByName(element));
    }

    [Fact]
    public void boolを表すプロパティは状態として説明する()
    {
        var element = new CodeElementNode { Kind = CodeElementKind.Property, Name = "IsIdeGenerated" };
        Assert.Contains("true / false", CodeExplainer.DescribeByName(element));
    }

    [Fact]
    public void メソッドには動詞の推測を当てる()
    {
        var element = new CodeElementNode { Kind = CodeElementKind.Method, Name = "GetFiles" };
        Assert.Equal("値を取り出す処理", CodeExplainer.DescribeByName(element));
    }

    [Fact]
    public void 本文が保存されていないファイルは入手方法を書く()
    {
        var scan = TestData.BuildScanResult();
        var big = scan.Files.First(f => f.FileName == "Customer.cs");
        big.Content = string.Empty;
        big.ByteSize = 2_000_000;
        big.Summary = "サイズが 1,953 KB のため本文は保存していません。";

        var analysis = new SolutionAnalyzer(TestData.BuildGlossary()).Analyze(scan, "Sample");
        var document = new TutorialBuilder().Build(analysis);

        var step = document.Steps.First(s => s.TargetPath == @"src\Sample.Core\Models\Customer.cs");
        Assert.Null(step.CodeBlock);
        Assert.Contains("本文を保存していません", step.Body);
        Assert.Contains(step.CheckPoints, c => c.Contains("サイズと行数"));
    }

    [Fact]
    public void 層の並びは連番で表示する()
    {
        var document = new TutorialBuilder().Build(TestData.BuildAnalysis());
        var overview = document.Steps.First();
        Assert.Contains("　 1. ", overview.Body);
        Assert.Contains("　 2. ", overview.Body);
    }

    [Fact]
    public void 見た目の共通設定は画面の土台として扱う()
    {
        Assert.Equal(CodeLayer.UiSupport,
            FileClassifier.DetectLayer(@"src\App\UiTheme.cs", FileRole.Source, null));
        Assert.Equal(CodeLayer.UiSupport,
            FileClassifier.DetectLayer(@"src\App\FormLayout.cs", FileRole.Source, null));
    }

    [Fact]
    public void 判定できない層は共通の道具より後で画面より前に置く()
    {
        Assert.True((int)CodeLayer.Utility < (int)CodeLayer.Other);
        Assert.True((int)CodeLayer.Other < (int)CodeLayer.UiForm);
        Assert.True((int)CodeLayer.Other < (int)CodeLayer.EntryPoint);
    }

    [Fact]
    public void デザイナーが無いフォームはコードだけで組む案内を出す()
    {
        var file = new SourceFileRecord
        {
            RelativePath = @"src\App\Forms\MainForm.cs",
            FileName = "MainForm.cs",
            Role = FileRole.WinFormsForm,
            Language = LanguageKind.CSharp,
        };
        var rule = new ItemTemplateRule { TemplateName = "フォーム", DialogPath = "[C#] > [Windows Forms]" };

        var withDesigner = VisualStudioGuide.AddFile(file, rule, "App", designerFilesExpected: true);
        var withoutDesigner = VisualStudioGuide.AddFile(file, rule, "App", designerFilesExpected: false);

        Assert.DoesNotContain(withDesigner, s => s.Contains("コードだけで組んでいる"));
        Assert.Contains(withoutDesigner, s => s.Contains("コードだけで組んでいる"));
        Assert.Contains(withoutDesigner, s => s.Contains("MainForm.Designer.cs"));
    }
}
