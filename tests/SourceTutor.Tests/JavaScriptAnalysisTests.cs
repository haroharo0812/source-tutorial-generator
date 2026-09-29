using SourceTutor.Core.Analysis;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

/// <summary>JavaScript のソースツリーを、役割・層・依存・スタックまで判定できるかを確かめる。</summary>
public class JavaScriptAnalysisTests
{
    /// <summary>React + Vite の画面プロジェクトを 1 つ組み立てる。</summary>
    private static ScanResult BuildWebScan()
    {
        var scan = new ScanResult { RootPath = @"C:\work\web" };
        void Add(string path, string content)
        {
            var extension = Path.GetExtension(path);
            scan.Files.Add(new SourceFileRecord
            {
                RelativePath = path,
                FileName = Path.GetFileName(path),
                Extension = extension,
                Language = FileClassifier.DetectLanguage(extension),
                Content = content,
                LineCount = content.Count(c => c == '\n') + 1,
                ByteSize = content.Length,
            });
        }

        Add("package.json", JavaScriptTestData.PackageJsonWeb);
        Add("package-lock.json", "{ \"lockfileVersion\": 3 }");
        Add("vite.config.js", "import { defineConfig } from 'vite';\nexport default defineConfig({});\n");
        Add("index.html", "<!doctype html><div id=\"root\"></div><script type=\"module\" src=\"/src/main.jsx\"></script>");
        Add("src\\main.jsx", "import { createRoot } from 'react-dom/client';\nimport App from './App.jsx';\ncreateRoot(document.getElementById('root')).render(<App />);\n");
        Add("src\\App.jsx", "import SlipList from './views/SlipList.jsx';\nexport default function App() { return <SlipList />; }\n");
        Add("src\\views\\SlipList.jsx", JavaScriptTestData.ReactComponent);
        Add("src\\api\\client.js", "export const api = { get: (p) => fetch(p) };\n");
        Add("src\\lib\\format.js", "export function money(v) { return v.toLocaleString(); }\n");
        Add("src\\styles.css", ".list { display: flex; }\n");
        Add("node_modules\\react\\index.js", "module.exports = {};\n");
        return scan;
    }

    private static AnalysisResult Analyze(ScanResult scan) => new SolutionAnalyzer().Analyze(scan);

    [Fact]
    public void JavaScriptのツリーだと判定する()
    {
        var analysis = Analyze(BuildWebScan());
        Assert.Equal(StackKind.JavaScript, analysis.Stack);
        Assert.Equal(WebFramework.React, analysis.Framework);
        Assert.Contains("React", analysis.DetectedKind);
        Assert.Contains("Vite", analysis.DetectedKind);
    }

    [Fact]
    public void 補助スクリプトが1本あるだけではJavaScript扱いにしない()
    {
        var scan = new ScanResult { RootPath = @"C:\work\app" };
        scan.Files.Add(new SourceFileRecord
        {
            RelativePath = "src\\Program.cs",
            FileName = "Program.cs",
            Extension = ".cs",
            Language = LanguageKind.CSharp,
            Content = TestData.ProgramContent,
        });
        scan.Files.Add(new SourceFileRecord
        {
            RelativePath = "docs\\build\\make_deck.js",
            FileName = "make_deck.js",
            Extension = ".js",
            Language = LanguageKind.JavaScript,
            Content = "console.log('build');",
        });

        Assert.Equal(StackKind.DotNet, Analyze(scan).Stack);
    }

