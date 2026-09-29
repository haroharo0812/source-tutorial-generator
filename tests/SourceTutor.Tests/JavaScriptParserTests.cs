using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

public class JsCodeMaskerTests
{
    [Fact]
    public void 行コメントとブロックコメントを空白にする()
    {
        var masked = JsCodeMasker.Mask("const a = 1; // { コメント }\n/* { */ const b = 2;");
        Assert.DoesNotContain("コメント", masked);
        Assert.Contains("const a = 1;", masked);
        Assert.Contains("const b = 2;", masked);
    }

    [Fact]
    public void 文字列の中のかっこを数えない()
    {
        var masked = JsCodeMasker.Mask("const s = '{ not a block }';");
        Assert.DoesNotContain("not a block", masked);
        Assert.Equal(0, masked.Count(c => c == '{'));
    }

    [Fact]
    public void テンプレートリテラルは式の部分だけ残す()
    {
        var masked = JsCodeMasker.Mask("const s = `HTTP ${res.status} です`; const after = 1;");

        // 文字の位置がずれないこと（行番号を保つための決まり）
        Assert.Equal("const s = `HTTP ${res.status} です`; const after = 1;".Length, masked.Length);
        Assert.DoesNotContain("HTTP", masked);
        Assert.Contains("res.status", masked);

        // 閉じるバッククォートを「開始」と取り違えると、この後ろが全部消えてしまう
        Assert.Contains("const after = 1;", masked);
    }

    [Fact]
    public void 正規表現リテラルの中身を数えない()
    {
        var masked = JsCodeMasker.Mask("const re = /['\"{]/g; const x = 1;");
        Assert.Contains("const x = 1;", masked);
        Assert.Equal(0, masked.Count(c => c == '{'));
    }

    [Fact]
    public void 割り算は正規表現と間違えない()
    {
        var masked = JsCodeMasker.Mask("const half = total / 2; const rest = total / 3;");
        Assert.Contains("total / 2", masked);
        Assert.Contains("total / 3", masked);
    }

    [Fact]
    public void 改行の位置を保つ()
    {
        const string source = "// a\n/* b\nc */\nconst x = 1;\n";
        var masked = JsCodeMasker.Mask(source);
        Assert.Equal(source.Count(c => c == '\n'), masked.Count(c => c == '\n'));
    }
}

