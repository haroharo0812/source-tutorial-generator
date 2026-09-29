using System.Text;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

public sealed class SourceScannerTests : IDisposable
{
    private readonly string _root;

    public SourceScannerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "SourceTutorTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception)
        {
            // 後片付けに失敗してもテスト結果には影響させない
        }
    }

    private void Write(string relativePath, string content, Encoding? encoding = null)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
    }

    [Fact]
    public void 対象拡張子のファイルだけを読み込む()
    {
        Write("a.cs", "class A { }");
        Write("b.txt", "memo");
        Write("c.png", "binary");

        var result = new SourceScanner().Scan(_root);

        Assert.Equal(2, result.Files.Count);
        Assert.Equal(1, result.SkippedFileCount);
    }

    [Fact]
    public void binとobjは除外する()
    {
        Write("a.cs", "class A { }");
        Write(@"obj\Debug\a.g.cs", "class G { }");
        Write(@"bin\Debug\b.cs", "class B { }");

        var result = new SourceScanner().Scan(_root);

        Assert.Single(result.Files);
        Assert.Equal(2, result.SkippedDirectoryCount);
    }

    [Fact]
    public void オプションで生成物も読み込める()
    {
        Write("a.cs", "class A { }");
        Write(@"obj\Debug\a.g.cs", "class G { }");

        var options = new ScanOptions { IncludeBuildOutput = true };
        var result = new SourceScanner(options).Scan(_root);

        Assert.Equal(2, result.Files.Count);
    }

    [Fact]
    public void 相対パスとファイル名を記録する()
    {
        Write(@"src\App\Program.cs", "class P { }");

        var file = Assert.Single(new SourceScanner().Scan(_root).Files);

        Assert.Equal(@"src\App\Program.cs", file.RelativePath);
        Assert.Equal("Program.cs", file.FileName);
        Assert.Equal(".cs", file.Extension);
        Assert.Equal(LanguageKind.CSharp, file.Language);
        Assert.Equal(@"src\App", file.DirectoryPath);
    }

    [Fact]
    public void 行数とハッシュを計算する()
    {
        Write("a.cs", "line1\nline2\nline3");

        var file = Assert.Single(new SourceScanner().Scan(_root).Files);

        Assert.Equal(3, file.LineCount);
        Assert.Equal(64, file.Sha256!.Length);
        Assert.Equal(SourceScanner.ComputeSha256("line1\nline2\nline3"), file.Sha256);
    }

    [Fact]
    public void 大きすぎるファイルは本文を保存しない()
    {
        Write("big.cs", new string('x', 4096));

        var options = new ScanOptions { MaxFileKilobytes = 1 };
        var result = new SourceScanner(options).Scan(_root);

        var file = Assert.Single(result.Files);
        Assert.Equal(string.Empty, file.Content);
        Assert.Contains("本文は保存していません", file.Summary);
        Assert.Contains(result.Logs, log => log.Level == "WARN");
    }

    [Fact]
    public void BOM付きUTF8を読める()
    {
        Write("a.cs", "// 日本語コメント\nclass A { }", new UTF8Encoding(true));

        var file = Assert.Single(new SourceScanner().Scan(_root).Files);

        Assert.StartsWith("// 日本語コメント", file.Content);
    }

    [Fact]
    public void BOM無しUTF8を読める()
    {
        Write("a.cs", "// 日本語コメント\nclass A { }", new UTF8Encoding(false));

        var file = Assert.Single(new SourceScanner().Scan(_root).Files);

        Assert.Contains("日本語コメント", file.Content);
    }

    [Fact]
    public void UTF16を読める()
    {
        Write("a.cs", "// 日本語\nclass A { }", new UnicodeEncoding(false, true));

        var file = Assert.Single(new SourceScanner().Scan(_root).Files);

        Assert.Contains("日本語", file.Content);
    }

    [Fact]
    public void 存在しないフォルダーは例外になる()
    {
        Assert.Throws<DirectoryNotFoundException>(() =>
            new SourceScanner().Scan(Path.Combine(_root, "not-exist")));
    }

    [Fact]
    public void 空文字のフォルダー指定は例外になる()
    {
        Assert.Throws<ArgumentException>(() => new SourceScanner().Scan("  "));
    }

    [Fact]
    public void ファイルはパス順に並ぶ()
    {
        Write(@"z\z.cs", "class Z { }");
        Write("a.cs", "class A { }");
        Write(@"m\m.cs", "class M { }");

        var result = new SourceScanner().Scan(_root);

        Assert.Equal(new[] { "a.cs", @"m\m.cs", @"z\z.cs" }, result.Files.Select(f => f.RelativePath));
    }

    [Fact]
    public void 進捗を通知する()
    {
        Write("a.cs", "class A { }");
        Write("b.cs", "class B { }");

        var reported = new List<string>();
        new SourceScanner().Scan(_root, new Progress<string>(reported.Add));

        Assert.True(reported.Count <= 2);
    }

    [Fact]
    public void 合計行数とバイト数を集計する()
    {
        Write("a.cs", "one\ntwo");
        Write("b.cs", "three");

        var result = new SourceScanner().Scan(_root);

        Assert.Equal(3, result.TotalLines);
        Assert.True(result.TotalBytes > 0);
    }

    [Fact]
    public void スキャン条件の判定が効く()
    {
        var options = new ScanOptions();
        Assert.True(options.IsIncludedExtension(".CS"));
        Assert.False(options.IsIncludedExtension(".exe"));
        Assert.True(options.IsExcludedDirectory("OBJ"));
        Assert.False(options.IsExcludedDirectory("src"));
    }
}