    [Fact]
    public void 役割を判定する()
    {
        var analysis = Analyze(BuildWebScan());

        Assert.Equal(FileRole.PackageManifest, analysis.FindByPath("package.json")!.Role);
        Assert.Equal(FileRole.LockFile, analysis.FindByPath("package-lock.json")!.Role);
        Assert.Equal(FileRole.BuildConfig, analysis.FindByPath("vite.config.js")!.Role);
        Assert.Equal(FileRole.WebPage, analysis.FindByPath("index.html")!.Role);
        Assert.Equal(FileRole.EntryPoint, analysis.FindByPath("src\\main.jsx")!.Role);
        Assert.Equal(FileRole.WebView, analysis.FindByPath("src\\App.jsx")!.Role);
        Assert.Equal(FileRole.WebView, analysis.FindByPath("src\\views\\SlipList.jsx")!.Role);
        Assert.Equal(FileRole.StyleSheet, analysis.FindByPath("src\\styles.css")!.Role);
        Assert.Equal(FileRole.JsModule, analysis.FindByPath("src\\lib\\format.js")!.Role);
    }

    [Fact]
    public void 層は作る順番になる()
    {
        var analysis = Analyze(BuildWebScan());

        Assert.Equal(CodeLayer.ProjectFile, analysis.FindByPath("package.json")!.Layer);
        Assert.Equal(CodeLayer.Configuration, analysis.FindByPath("vite.config.js")!.Layer);
        Assert.Equal(CodeLayer.Utility, analysis.FindByPath("src\\lib\\format.js")!.Layer);
        Assert.Equal(CodeLayer.Service, analysis.FindByPath("src\\api\\client.js")!.Layer);
        Assert.Equal(CodeLayer.UiForm, analysis.FindByPath("src\\views\\SlipList.jsx")!.Layer);
        Assert.Equal(CodeLayer.EntryPoint, analysis.FindByPath("src\\main.jsx")!.Layer);

        // 共通の道具 → 画面 → 入口 の順
        Assert.True(analysis.FindByPath("src\\lib\\format.js")!.TeachOrder
                    < analysis.FindByPath("src\\views\\SlipList.jsx")!.TeachOrder);
        Assert.True(analysis.FindByPath("src\\views\\SlipList.jsx")!.TeachOrder
                    < analysis.FindByPath("src\\main.jsx")!.TeachOrder);
    }

    [Fact]
    public void node_modulesとlockファイルは自動生成扱いにする()
    {
        var analysis = Analyze(BuildWebScan());

        var lockFile = analysis.FindByPath("package-lock.json")!;
        Assert.True(lockFile.IsIdeGenerated);
        Assert.Contains("npm install", lockFile.IdeReason);

        var vendor = analysis.FindByPath("node_modules\\react\\index.js")!;
        Assert.True(vendor.IsIdeGenerated);
        Assert.Contains("npm install", vendor.IdeReason);
        Assert.Contains("ソース管理にも入れない", vendor.IdeReason);
    }

    [Fact]
    public void importからファイル間の依存を作る()
    {
        var analysis = Analyze(BuildWebScan());

        Assert.Contains(analysis.Dependencies, d =>
            d.Kind == DependencyKind.TypeReference
            && d.FromPath == "src\\App.jsx"
            && d.ToPath == "src\\views\\SlipList.jsx");

        // 拡張子ありの相対パスも解決できる
        Assert.Contains(analysis.Dependencies, d =>
            d.Kind == DependencyKind.TypeReference
            && d.FromPath == "src\\views\\SlipList.jsx"
            && d.ToPath == "src\\api\\client.js");

        // パッケージは依存として別に残る
        Assert.Contains(analysis.Dependencies, d =>
            d.Kind == DependencyKind.PackageReference && d.Detail == "react");
    }

    [Theory]
    [InlineData("src", "./App.jsx", "src\\App.jsx")]
    [InlineData("src", "./App", "src\\App.jsx")]
    [InlineData("src\\views", "../api/client.js", "src\\api\\client.js")]
    [InlineData("src\\views", "../lib/format", "src\\lib\\format.js")]
    public void 相対importの書き方の違いを吸収する(string fromDirectory, string specifier, string expected)
    {
        var analysis = Analyze(BuildWebScan());
        var byPath = analysis.Files.ToDictionary(f => f.RelativePath, StringComparer.OrdinalIgnoreCase);

        var resolved = DependencyAnalyzer.ResolveImport(byPath, fromDirectory, specifier);
        Assert.Equal(expected, resolved?.RelativePath);
    }