public class JavaScriptParserTests
{
    [Fact]
    public void importを名前ごとに読み取る()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.ReactComponent, LanguageKind.Jsx);

        var react = Assert.Single(summary.Imports, i => i.Specifier == "react");
        Assert.Contains("useState", react.Names);
        Assert.Contains("useEffect", react.Names);
        Assert.Equal("react", react.PackageName);
        Assert.False(react.IsRelative);

        var client = Assert.Single(summary.Imports, i => i.Specifier == "../api/client.js");
        Assert.True(client.IsRelative);
        Assert.Contains("api", client.Names);

        // import './styles.css' のような副作用だけの読み込みも拾う
        Assert.Contains(summary.Imports, i => i.Specifier == "./styles.css");
    }

    [Fact]
    public void 既定インポートと名前付きインポートを見分ける()
    {
        var summary = JavaScriptParser.Parse("import React, { useMemo } from 'react';");
        var import = Assert.Single(summary.Imports);
        Assert.Equal("React", import.DefaultName);
        Assert.Contains("useMemo", import.Names);
    }

    [Fact]
    public void スコープ付きパッケージ名を取り出す()
    {
        var summary = JavaScriptParser.Parse("import plugin from '@vitejs/plugin-react';");
        Assert.Equal("@vitejs/plugin-react", Assert.Single(summary.Imports).PackageName);
    }

    [Fact]
    public void requireも読み取る()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.CommonJsModule);
        Assert.True(summary.IsCommonJs);
        Assert.Contains(summary.Imports, i => i is { IsRequire: true, Specifier: "node:fs" });
        Assert.Contains(summary.Imports, i => i.Specifier == "path" && i.Names.Contains("join"));
    }

    [Fact]
    public void 複数行にまたがる引数の関数も検出する()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.ReactComponent, LanguageKind.Jsx);
        var component = Assert.Single(summary.Elements, e => e.Name == "SlipList");
        Assert.Equal(CodeElementKind.UiComponent, component.Kind);
        Assert.Contains("export default", component.Modifiers);
        Assert.True(component.EndLine > component.StartLine, "本文の終わりの行まで取れていない");
    }

    [Fact]
    public void アロー関数は関数として扱い式は変数として扱う()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.ReactComponent, LanguageKind.Jsx);

        var formatTitle = Assert.Single(summary.Elements, e => e.Name == "formatTitle");
        Assert.Equal(CodeElementKind.Function, formatTitle.Kind);

        // reduce の中にアロー関数があるだけの行は「変数」
        var total = Assert.Single(summary.Elements, e => e.Name == "total");
        Assert.Equal(CodeElementKind.Variable, total.Kind);

        var pageSize = Assert.Single(summary.Elements, e => e.Name == "PAGE_SIZE");
        Assert.Equal(CodeElementKind.Variable, pageSize.Kind);
        Assert.Equal(pageSize.StartLine, pageSize.EndLine);
    }

    [Theory]
    [InlineData("() => 1", true)]
    [InlineData("async (a, b) => { return a; }", true)]
    [InlineData("function () {}", true)]
    [InlineData("items.map(i => i.id)", false)]
    [InlineData("{ a: 1 }", false)]
    [InlineData("(a + b) * 2", false)]
    public void 右辺が関数かどうかを見分ける(string value, bool expected) =>
        Assert.Equal(expected, JavaScriptParser.LooksLikeFunctionValue(value));

    [Fact]
    public void 使っているフックを集める()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.ReactComponent, LanguageKind.Jsx);
        Assert.Contains("useState", summary.UsedHooks);
        Assert.Contains("useEffect", summary.UsedHooks);
        Assert.Contains("useNavigate", summary.UsedHooks);
        Assert.True(summary.HasJsx);
        Assert.True(summary.IsEsModule);
    }

    [Fact]
    public void exportした名前を集める()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.ServerRoutes);
        Assert.Contains("router", summary.Exports);
        Assert.Contains("BusinessError", summary.Exports);
    }

    [Fact]
    public void サーバーのルートを取り出す()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.ServerRoutes);
        Assert.Equal(2, summary.Routes.Count);
        Assert.Contains(summary.Routes, r => r.Method == "get" && r.Path == "/api/slips");
        Assert.Contains(summary.Routes, r => r.Method == "post" && r.Path == "/api/slips");
    }

    [Theory]
    [InlineData("accountingRouter", true)]
    [InlineData("expenseRouter", true)]
    [InlineData("router", true)]
    [InlineData("app", true)]
    [InlineData("apiApp", true)]
    [InlineData("api", false)]
    [InlineData("client", false)]
    [InlineData("fetcher", false)]
    public void 要求を受ける側の名前だけをルートとみなす(string name, bool expected) =>
        Assert.Equal(expected, JavaScriptParser.IsRouteReceiver(name));

    [Fact]
    public void 名前を付けたルーターのルートも取り出す()
    {
        const string source = """
            import { Router } from 'express';

            export const accountingRouter = Router();

            accountingRouter.get('/journals', handler(async (req, res) => {
              res.json([]);
            }));

            accountingRouter.post('/journals/:id/approve', handler(async (req, res) => {
              res.json({ ok: true });
            }));
            """;

        var summary = JavaScriptParser.Parse(source);
        Assert.Equal(2, summary.Routes.Count);
        Assert.Contains(summary.Routes, r => r.Method == "get" && r.Path == "/journals");
        Assert.Contains(summary.Routes, r => r.Method == "post" && r.Path == "/journals/:id/approve");
    }

    [Fact]
    public void 画面側のAPI呼び出しはルートとみなさない()
    {
        const string source = """
            import { api } from './client.js';

            export async function load() {
              return api.get('/api/slips');
            }
            """;

        Assert.Empty(JavaScriptParser.Parse(source).Routes);
    }

    [Fact]
    public void クラスとそのメソッドを取り出す()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.ServerRoutes);
        var cls = Assert.Single(summary.Elements, e => e.Kind == CodeElementKind.Class);
        Assert.Equal("BusinessError", cls.Name);
        Assert.Equal("Error", cls.BaseTypes);
        Assert.Contains(cls.Children, c => c.Kind == CodeElementKind.Constructor);
        Assert.Contains(cls.Children, c => c is { Kind: CodeElementKind.Method, Name: "describe" });
    }

    [Fact]
    public void カスタムフックを見分ける()
    {
        var summary = JavaScriptParser.Parse("export function useAsync(load) { return load; }");
        Assert.Equal(CodeElementKind.Hook, Assert.Single(summary.Elements).Kind);
    }

    [Fact]
    public void Vueの単一ファイルコンポーネントを読み取る()
    {
        var summary = JavaScriptParser.Parse(JavaScriptTestData.VueComponent, LanguageKind.Vue);

        Assert.True(summary.IsVueSfc);
        Assert.True(summary.UsesScriptSetup);
        Assert.Contains(summary.VueBlocks, b => b.StartsWith("template", StringComparison.Ordinal));
        Assert.Contains(summary.VueBlocks, b => b.Contains("setup", StringComparison.Ordinal));
        Assert.Contains(summary.VueBlocks, b => b.Contains("scoped", StringComparison.Ordinal));

        // ブロックは開始から閉じタグまでの行を持つ
        var template = Assert.Single(summary.Elements,
            e => e.Kind == CodeElementKind.VueBlock && e.Name.StartsWith("template", StringComparison.Ordinal));
        Assert.True(template.EndLine > template.StartLine, "閉じタグまでの範囲が取れていない");

        // script の中身は JavaScript として解析する
        Assert.Contains(summary.Imports, i => i.Specifier == "vue");
        Assert.Contains(summary.Elements, e => e is { Name: "add", Kind: CodeElementKind.Function });
        Assert.Contains(summary.Elements, e => e.Name == "count");
    }

    [Fact]
    public void 空のソースでも落ちない()
    {
        var summary = JavaScriptParser.Parse(string.Empty);
        Assert.Empty(summary.Elements);
        Assert.Empty(summary.Imports);
    }
}

