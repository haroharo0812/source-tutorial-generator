using SourceTutor.Core.Export;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.Tests;

public class ExporterTests
{
    private static TutorialDocument Document()
    {
        var analysis = TestData.BuildAnalysis();
        return new TutorialBuilder(new ItemTemplateResolver(), new CodeExplainer(TestData.BuildGlossary()))
            .Build(analysis);
    }

    [Fact]
    public void Markdownに目次と本文が出る()
    {
        var text = MarkdownExporter.Export(Document());
        Assert.StartsWith("# ", text);
        Assert.Contains("## 目次", text);
        Assert.Contains("### 手順 1", text);
        Assert.Contains("**Visual Studio での操作**", text);
    }

    [Fact]
    public void Markdownのコードはフェンスで囲まれる()
    {
        var text = MarkdownExporter.Export(Document());
        Assert.Contains("```csharp", text);
        Assert.Contains("```sql", text);
        var fences = text.Split("```").Length - 1;
        Assert.Equal(0, fences % 2);
    }

    [Fact]
    public void Markdownの確認欄はチェックボックスになる()
    {
        var text = MarkdownExporter.Export(Document());
        Assert.Contains("- [ ] ", text);
    }

    [Fact]
    public void Markdownの用語表でパイプをエスケープする()
    {
        var document = Document();
        document.Terms.Clear();
        document.Terms.Add(new GlossaryEntry { Term = "a|b", Category = "言語文法", Description = "説明|つき" });
        var text = MarkdownExporter.Export(document);
        Assert.Contains(@"| a\|b | 言語文法 | 説明\|つき |", text);
    }

    [Fact]
    public void 自動生成の手順には目印が付く()
    {
        var text = MarkdownExporter.Export(Document());
        Assert.Contains("〔このファイルは自動生成／手で作らない〕", text);
    }

    [Fact]
    public void HTMLが1枚で完結する()
    {
        var html = HtmlExporter.Export(Document());
        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("<style>", html);
        Assert.Contains("<script>", html);
        Assert.DoesNotContain("<link rel=\"stylesheet\" href=\"http", html);
        Assert.EndsWith("</html>" + Environment.NewLine, html);
    }

    [Fact]
    public void HTMLの外部リンクは新しいタブで開く()
    {
        var html = HtmlExporter.Export(Document());
        Assert.Contains("target=\"_blank\" rel=\"noopener\"", html);
        var anchors = html.Split("<a href=\"http").Length - 1;
        var targets = html.Split("target=\"_blank\"").Length - 1;
        Assert.Equal(anchors, targets);
    }

    [Fact]
    public void HTMLに目次と手順がある()
    {
        var document = Document();
        var html = HtmlExporter.Export(document);
        Assert.Contains("<nav class=\"toc\">", html);
        Assert.Contains("id=\"step-1\"", html);
        Assert.Contains($"id=\"step-{document.StepCount}\"", html);
    }

    [Fact]
    public void HTMLでコードがエスケープされる()
    {
        var document = Document();
        var html = HtmlExporter.Export(document);
        Assert.Contains("&lt;Project Sdk=&quot;Microsoft.NET.Sdk&quot;&gt;", html);
    }

    [Fact]
    public void HTMLに行番号が入る()
    {
        var html = HtmlExporter.Export(Document());
        Assert.Contains("class=\"ln\"", html);
    }

    [Fact]
    public void HTMLの自動生成手順にバッジが付く()
    {
        var html = HtmlExporter.Export(Document());
        Assert.Contains("<span class=\"badge\">自動生成／手で作らない</span>", html);
    }

    [Fact]
    public void テキスト出力に区切り線と手順が出る()
    {
        var text = TextExporter.Export(Document());
        Assert.Contains("【目次】", text);
        Assert.Contains("[ねらい]", text);
        Assert.Contains("[Visual Studio での操作]", text);
        Assert.Contains("[入力するコード]", text);
    }

    [Fact]
    public void テキスト出力のコードに行番号が付く()
    {
        var text = TextExporter.Export(Document());
        Assert.Contains("    1: ", text);
    }

    [Fact]
    public void 手順が0件でも書き出せる()
    {
        var empty = new TutorialDocument { Title = "空" };
        Assert.Contains("# 空", MarkdownExporter.Export(empty));
        Assert.Contains("<title>空</title>", HtmlExporter.Export(empty));
        Assert.Contains("空", TextExporter.Export(empty));
    }

    [Fact]
    public void nullを渡すと例外になる()
    {
        Assert.Throws<ArgumentNullException>(() => MarkdownExporter.Export(null!));
        Assert.Throws<ArgumentNullException>(() => HtmlExporter.Export(null!));
        Assert.Throws<ArgumentNullException>(() => TextExporter.Export(null!));
    }

    [Theory]
    [InlineData(ExportFormat.Markdown, ".md")]
    [InlineData(ExportFormat.Html, ".html")]
    [InlineData(ExportFormat.Text, ".txt")]
    public void 出力ファイル名に拡張子と日時が入る(ExportFormat format, string extension)
    {
        var document = new TutorialDocument
        {
            Title = "テスト手順書",
            GeneratedAt = new DateTime(2026, 9, 23, 13, 45, 0),
        };
        var name = TutorialService.MakeFileName(document, format);
        Assert.Equal($"テスト手順書_20260923_1345{extension}", name);
    }

    [Fact]
    public void ファイル名に使えない文字を置き換える()
    {
        var document = new TutorialDocument
        {
            Title = "a/b:c*d",
            GeneratedAt = new DateTime(2026, 1, 2, 3, 4, 0),
        };
        var name = TutorialService.MakeFileName(document, ExportFormat.Markdown);
        Assert.Equal("a_b_c_d_20260102_0304.md", name);
        Assert.DoesNotContain(Path.GetInvalidFileNameChars(), c => name.Contains(c));
    }
}