    [Fact]
    public void サーバーとC_Sharpが混ざるとMixedになる()
    {
        var scan = BuildWebScan();
        scan.Files.Add(new SourceFileRecord
        {
            RelativePath = "server\\Program.cs",
            FileName = "Program.cs",
            Extension = ".cs",
            Language = LanguageKind.CSharp,
            Content = TestData.ProgramContent,
        });

        Assert.Equal(StackKind.Mixed, Analyze(scan).Stack);
    }

    [Fact]
    public void package_jsonはファイル作成の章に出さない()
    {
        var analysis = Analyze(BuildWebScan());
        var manifest = analysis.FindByPath("package.json")!;
        Assert.False(TutorialBuilder.IsCodeStepTarget(manifest, TutorialOptions.Default));
    }
}

/// <summary>JavaScript のプロジェクトから作る手順書の中身。</summary>
public class JavaScriptTutorialTests
{
    private static AnalysisResult BuildAnalysis()
    {
        var scan = new ScanResult { RootPath = @"C:\work\web" };
        void Add(string path, string content)
        {
            var extension = Path.GetExtension(path);
            scan.Files.Add(new SourceFileRecord
            {
                RelativePath = path,
                FileName = Path.GetFileName(path),
                Extension = extension,
                Language = FileClassifier.DetectLanguage(extension),
                Content = content,
                LineCount = content.Count(c => c == '\n') + 1,
            });
        }

        Add("package.json", JavaScriptTestData.PackageJsonWeb);
        Add("index.html", "<div id=\"root\"></div>");
        Add("src\\main.jsx", "import App from './App.jsx';\n");
        Add("src\\App.jsx", "export default function App() { return <div />; }\n");
        return new SolutionAnalyzer().Analyze(scan, "sample-web");
    }

    private static TutorialDocument Build() =>
        new TutorialBuilder().Build(BuildAnalysis(), TutorialOptions.Default);

    [Fact]
    public void npmの章が出る()
    {
        var document = Build();
        var titles = document.Chapters.Select(c => c.Title).ToList();

        Assert.Contains(titles, t => t.Contains("Node.js", StringComparison.Ordinal));
        Assert.Contains(titles, t => t.Contains("npm", StringComparison.Ordinal));
        Assert.DoesNotContain(titles, t => t.Contains("ソリューション", StringComparison.Ordinal));
    }

    [Fact]
    public void 操作欄の見出しがターミナルになる()
    {
        var document = Build();
        var step = Assert.Single(document.Steps, s => s.Title.Contains("Node.js を入れる", StringComparison.Ordinal));
        Assert.Equal(TutorialStep.TerminalOperationsTitle, step.OperationsTitle);
        Assert.Contains(step.IdeOperations, o => o.Contains("nodejs.org", StringComparison.Ordinal));
    }

    [Fact]
    public void パッケージの導入手順にnpm_installが出る()
    {
        var document = Build();
        var step = Assert.Single(document.Steps, s => s.Title.Contains("パッケージを入れる", StringComparison.Ordinal));
        Assert.Contains(step.IdeOperations, o => o.Contains("npm install react react-dom", StringComparison.Ordinal));
        Assert.Contains(step.IdeOperations, o => o.Contains("--save-dev", StringComparison.Ordinal));
    }

    [Fact]
    public void ビルドと実行がnpmのコマンドになる()
    {
        var document = Build();

        var build = Assert.Single(document.Steps, s => s.Kind == StepKind.Build);
        Assert.Contains(build.IdeOperations, o => o.Contains("npm run build", StringComparison.Ordinal));

        var run = Assert.Single(document.Steps, s => s.Kind == StepKind.Run);
        Assert.Contains(run.IdeOperations, o => o.Contains("npm run dev", StringComparison.Ordinal));
        Assert.Contains(run.IdeOperations, o => o.Contains("localhost", StringComparison.Ordinal));
    }

