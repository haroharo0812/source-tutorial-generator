using SourceTutor.Core.Analysis;

namespace SourceTutor.Tests;

public class ProjectFileParserTests
{
    [Fact]
    public void 対象フレームワークと出力種別を読み取る()
    {
        var project = ProjectFileParser.ParseProject(@"src\Sample.App\Sample.App.csproj", TestData.AppProjectContent);
        Assert.Equal("net10.0-windows", project.TargetFramework);
        Assert.Equal("WinExe", project.OutputType);
        Assert.True(project.UseWindowsForms);
        Assert.Equal("Sample.App", project.Name);
    }

    [Fact]
    public void NuGetパッケージとバージョンを読み取る()
    {
        var project = ProjectFileParser.ParseProject(@"src\Sample.Core\Sample.Core.csproj", TestData.CoreProjectContent);
        var package = Assert.Single(project.Packages);
        Assert.Equal("Microsoft.Data.SqlClient", package.PackageId);
        Assert.Equal("7.1.0", package.Version);
        Assert.Contains("SQL Server", package.Purpose);
    }

    [Fact]
    public void プロジェクト参照を読み取る()
    {
        var project = ProjectFileParser.ParseProject(@"src\Sample.App\Sample.App.csproj", TestData.AppProjectContent);
        Assert.Equal(@"..\Sample.Core\Sample.Core.csproj", Assert.Single(project.ProjectReferences));
    }

    [Fact]
    public void テストプロジェクトを判定する()
    {
        var project = ProjectFileParser.ParseProject(@"tests\Sample.Tests\Sample.Tests.csproj",
            TestData.TestProjectContent);
        Assert.True(project.IsTestProject);
        Assert.Equal("xUnit テスト プロジェクト", project.TemplateName);
    }

    [Theory]
    [InlineData(TestDataTemplates.WinForms, "Windows フォーム アプリ")]
    [InlineData(TestDataTemplates.Library, "クラス ライブラリ")]
    [InlineData(TestDataTemplates.Console, "コンソール アプリ")]
    public void テンプレート名を推定する(string content, string expected)
    {
        var project = ProjectFileParser.ParseProject(@"a\b.csproj", content);
        Assert.Equal(expected, project.TemplateName);
    }

    [Fact]
    public void その他のプロパティも保持する()
    {
        var project = ProjectFileParser.ParseProject(@"src\Sample.Core\Sample.Core.csproj", TestData.CoreProjectContent);
        Assert.Equal("enable", project.Properties["Nullable"]);
        Assert.True(project.ImplicitUsings);
        Assert.Equal("Sample.Core", project.RootNamespace);
    }

    [Fact]
    public void 壊れたXMLでも正規表現で拾う()
    {
        var content = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net8.0</TargetFramework>";
        var project = ProjectFileParser.ParseProject(@"a\b.csproj", content);
        Assert.Equal("net8.0", project.TargetFramework);
    }

    [Fact]
    public void ソリューションからプロジェクトのパスを読み取る()
    {
        var solution = ProjectFileParser.ParseSolution("Sample.sln", TestData.SolutionContent);
        Assert.Equal("Sample", solution.Name);
        Assert.Equal(2, solution.ProjectPaths.Count);
        Assert.Contains(@"src\Sample.Core\Sample.Core.csproj", solution.ProjectPaths);
    }

    [Fact]
    public void 知らないパッケージにも説明を返す()
    {
        Assert.False(string.IsNullOrWhiteSpace(ProjectFileParser.DescribePackage("Some.Unknown.Package")));
        Assert.Contains("Microsoft.Extensions", ProjectFileParser.DescribePackage("Microsoft.Extensions.Hosting"));
    }
}

internal static class TestDataTemplates
{
    public const string WinForms = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>WinExe</OutputType>
            <UseWindowsForms>true</UseWindowsForms>
          </PropertyGroup>
        </Project>
        """;

    public const string Library = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
        </Project>
        """;

    public const string Console = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
          </PropertyGroup>
        </Project>
        """;
}

public class SqlScriptParserTests
{
    [Fact]
    public void データベース名を読み取る()
    {
        var summary = SqlScriptParser.Parse(TestData.SchemaSqlContent);
        Assert.Equal("SampleDb", Assert.Single(summary.Databases));
    }

    [Fact]
    public void テーブルを2件読み取る()
    {
        var summary = SqlScriptParser.Parse(TestData.SchemaSqlContent);
        Assert.Equal(2, summary.Tables.Count);
        Assert.Equal("dbo.t_customer", summary.Tables[0].Name);
    }

    [Fact]
    public void 列を取り出し制約行は除く()
    {
        var summary = SqlScriptParser.Parse(TestData.SchemaSqlContent);
        var customer = summary.Tables[0];
        Assert.Equal(3, customer.Columns.Count);
        Assert.StartsWith("customer_id", customer.Columns[0]);
        Assert.DoesNotContain(customer.Columns, c => c.StartsWith("CONSTRAINT"));
    }

    [Fact]
    public void 主キーと外部キーとIDENTITYを判定する()
    {
        var summary = SqlScriptParser.Parse(TestData.SchemaSqlContent);
        Assert.True(summary.Tables[0].HasPrimaryKey);
        Assert.True(summary.Tables[0].HasIdentity);
        Assert.False(summary.Tables[0].HasForeignKey);
        Assert.True(summary.Tables[1].HasForeignKey);
    }

    [Fact]
    public void INSERTとGOの数を数える()
    {
        var summary = SqlScriptParser.Parse(TestData.SchemaSqlContent);
        Assert.True(summary.HasInsert);
        Assert.Equal(5, summary.BatchCount);
    }

    [Fact]
    public void コメントの中のCREATETABLEは拾わない()
    {
        var summary = SqlScriptParser.Parse("-- CREATE TABLE dummy (a int)\nCREATE TABLE real_table (a int);");
        Assert.Equal("real_table", Assert.Single(summary.Tables).Name);
    }

    [Fact]
    public void ビューやプロシージャも読み取る()
    {
        var summary = SqlScriptParser.Parse("CREATE VIEW v_a AS SELECT 1; CREATE OR ALTER PROCEDURE dbo.p_b AS SELECT 1;");
        Assert.Contains(summary.Modules, m => m.Kind == "ビュー" && m.Name == "v_a");
        Assert.Contains(summary.Modules, m => m.Kind == "ストアドプロシージャ" && m.Name == "dbo.p_b");
    }

    [Fact]
    public void 角かっこ付きの名前を外す()
    {
        var summary = SqlScriptParser.Parse("CREATE TABLE [dbo].[t_x] (a int);");
        Assert.Equal("dbo.t_x", Assert.Single(summary.Tables).Name);
    }

    [Fact]
    public void 構造要素に変換できる()
    {
        var summary = SqlScriptParser.Parse(TestData.SchemaSqlContent);
        var elements = SqlScriptParser.ToElements(summary);
        Assert.Equal(2, elements.Count);
        Assert.Equal(3, elements[0].Children.Count);
        Assert.Equal("customer_id", elements[0].Children[0].Name);
    }

    [Fact]
    public void 空の内容でも落ちない()
    {
        var summary = SqlScriptParser.Parse(string.Empty);
        Assert.Empty(summary.Tables);
    }
}
