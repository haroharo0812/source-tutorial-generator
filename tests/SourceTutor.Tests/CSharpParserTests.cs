using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

public class CSharpParserTests
{
    [Fact]
    public void ファイルスコープ名前空間を読み取る()
    {
        var summary = CSharpParser.Parse(TestData.CustomerModelContent);
        Assert.Equal("Sample.Core.Models", summary.NamespaceName);
        Assert.True(summary.IsFileScopedNamespace);
    }

    [Fact]
    public void 中かっこ形式の名前空間も読み取る()
    {
        var summary = CSharpParser.Parse("namespace A.B\n{\n    public class C { }\n}");
        Assert.Equal("A.B", summary.NamespaceName);
        Assert.False(summary.IsFileScopedNamespace);
        Assert.Contains("C", summary.DeclaredTypeNames);
    }

    [Fact]
    public void usingを集める()
    {
        var summary = CSharpParser.Parse(TestData.RepositoryContent);
        Assert.Contains("Microsoft.Data.SqlClient", summary.Usings);
        Assert.Contains("Sample.Core.Models", summary.Usings);
    }

    [Fact]
    public void クラスと列挙型を両方取り出す()
    {
        var summary = CSharpParser.Parse(TestData.CustomerModelContent);
        var types = summary.TypeDeclarations.ToList();
        Assert.Equal(2, types.Count);
        Assert.Equal(CodeElementKind.Class, types[0].Kind);
        Assert.Equal("Customer", types[0].Name);
        Assert.Equal(CodeElementKind.Enum, types[1].Kind);
        Assert.Equal("CustomerRank", types[1].Name);
    }

    [Fact]
    public void ドキュメントコメントを型に紐づける()
    {
        var summary = CSharpParser.Parse(TestData.CustomerModelContent);
        var customer = summary.TypeDeclarations.First(t => t.Name == "Customer");
        Assert.Equal("顧客 1 件。", customer.DocComment);
    }

    [Fact]
    public void プロパティを3件取り出す()
    {
        var summary = CSharpParser.Parse(TestData.CustomerModelContent);
        var customer = summary.TypeDeclarations.First(t => t.Name == "Customer");
        var properties = customer.Children.Where(c => c.Kind == CodeElementKind.Property).Select(c => c.Name).ToList();
        Assert.Equal(new[] { "CustomerId", "Name", "Rank" }, properties);
    }

    [Fact]
    public void 初期化子つきプロパティで余計なメンバーを作らない()
    {
        var summary = CSharpParser.Parse(TestData.CustomerModelContent);
        var customer = summary.TypeDeclarations.First(t => t.Name == "Customer");
        Assert.All(customer.Children, child => Assert.False(string.IsNullOrWhiteSpace(child.Name)));
        Assert.Equal(3, customer.Children.Count);
    }

    [Fact]
    public void 列挙子を取り出す()
    {
        var summary = CSharpParser.Parse(TestData.CustomerModelContent);
        var rank = summary.TypeDeclarations.First(t => t.Name == "CustomerRank");
        Assert.Equal(new[] { "Normal", "Gold", "Platinum" }, rank.Children.Select(c => c.Name));
        Assert.All(rank.Children, child => Assert.Equal(CodeElementKind.EnumMember, child.Kind));
    }

    [Fact]
    public void 継承元を取り出す()
    {
        var summary = CSharpParser.Parse(TestData.MainFormContent);
        var form = summary.TypeDeclarations.First();
        Assert.Equal("Form", form.BaseTypes);
        Assert.Contains("partial", form.Modifiers);
    }

    [Fact]
    public void コンストラクターとメソッドを区別する()
    {
        var summary = CSharpParser.Parse(TestData.MainFormContent);
        var form = summary.TypeDeclarations.First();
        Assert.Contains(form.Children, c => c.Kind == CodeElementKind.Constructor && c.Name == "MainForm");
        Assert.Contains(form.Children, c => c.Kind == CodeElementKind.Method && c.Name == "MainForm_Load");
        Assert.Contains(form.Children, c => c.Kind == CodeElementKind.Field && c.Name == "_repository");
    }

    [Fact]
    public void メソッドの中の制御構文をメンバーとして拾わない()
    {
        var summary = CSharpParser.Parse(TestData.MainFormContent);
        var form = summary.TypeDeclarations.First();
        Assert.DoesNotContain(form.Children, c => c.Name is "foreach" or "if" or "while");
        Assert.Equal(3, form.Children.Count);
    }

    [Fact]
    public void 式形式のプロパティをプロパティとして扱う()
    {
        var summary = CSharpParser.Parse(TestData.RepositoryContent);
        var repository = summary.TypeDeclarations.First();
        var count = repository.Children.First(c => c.Name == "Count");
        Assert.Equal(CodeElementKind.Property, count.Kind);
    }

    [Fact]
    public void Mainがあるとエントリポイントと判定する()
    {
        var summary = CSharpParser.Parse(TestData.ProgramContent);
        Assert.True(summary.HasEntryPoint);
    }

    [Fact]
    public void 属性行があってもメソッドを認識する()
    {
        var summary = CSharpParser.Parse(TestData.ProgramContent);
        var program = summary.TypeDeclarations.First();
        Assert.Contains(program.Children, c => c.Kind == CodeElementKind.Method && c.Name == "Main");
    }