    /// <summary>画面を持たない Node.js サーバーだけのソースツリー。</summary>
    private static TutorialDocument BuildServerOnly()
    {
        var scan = new ScanResult { RootPath = @"C:\work\server" };
        void Add(string path, string content)
        {
            var extension = Path.GetExtension(path);
            scan.Files.Add(new SourceFileRecord
            {
                RelativePath = path,
                FileName = Path.GetFileName(path),
                Extension = extension,
                Language = FileClassifier.DetectLanguage(extension),
                Content = content,
                LineCount = content.Count(c => c == '\n') + 1,
            });
        }

        Add("package.json", JavaScriptTestData.PackageJsonServer);
        Add("src\\index.js", """
            import express from 'express';
            import { router } from './routes/slips.js';

            const app = express();
            app.use('/api', router);
            app.listen(3000);
            """);
        Add("src\\routes\\slips.js", JavaScriptTestData.ServerRoutes);
        var analysis = new SolutionAnalyzer().Analyze(scan, "sample-server");
        return new TutorialBuilder().Build(analysis, TutorialOptions.Default);
    }

    [Fact]
    public void サーバーだけならブラウザー前提の説明を出さない()
    {
        var document = BuildServerOnly();

        var run = Assert.Single(document.Steps, s => s.Kind == StepKind.Run);
        Assert.Equal("サーバーを起動する", run.Title);
        Assert.Contains("画面を持たないサーバー", run.Body);
        Assert.DoesNotContain("5173", run.Body);
        Assert.Contains(run.IdeOperations, o => o.Contains("npm start", StringComparison.Ordinal));
        Assert.DoesNotContain(run.CheckPoints, c => c.Contains("ブラウザーに画面が出る", StringComparison.Ordinal));
    }

    [Fact]
    public void ビルドの手順が無いときは不要だと書く()
    {
        var document = BuildServerOnly();

        var chapter = Assert.Single(document.Chapters, c => c.Title.Contains("ビルド", StringComparison.Ordinal)
                                                            && !c.Title.Contains("自動生成", StringComparison.Ordinal));
        Assert.Contains("要らない", chapter.Title);

        var step = Assert.Single(document.Steps, s => s.Kind == StepKind.Build);
        Assert.Contains("npm run build がありません", step.Body);
        Assert.Contains(step.IdeOperations, o => o.Contains("node --check", StringComparison.Ordinal));
    }

    [Fact]
    public void サーバーだけなら入口の章にHTMLと書かない()
    {
        var document = BuildServerOnly();
        var titles = document.Chapters.Select(c => c.Title).ToList();

        Assert.Contains(titles, t => t.Contains("起動処理（サーバーの入口）", StringComparison.Ordinal));
        Assert.DoesNotContain(titles, t => t.Contains("HTML", StringComparison.Ordinal));
    }

    /// <summary>Vue（単一ファイルコンポーネント）だけのソースツリー。</summary>
    private static (AnalysisResult Analysis, TutorialDocument Document) BuildVueOnly()
    {
        var scan = new ScanResult { RootPath = @"C:\work\vue" };
        void Add(string path, string content)
        {
            var extension = Path.GetExtension(path);
            scan.Files.Add(new SourceFileRecord
            {
                RelativePath = path,
                FileName = Path.GetFileName(path),
                Extension = extension,
                Language = FileClassifier.DetectLanguage(extension),
                Content = content,
                LineCount = content.Count(c => c == '\n') + 1,
            });
        }

        Add("package.json", """
            {
              "name": "vue-sample",
              "type": "module",
              "scripts": { "dev": "vite", "build": "vite build" },
              "dependencies": { "vue": "^3.5.0", "pinia": "^2.2.0" },
              "devDependencies": { "vite": "^5.4.0", "@vitejs/plugin-vue": "^5.1.0" }
            }
            """);
        Add("index.html", """<div id="app"></div>""");
        Add(@"src\main.js", """
            import { createApp } from 'vue';
            import App from './App.vue';
            createApp(App).mount('#app');
            """);
        Add(@"src\App.vue", JavaScriptTestData.VueComponent);
        Add(@"src\components\Counter.vue", JavaScriptTestData.VueComponent);
        Add(@"src\composables\useAsync.js", """
            import { ref } from 'vue';
            export function useAsync() { return ref(null); }
            """);
        Add(@"src\stores\tasks.js", """
            import { defineStore } from 'pinia';
            export const useTaskStore = defineStore('tasks', () => ({}));
            """);

        var analysis = new SolutionAnalyzer().Analyze(scan, "vue-sample");
        return (analysis, new TutorialBuilder().Build(analysis, TutorialOptions.Default));
    }

