using SourceTutor.Core.Analysis;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

public class FileClassifierTests
{
    [Theory]
    [InlineData(".cs", LanguageKind.CSharp)]
    [InlineData(".SQL", LanguageKind.Sql)]
    [InlineData(".csproj", LanguageKind.MsBuild)]
    [InlineData(".sln", LanguageKind.Solution)]
    [InlineData(".json", LanguageKind.Json)]
    [InlineData(".resx", LanguageKind.Resx)]
    [InlineData(".zzz", LanguageKind.Unknown)]
    public void 拡張子から言語を判定する(string extension, LanguageKind expected)
    {
        Assert.Equal(expected, FileClassifier.DetectLanguage(extension));
    }

    [Theory]
    [InlineData(LanguageKind.CSharp, "csharp")]
    [InlineData(LanguageKind.MsBuild, "xml")]
    [InlineData(LanguageKind.Solution, "text")]
    public void コードフェンスの言語名を返す(LanguageKind language, string expected)
    {
        Assert.Equal(expected, FileClassifier.ToFenceLanguage(language));
    }

    [Theory]
    [InlineData(@"src\App\Forms\MainForm.Designer.cs")]
    [InlineData(@"src\App\obj\Debug\net10.0\App.AssemblyInfo.cs")]
    [InlineData(@"src\App\obj\Debug\net10.0\App.GlobalUsings.g.cs")]
    [InlineData(@"Sample.sln")]
    [InlineData(@"src\App\App.csproj")]
    [InlineData(@"src\App\Forms\MainForm.resx")]
    [InlineData(@"src\App\Properties\AssemblyInfo.cs")]
    public void IDE生成ファイルを判定する(string path)
    {
        Assert.True(FileClassifier.IsIdeGenerated(path, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Theory]
    [InlineData(@"src\App\Forms\MainForm.cs")]
    [InlineData(@"src\Core\Models\Customer.cs")]
    [InlineData(@"db\01_schema.sql")]
    public void 手で書くファイルはIDE生成と判定しない(string path)
    {
        Assert.False(FileClassifier.IsIdeGenerated(path, out var reason));
        Assert.Null(reason);
    }

    [Fact]
    public void binフォルダー直下のファイルも生成物と判定する()
    {
        Assert.True(FileClassifier.IsIdeGenerated(@"src\App\bin\Debug\net10.0\App.dll.config", out _));
    }

    [Fact]
    public void フォーム継承クラスをフォームと判定する()
    {
        var syntax = CSharpParser.Parse(TestData.MainFormContent);
        var role = FileClassifier.DetectRole(@"src\App\Forms\MainForm.cs", LanguageKind.CSharp, syntax, false);
        Assert.Equal(FileRole.WinFormsForm, role);
    }

    [Fact]
    public void Mainを持つファイルを起動ファイルと判定する()
    {
        var syntax = CSharpParser.Parse(TestData.ProgramContent);
        var role = FileClassifier.DetectRole(@"src\App\Program.cs", LanguageKind.CSharp, syntax, false);
        Assert.Equal(FileRole.EntryPoint, role);
    }

    [Fact]
    public void テストコードをテストと判定する()
    {
        var syntax = CSharpParser.Parse(TestData.TestContent);
        var role = FileClassifier.DetectRole(@"tests\Sample.Tests\CustomerTests.cs", LanguageKind.CSharp, syntax, false);
        Assert.Equal(FileRole.Test, role);
    }

    [Fact]
    public void Designerファイルをデザイナー生成と判定する()
    {
        var role = FileClassifier.DetectRole(@"src\App\Forms\MainForm.Designer.cs", LanguageKind.CSharp, null, true);
        Assert.Equal(FileRole.Designer, role);
    }

    [Theory]
    [InlineData(@"src\Core\Models\Customer.cs", CodeLayer.Model)]
    [InlineData(@"src\Core\Repositories\CustomerRepository.cs", CodeLayer.Repository)]
    [InlineData(@"src\Core\Services\OrderService.cs", CodeLayer.Service)]
    [InlineData(@"src\Core\Data\SqlDatabase.cs", CodeLayer.DataAccess)]
    [InlineData(@"src\Core\Common\StringHelper.cs", CodeLayer.Utility)]
    public void フォルダー名から層を判定する(string path, CodeLayer expected)
    {
        Assert.Equal(expected, FileClassifier.DetectLayer(path, FileRole.Source, null));
    }

    [Fact]
    public void プロジェクト直下のModelsフォルダーも層として判定する()
    {
        Assert.Equal(CodeLayer.Model, FileClassifier.DetectLayer(@"Models\Customer.cs", FileRole.Source, null));
    }

    [Theory]
    [InlineData(FileRole.Solution, CodeLayer.Solution)]
    [InlineData(FileRole.ProjectFile, CodeLayer.ProjectFile)]
    [InlineData(FileRole.SqlScript, CodeLayer.Database)]
    [InlineData(FileRole.EntryPoint, CodeLayer.EntryPoint)]
    [InlineData(FileRole.WinFormsForm, CodeLayer.UiForm)]
    [InlineData(FileRole.Test, CodeLayer.Test)]
    public void 役割から層が決まる(FileRole role, CodeLayer expected)
    {
        Assert.Equal(expected, FileClassifier.DetectLayer(@"any\path\File.cs", role, null));
    }

    [Fact]
    public void プロパティだけのクラスはモデルとみなす()
    {
        var syntax = CSharpParser.Parse(TestData.CustomerModelContent);
        Assert.Equal(CodeLayer.Model, FileClassifier.DetectLayer(@"src\Core\Customer.cs", FileRole.Source, syntax));
    }

    [Fact]
    public void 層と役割に日本語名がある()
    {
        foreach (CodeLayer layer in Enum.GetValues<CodeLayer>())
        {
            Assert.False(string.IsNullOrWhiteSpace(FileClassifier.DescribeLayer(layer)));
        }

        foreach (FileRole role in Enum.GetValues<FileRole>())
        {
            Assert.False(string.IsNullOrWhiteSpace(FileClassifier.DescribeRole(role)));
        }
    }
}

public class ItemTemplateResolverTests
{
    private static List<ItemTemplateRule> Rules() =>
    [
        new()
        {
            MatchKind = "filename", MatchValue = "Program.cs", Language = "CSharp", TemplateName = "クラス",
            DialogPath = "[C#] > [コード] > [クラス]", Priority = 10,
        },
        new()
        {
            MatchKind = "role", MatchValue = "WinFormsForm", Language = "CSharp",
            TemplateName = "フォーム (Windows フォーム)",
            DialogPath = "[C#] > [Windows Forms] > [フォーム (Windows フォーム)]", Priority = 20,
        },
        new()
        {
            MatchKind = "role", MatchValue = "Interface", Language = "CSharp", TemplateName = "インターフェイス",
            DialogPath = "[C#] > [コード] > [インターフェイス]", Priority = 30,
        },
        new()
        {
            MatchKind = "extension", MatchValue = ".cs", Language = "CSharp", TemplateName = "クラス",
            DialogPath = "[C#] > [コード] > [クラス]", Priority = 100,
        },
        new()
        {
            MatchKind = "extension", MatchValue = ".sql", Language = "Sql", TemplateName = "テキスト ファイル",
            DialogPath = "[全般] > [テキスト ファイル]", Priority = 100,
        },
    ];

    [Fact]
    public void 役割の一致を拡張子より優先する()
    {
        var resolver = new ItemTemplateResolver(Rules());
        var file = new SourceFileRecord
        {
            FileName = "MainForm.cs", Extension = ".cs", Role = FileRole.WinFormsForm, Language = LanguageKind.CSharp,
        };
        Assert.Equal("フォーム (Windows フォーム)", resolver.Resolve(file).TemplateName);
    }

    [Fact]
    public void ファイル名の一致を最優先する()
    {
        var resolver = new ItemTemplateResolver(Rules());
        var file = new SourceFileRecord
        {
            FileName = "Program.cs", Extension = ".cs", Role = FileRole.EntryPoint, Language = LanguageKind.CSharp,
        };
        Assert.Equal("[C#] > [コード] > [クラス]", resolver.Resolve(file).DialogPath);
    }

    [Fact]
    public void インターフェイスだけのファイルはインターフェイステンプレートになる()
    {
        var resolver = new ItemTemplateResolver(Rules());
        var file = new SourceFileRecord
        {
            FileName = "IThing.cs", Extension = ".cs", Role = FileRole.Source, Language = LanguageKind.CSharp,
        };
        file.Elements.AddRange(CSharpParser
            .Parse("namespace A;\npublic interface IThing { void Do(); }").Elements);
        Assert.Equal("インターフェイス", resolver.Resolve(file).TemplateName);
    }

    [Fact]
    public void 一致するルールが無ければ既定値を使う()
    {
        var resolver = new ItemTemplateResolver(Rules());
        var file = new SourceFileRecord
        {
            FileName = "notes.md", Extension = ".md", Role = FileRole.Document, Language = LanguageKind.Markdown,
        };
        var rule = resolver.Resolve(file);
        Assert.Equal("テキスト ファイル", rule.TemplateName);
        Assert.Equal("fallback", rule.MatchKind);
    }

    [Fact]
    public void ルールが空でもCSファイルにはクラステンプレートを返す()
    {
        var resolver = new ItemTemplateResolver();
        var file = new SourceFileRecord
        {
            FileName = "A.cs", Extension = ".cs", Role = FileRole.Source, Language = LanguageKind.CSharp,
        };
        Assert.Equal("クラス", resolver.Resolve(file).TemplateName);
    }
}
