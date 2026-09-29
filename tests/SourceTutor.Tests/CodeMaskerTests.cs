using SourceTutor.Core.Analysis;

namespace SourceTutor.Tests;

public class CodeMaskerTests
{
    [Fact]
    public void 行コメントは空白に置き換わる()
    {
        var masked = CodeMasker.MaskCSharp("var a = 1; // { これはコメント }");
        Assert.Contains("var a = 1;", masked);
        Assert.DoesNotContain("{", masked);
        Assert.DoesNotContain("コメント", masked);
    }

    [Fact]
    public void ブロックコメントは改行を保ったまま消える()
    {
        var source = "class A\n{\n    /* 複数行\n       コメント */\n    int x;\n}";
        var masked = CodeMasker.MaskCSharp(source);
        Assert.Equal(CodeMasker.SplitLines(source).Length, CodeMasker.SplitLines(masked).Length);
        Assert.DoesNotContain("コメント", masked);
        Assert.Contains("int x;", masked);
    }

    [Fact]
    public void 文字列の中の中かっこはブロックとして数えられない()
    {
        var masked = CodeMasker.MaskCSharp("var s = \"{ } ; class\";");
        Assert.DoesNotContain("{", masked);
        Assert.DoesNotContain("class", masked);
        Assert.Contains("var s =", masked);
    }

    [Fact]
    public void 逐語的文字列の中は消える()
    {
        var masked = CodeMasker.MaskCSharp("var p = @\"C:\\temp\\{a}\";");
        Assert.DoesNotContain("temp", masked);
        Assert.DoesNotContain("{", masked);
    }

    [Fact]
    public void 逐語的文字列の二重引用符を閉じ括弧と誤認しない()
    {
        var masked = CodeMasker.MaskCSharp("var s = @\"a\"\"b\"; int x;");
        Assert.Contains("int x;", masked);
        Assert.DoesNotContain("\"", masked);
        Assert.DoesNotContain("b", masked);
    }

    [Fact]
    public void 生文字列リテラルの中は消える()
    {
        var masked = CodeMasker.MaskCSharp("var s = \"\"\"\nSELECT { } FROM t\n\"\"\";\nint y;");
        Assert.DoesNotContain("SELECT", masked);
        Assert.Contains("int y;", masked);
    }

    [Fact]
    public void エスケープされた引用符で文字列の終わりを誤認しない()
    {
        var masked = CodeMasker.MaskCSharp("var s = \"a\\\"{\"; int z;");
        Assert.DoesNotContain("{", masked);
        Assert.Contains("int z;", masked);
    }

    [Fact]
    public void プリプロセッサ行は落ちる()
    {
        var masked = CodeMasker.MaskCSharp("#if DEBUG\nint a;\n#endif");
        Assert.DoesNotContain("#if", masked);
        Assert.Contains("int a;", masked);
    }

    [Fact]
    public void SQLのコメントと文字列が消える()
    {
        var masked = CodeMasker.MaskSql("SELECT 1 -- CREATE TABLE dummy\n, N'CREATE TABLE x' AS a");
        Assert.DoesNotContain("dummy", masked);
        Assert.DoesNotContain("CREATE TABLE x", masked);
        Assert.Contains("SELECT 1", masked);
    }

    [Fact]
    public void SQLの二重引用符入り文字列を扱える()
    {
        var masked = CodeMasker.MaskSql("VALUES (N'it''s ok')");
        Assert.DoesNotContain("ok", masked);
        Assert.Contains("VALUES", masked);
    }

    [Theory]
    [InlineData("a, b, c", 3)]
    [InlineData("Dictionary<int, string>, List<int>", 2)]
    [InlineData("Foo(1, 2), Bar", 2)]
    [InlineData("", 0)]
    public void 入れ子を無視して一番外側で分割する(string input, int expected)
    {
        Assert.Equal(expected, CodeMasker.SplitTopLevel(input, ',').Count);
    }

    [Fact]
    public void 改行コードが混在しても行に分解できる()
    {
        Assert.Equal(3, CodeMasker.SplitLines("a\r\nb\nc").Length);
    }
}