    [Fact]
    public void Vueのソースツリーとして判定する()
    {
        var (analysis, _) = BuildVueOnly();

        Assert.Equal(StackKind.JavaScript, analysis.Stack);
        Assert.Equal(WebFramework.Vue, analysis.Framework);
        Assert.Contains("Vue", analysis.DetectedKind);

        var project = Assert.Single(analysis.JsProjects);
        Assert.Equal("Vue（Vite）", project.TemplateName);
    }

    [Fact]
    public void Vueの部品とビューと土台を見分ける()
    {
        var (analysis, _) = BuildVueOnly();

        Assert.Equal(FileRole.WebView, analysis.FindByPath(@"src\App.vue")!.Role);
        Assert.Equal(FileRole.Component, analysis.FindByPath(@"src\components\Counter.vue")!.Role);

        // composables（Vue）と stores は画面の土台として扱う
        Assert.Equal(CodeLayer.UiSupport, analysis.FindByPath(@"src\composables\useAsync.js")!.Layer);
        Assert.Equal(CodeLayer.UiSupport, analysis.FindByPath(@"src\stores\tasks.js")!.Layer);
    }

    [Fact]
    public void Vueの手順ではVite_Vueの雛形とSFCの説明を出す()
    {
        var (_, document) = BuildVueOnly();

        var create = Assert.Single(document.Steps, s => s.Kind == StepKind.CreateProject);
        Assert.Contains(create.IdeOperations, o => o.Contains("--template vue", StringComparison.Ordinal));

        var sfc = Assert.Single(document.Steps, s => s.TargetPath == @"src\components\Counter.vue");
        Assert.Contains(sfc.IdeOperations, o => o.Contains(".vue は", StringComparison.Ordinal));
        Assert.Contains("script setup", sfc.Explanation);
        Assert.Contains("v-if", sfc.Explanation);

        // JSX は React の書き方なので、Vue の解説には出さない
        Assert.DoesNotContain("JSX", sfc.Explanation);
    }


    [Theory]
    [InlineData("node:fs", "fs")]
    [InlineData("ref()", "ref")]
    [InlineData("onMounted()", "onMounted")]
    [InlineData("useState", "useState")]
    [InlineData("v-if", "v-if")]
    public void 公式の書き方をソース中の綴りに合わせる(string keyword, string expected) =>
        Assert.Equal(expected, TutorialBuilder.NormalizeKeywordForSearch(keyword));

    [Fact]
    public void 自動生成の章がnode_modulesとdistの説明になる()
    {
        var document = Build();
        var step = Assert.Single(document.Steps, s => s.Kind == StepKind.IdeGenerated);
        Assert.Contains("node_modules", step.Body);
        Assert.Contains("dist", step.Body);
        Assert.DoesNotContain("obj フォルダー", step.Body);
    }

    [Fact]
    public void ファイル追加の操作がエディターの操作になる()
    {
        var document = Build();
        var step = Assert.Single(document.Steps, s => s.TargetPath == "src\\App.jsx");
        Assert.Equal(TutorialStep.TerminalOperationsTitle, step.OperationsTitle);
        Assert.Contains(step.IdeOperations, o => o.Contains("新しいファイル", StringComparison.Ordinal));
        Assert.Contains(step.IdeOperations, o => o.Contains(".jsx", StringComparison.Ordinal));
    }
}