    [Fact]
    public void InitializeComponentの呼び出しを検出する()
    {
        Assert.True(CSharpParser.Parse(TestData.MainFormContent).CallsInitializeComponent);
        Assert.False(CSharpParser.Parse(TestData.CustomerModelContent).CallsInitializeComponent);
    }

    [Fact]
    public void インターフェイスとレコードを判別する()
    {
        var source = """
            namespace A;

            public interface IThing
            {
                int Value { get; }
                void Do(int x);
            }

            public sealed record Point(int X, int Y);

            public readonly struct Money
            {
                public decimal Amount { get; init; }
            }
            """;
        var summary = CSharpParser.Parse(source);
        var kinds = summary.TypeDeclarations.ToDictionary(t => t.Name, t => t.Kind);
        Assert.Equal(CodeElementKind.Interface, kinds["IThing"]);
        Assert.Equal(CodeElementKind.Record, kinds["Point"]);
        Assert.Equal(CodeElementKind.Struct, kinds["Money"]);
    }

    [Fact]
    public void インターフェイスのメンバーを取り出す()
    {
        var summary = CSharpParser.Parse("namespace A;\npublic interface IThing\n{\n    int Value { get; }\n    void Do(int x);\n}");
        var thing = summary.TypeDeclarations.First();
        Assert.Contains(thing.Children, c => c.Kind == CodeElementKind.Property && c.Name == "Value");
        Assert.Contains(thing.Children, c => c.Kind == CodeElementKind.Method && c.Name == "Do");
    }

    [Fact]
    public void ジェネリック制約のclassを型宣言と誤認しない()
    {
        var source = """
            namespace A;

            public static class Helper
            {
                public static T Create<T>() where T : class, new() => new T();
            }
            """;
        var summary = CSharpParser.Parse(source);
        Assert.Single(summary.TypeDeclarations);
        Assert.Equal("Helper", summary.TypeDeclarations.First().Name);
    }

    [Fact]
    public void ジェネリック型名から山かっこを外す()
    {
        var summary = CSharpParser.Parse("namespace A;\npublic sealed class Cache<TKey, TValue> { }");
        Assert.Equal("Cache", summary.TypeDeclarations.First().Name);
    }

    [Fact]
    public void デリゲート宣言を読み取る()
    {
        var summary = CSharpParser.Parse("namespace A;\npublic delegate void Handler(int value);\npublic class B { }");
        Assert.Contains(summary.Flatten(), e => e.Kind == CodeElementKind.Delegate && e.Name == "Handler");
    }

    [Fact]
    public void イベント宣言を読み取る()
    {
        var summary = CSharpParser.Parse("namespace A;\npublic class B\n{\n    public event EventHandler? Changed;\n}");
        var b = summary.TypeDeclarations.First();
        Assert.Contains(b.Children, c => c.Kind == CodeElementKind.Event && c.Name == "Changed");
    }

    [Fact]
    public void 開始行と終了行を記録する()
    {
        var summary = CSharpParser.Parse("namespace A;\n\npublic class B\n{\n    public void M()\n    {\n    }\n}");
        var b = summary.TypeDeclarations.First();
        Assert.Equal(3, b.StartLine);
        Assert.Equal(8, b.EndLine);
        var m = b.Children.First();
        Assert.Equal(5, m.StartLine);
        Assert.Equal(7, m.EndLine);
    }

    [Fact]
    public void 参照している型名を集める()
    {
        var summary = CSharpParser.Parse(TestData.MainFormContent);
        Assert.Contains("CustomerRepository", summary.ReferencedNames);
        Assert.Contains("Customer", summary.ReferencedNames);
    }

    [Fact]
    public void 空のソースでも落ちない()
    {
        var summary = CSharpParser.Parse(string.Empty);
        Assert.Empty(summary.Elements);
        Assert.Empty(summary.Usings);
    }

    [Fact]
    public void 中かっこが閉じていないソースでも落ちない()
    {
        var summary = CSharpParser.Parse("namespace A;\npublic class B\n{\n    public void M()\n    {\n");
        Assert.Single(summary.TypeDeclarations);
    }

    [Theory]
    [InlineData("public static readonly int X", "public static readonly")]
    [InlineData("internal sealed class Y", "internal sealed")]
    [InlineData("int Z", null)]
    public void 修飾子を先頭から取り出す(string declaration, string? expected)
    {
        Assert.Equal(expected, CSharpParser.ExtractModifiers(declaration));
    }

    [Theory]
    [InlineData("a == b", -1)]
    [InlineData("x => x", -1)]
    [InlineData("int a = 1", 6)]
    [InlineData("a != b", -1)]
    [InlineData("a += 1", -1)]
    public void 代入の等号だけを見つける(string text, int expected)
    {
        Assert.Equal(expected, CSharpParser.FindAssignmentIndex(text));
    }

    [Fact]
    public void 入れ子の外側にある文字を見つける()
    {
        Assert.Equal(-1, CSharpParser.FindTopLevelChar("Foo<A, B>", ','));
        Assert.Equal(3, CSharpParser.FindTopLevelChar("abc,def", ','));
    }

    [Fact]
    public void ドキュメントコメントのXMLタグを外す()
    {
        var map = CSharpParser.CollectDocComments("/// <summary>説明</summary>\npublic class A { }");
        Assert.Equal("説明", map[2]);
    }
}