public class PackageJsonParserTests
{
    [Fact]
    public void 画面側のpackagejsonを読み取る()
    {
        var project = PackageJsonParser.Parse("web\\package.json", JavaScriptTestData.PackageJsonWeb);

        Assert.Equal(StackKind.JavaScript, project.Stack);
        Assert.Equal("sample-web", project.Name);
        Assert.Equal("module", project.ModuleType);
        Assert.Equal(WebFramework.React, project.Framework);
        Assert.Equal("vite", project.BuildTool);
        Assert.False(project.IsServer);
        Assert.Equal("React（Vite）", project.TemplateName);
        Assert.Equal(4, project.Packages.Count);
        Assert.Contains("vite", project.DevPackages);
        Assert.DoesNotContain("react", project.DevPackages);
        Assert.Equal("dev", PackageJsonParser.FindScript(project, "dev", "start"));
    }

    [Fact]
    public void サーバー側のpackagejsonを読み取る()
    {
        var project = PackageJsonParser.Parse("server\\package.json", JavaScriptTestData.PackageJsonServer);

        Assert.True(project.IsServer);
        Assert.Equal(">=22", project.NodeEngine);
        Assert.Equal("Node.js >=22", project.TargetFramework);
        Assert.Equal("Node.js サーバー", project.TemplateName);
        Assert.True(project.IsTestProject);
        Assert.Contains(project.Packages, p => p.PackageId == "express");
    }

    [Fact]
    public void 既知のパッケージには用途の説明が入る()
    {
        var project = PackageJsonParser.Parse("web\\package.json", JavaScriptTestData.PackageJsonWeb);
        var react = Assert.Single(project.Packages, p => p.PackageId == "react");
        Assert.Contains("コンポーネント", react.Purpose);

        var vite = Assert.Single(project.Packages, p => p.PackageId == "vite");
        Assert.Contains("開発時だけ使う", vite.Purpose);
    }

    [Fact]
    public void ルートのまとめ役を見分ける()
    {
        const string root = """
            {
              "name": "sample",
              "private": true,
              "scripts": {
                "start": "node server/src/index.js",
                "build": "npm --prefix web run build"
              }
            }
            """;

        var project = PackageJsonParser.Parse("package.json", root);

        Assert.True(project.IsWorkspaceRoot);
        Assert.False(project.IsServer);
        Assert.Equal("まとめ役（ルートの package.json）", project.TemplateName);
        Assert.Empty(project.Packages);
    }

    [Fact]
    public void 依存を持つサーバーはまとめ役にしない()
    {
        var project = PackageJsonParser.Parse(@"server\package.json", JavaScriptTestData.PackageJsonServer);
        Assert.False(project.IsWorkspaceRoot);
        Assert.True(project.IsServer);
    }

    [Fact]
    public void 壊れたpackagejsonでも例外にしない()
    {
        var project = PackageJsonParser.Parse("web\\package.json", "{ これは JSON ではない");
        Assert.Equal("web", project.Name);
        Assert.Empty(project.Packages);
    }
}
