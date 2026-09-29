using SourceTutor.Core.Analysis;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;
using SourceTutor.Core.Repositories;
using SourceTutor.Core.Services;

namespace SourceTutor.Tests;

[Collection("database")]
public class RepositoryTests
{
    private readonly DatabaseFixture _fixture;

    public RepositoryTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private void SkipIfUnavailable()
    {
        // DB を使うテストは SQL Server が必要。用意できていないことが分かるように、理由を出して失敗させる
        Assert.True(_fixture.IsAvailable,
            $"SQL Server の SQLEXPRESS インスタンスに接続できません。db フォルダーのスクリプトを実行できる状態にしてください。{_fixture.SkipReason}");
    }

    private ProjectRepository Projects => new(_fixture.Database!);
    private TutorialRepository Tutorials => new(_fixture.Database!);
    private MasterRepository Master => new(_fixture.Database!);

    private int RegisterSample(string name = "Sample")
    {
        var analysis = TestData.BuildAnalysis();
        return Projects.Save(analysis, name, "テスト登録");
    }

    [Fact]
    public void スキーマの表がすべて作られている()
    {
        SkipIfUnavailable();
        foreach (var table in new[]
                 {
                     "m_setting", "m_item_template", "m_glossary", "t_project", "t_source_file", "t_code_element",
                     "t_file_dependency", "t_project_package", "t_tutorial", "t_tutorial_step", "t_tutorial_term",
                     "t_scan_log",
                 })
        {
            Assert.True(_fixture.Database!.TableExists(table), $"{table} がありません。");
        }
    }

    [Fact]
    public void マスタの用語集が読める()
    {
        SkipIfUnavailable();
        var glossary = Master.GetGlossary();
        Assert.NotEmpty(glossary);
        Assert.Contains(glossary, g => g.Term == "ソリューション");
        Assert.All(glossary, g => Assert.False(string.IsNullOrWhiteSpace(g.Description)));
    }

    [Fact]
    public void マスタの項目テンプレートが読める()
    {
        SkipIfUnavailable();
        var templates = Master.GetItemTemplates();
        Assert.Contains(templates, t => t.MatchKind == "role" && t.MatchValue == "WinFormsForm");
        Assert.Contains(templates, t => t.MatchKind == "extension" && t.MatchValue == ".cs");
    }

    [Fact]
    public void 設定を読み書きできる()
    {
        SkipIfUnavailable();
        Master.SetSetting("test.key", "42");
        var settings = Master.GetSettings();
        Assert.Equal("42", settings["test.key"]);
        Assert.Equal(42, MasterRepository.GetInt(settings, "test.key", 0));
        Assert.True(MasterRepository.GetBool(settings, "tutorial.include_glossary", false));
        Assert.NotEmpty(MasterRepository.GetList(settings, "scan.include_extensions", Array.Empty<string>()));
    }

    [Fact]
    public void 解析結果を登録して読み戻せる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();

        var projectId = RegisterSample();
        Assert.True(projectId > 0);

        var project = Projects.GetProject(projectId)!;
        Assert.Equal("Sample", project.ProjectName);
        Assert.Equal(13, project.FileCount);
        Assert.Contains("Windows フォーム アプリ", project.DetectedKind);

        var files = Projects.GetFiles(projectId);
        Assert.Equal(13, files.Count);
        Assert.Equal(files.OrderBy(f => f.TeachOrder).Select(f => f.RelativePath),
            files.Select(f => f.RelativePath));
    }

    [Fact]
    public void ファイルの属性がそのまま保存される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        var designer = Projects.GetFiles(projectId)
            .First(f => f.RelativePath == @"src\Sample.App\Forms\MainForm.Designer.cs");

        Assert.True(designer.IsIdeGenerated);
        Assert.Equal(FileRole.Designer, designer.Role);
        Assert.Equal(LanguageKind.CSharp, designer.Language);
        Assert.Equal(CodeLayer.UiSupport, designer.Layer);
        Assert.Equal("Sample.App", designer.OwningProject);
        Assert.False(string.IsNullOrWhiteSpace(designer.IdeReason));
    }

    [Fact]
    public void 本文は指定したときだけ読み込む()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        var withoutContent = Projects.GetFiles(projectId).First(f => f.FileName == "Customer.cs");
        Assert.Equal(string.Empty, withoutContent.Content);

        var withContent = Projects.GetFiles(projectId, includeContent: true).First(f => f.FileName == "Customer.cs");
        Assert.Equal(TestData.CustomerModelContent, withContent.Content);

        Assert.Equal(TestData.CustomerModelContent, Projects.GetFileContent(withoutContent.SourceFileId));
    }

    [Fact]
    public void 構造は親子関係のまま保存される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();
        var file = Projects.GetFiles(projectId).First(f => f.FileName == "Customer.cs");

        var roots = Projects.GetElements(file.SourceFileId);

        var ns = Assert.Single(roots);
        Assert.Equal(CodeElementKind.Namespace, ns.Kind);
        Assert.Equal(2, ns.Children.Count);
        var customer = ns.Children.First(c => c.Name == "Customer");
        Assert.Equal(3, customer.Children.Count);
        Assert.Equal("顧客 1 件。", customer.DocComment);
    }

    [Fact]
    public void SQLのテーブルと列も保存される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();
        var file = Projects.GetFiles(projectId).First(f => f.FileName == "01_schema.sql");

        var tables = Projects.GetElements(file.SourceFileId);

        Assert.Equal(2, tables.Count);
        Assert.Equal(CodeElementKind.SqlTable, tables[0].Kind);
        Assert.Contains(tables[0].Children, c => c.Name == "customer_id");
    }

    [Fact]
    public void 依存関係がファイルIDで結ばれる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        var dependencies = Projects.GetDependencies(projectId);

        Assert.Contains(dependencies, d =>
            d.Kind == DependencyKind.TypeReference
            && d.FromPath == @"src\Sample.App\Forms\MainForm.cs"
            && d.ToPath == @"src\Sample.Core\Repositories\CustomerRepository.cs");
        Assert.Contains(dependencies, d => d.Kind == DependencyKind.PackageReference && d.ToFileId is null);
    }

    [Fact]
    public void NuGetパッケージが保存される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        var packages = Projects.GetPackages(projectId);

        Assert.Contains(packages, p => p.PackageId == "Microsoft.Data.SqlClient" && p.Version == "7.1.0");
        Assert.All(packages, p => Assert.False(string.IsNullOrWhiteSpace(p.Purpose)));
    }

    [Fact]
    public void スキャンログが保存される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        var logs = Projects.GetLogs(projectId);

        Assert.NotEmpty(logs);
        Assert.Contains(logs, l => l.Category == "解析");
    }

    [Fact]
    public void 備考を更新できる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        Projects.UpdateNote(projectId, "更新後の備考");

        Assert.Equal("更新後の備考", Projects.GetProject(projectId)!.Note);
    }

    [Fact]
    public void プロジェクトを消すと関連も消える()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        Assert.Equal(1, Projects.DeleteProject(projectId));

        Assert.Null(Projects.GetProject(projectId));
        Assert.Empty(Projects.GetFiles(projectId));
        Assert.Empty(Projects.GetDependencies(projectId));
        Assert.Empty(Projects.GetPackages(projectId));
    }

    [Fact]
    public void 一覧は新しい順に並ぶ()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var first = RegisterSample("古い方");
        var second = RegisterSample("新しい方");

        var list = Projects.ListProjects();

        Assert.Equal(second, list[0].ProjectId);
        Assert.Equal(first, list[1].ProjectId);
    }

    [Fact]
    public void 手順書を保存して読み戻せる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();
        var analysis = TestData.BuildAnalysis();
        var document = new TutorialBuilder(new ItemTemplateResolver(Master.GetItemTemplates()),
            new CodeExplainer(Master.GetGlossary())).Build(analysis);

        var tutorialId = Tutorials.Save(document, projectId);
        var loaded = Tutorials.Load(tutorialId)!;

        Assert.Equal(document.StepCount, loaded.StepCount);
        Assert.Equal(document.ChapterCount, loaded.ChapterCount);
        Assert.Equal(document.Title, loaded.Title);
        Assert.Equal(document.Steps.Select(s => s.StepNo), loaded.Steps.Select(s => s.StepNo));
    }

    [Fact]
    public void 操作欄の見出しも保存して読み戻せる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        // JavaScript のソースから作った手順書は「ターミナル / エディターでの操作」になる
        var analysis = JavaScriptTestData.BuildWebAnalysis();
        var document = new TutorialBuilder().Build(analysis);
        var tutorialId = Tutorials.Save(document, projectId);

        var loaded = Tutorials.Load(tutorialId)!;
        var step = Assert.Single(loaded.Steps, s => s.Title.Contains("Node.js を入れる", StringComparison.Ordinal));
        Assert.Equal(TutorialStep.TerminalOperationsTitle, step.OperationsTitle);
    }

    [Fact]
    public void 手順の一覧項目が改行区切りで復元される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();
        var document = new TutorialBuilder().Build(TestData.BuildAnalysis());
        var tutorialId = Tutorials.Save(document, projectId);

        var loaded = Tutorials.Load(tutorialId)!;
        var original = document.Steps.First(s => s.IdeOperations.Count > 0);
        var restored = loaded.Steps.First(s => s.StepNo == original.StepNo);

        Assert.Equal(original.IdeOperations, restored.IdeOperations);
        Assert.Equal(original.CheckPoints, restored.CheckPoints);
        Assert.Equal(original.Pitfalls, restored.Pitfalls);
    }

    [Fact]
    public void 手順書のコードと解説が欠けずに保存される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();
        var document = new TutorialBuilder(new ItemTemplateResolver(), new CodeExplainer(TestData.BuildGlossary()))
            .Build(TestData.BuildAnalysis());
        var tutorialId = Tutorials.Save(document, projectId);

        var loaded = Tutorials.Load(tutorialId)!;
        var step = loaded.Steps.First(s => s.TargetPath == @"src\Sample.Core\Models\Customer.cs");

        Assert.Equal(TestData.CustomerModelContent, step.CodeBlock);
        Assert.Contains("クラス Customer", step.Explanation);
        Assert.Equal(StepKind.AddFile, step.Kind);
    }

    [Fact]
    public void 用語も一緒に保存される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();
        var document = new TutorialBuilder(new ItemTemplateResolver(), new CodeExplainer(Master.GetGlossary()))
            .Build(TestData.BuildAnalysis(Master.GetGlossary()));
        var tutorialId = Tutorials.Save(document, projectId);

        var loaded = Tutorials.Load(tutorialId)!;

        Assert.NotEmpty(loaded.Terms);
        Assert.Contains(loaded.Terms, t => t.Term == "クラス");
    }

    [Fact]
    public void 手順書を削除できる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();
        var tutorialId = Tutorials.Save(new TutorialBuilder().Build(TestData.BuildAnalysis()), projectId);

        Assert.Equal(1, Tutorials.Delete(tutorialId));
        Assert.Null(Tutorials.Load(tutorialId));
    }

    [Fact]
    public void プロジェクトを消すと手順書も消える()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();
        var tutorialId = Tutorials.Save(new TutorialBuilder().Build(TestData.BuildAnalysis()), projectId);

        Projects.DeleteProject(projectId);

        Assert.Null(Tutorials.Load(tutorialId));
    }

    [Fact]
    public void 長い種別や長いパスでも登録できる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();

        var analysis = TestData.BuildAnalysis();

        // 実際に出た値: 5 種類の構成が並ぶと 60 文字を超える
        analysis.DetectedKind = "Windows フォーム アプリ + コンソール アプリ + クラス ライブラリ + テスト プロジェクト + SQL Server 利用";
        Assert.True(analysis.DetectedKind.Length > 60);

        // 深い階層のソースを読み込んだときに出る長さの相対パス
        var deep = analysis.Files.First(f => f.FileName == "Customer.cs");
        deep.RelativePath = string.Join('\\', Enumerable.Repeat("ワークフロー型基幹システム_v2.1_一式", 12)) + @"\Customer.cs";
        Assert.True(deep.RelativePath.Length > 200);

        var projectId = Projects.Save(analysis, new string('長', 250), new string('備', 1200));

        var project = Projects.GetProject(projectId)!;
        Assert.Equal(analysis.DetectedKind, project.DetectedKind);
        Assert.Equal(200, project.ProjectName.Length);
        Assert.Contains(Projects.GetFiles(projectId), f => f.RelativePath == deep.RelativePath);
    }

    [Fact]
    public void 相対パスが上限を超えると分かりやすい例外になる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();

        var analysis = TestData.BuildAnalysis();
        analysis.Files.First().RelativePath = new string('あ', ProjectRepository.MaxRelativePathLength + 1) + ".cs";

        var exception = Assert.Throws<InvalidOperationException>(() => Projects.Save(analysis, "長すぎるパス"));

        Assert.Contains("相対パスが長すぎる", exception.Message);
        Assert.Contains("読み込み直して", exception.Message);
        Assert.Empty(Projects.ListProjects());
    }

    [Fact]
    public void 長いタイトルの手順書でも保存できる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var projectId = RegisterSample();

        var document = new TutorialBuilder().Build(TestData.BuildAnalysis());
        document.Title = new string('題', 600);
        document.Subtitle = new string('副', 700);

        var tutorialId = Tutorials.Save(document, projectId);
        var loaded = Tutorials.Load(tutorialId)!;

        Assert.Equal(500, loaded.Title.Length);
        Assert.Equal(600, loaded.Subtitle!.Length);
        Assert.Equal(document.StepCount, loaded.StepCount);
    }

    [Fact]
    public void 存在しない手順書はnullになる()
    {
        SkipIfUnavailable();
        Assert.Null(Tutorials.Load(-1));
        Assert.Null(Projects.GetProject(-1));
    }
}

[Collection("database")]
public class ServiceTests
{
    private readonly DatabaseFixture _fixture;

    public ServiceTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private void SkipIfUnavailable() =>
        Assert.True(_fixture.IsAvailable,
            $"SQL Server の SQLEXPRESS インスタンスに接続できません。{_fixture.SkipReason}");

    private AppServices CreateServices() =>
        new(new AppConfigStub(_fixture.ConnectionString).ToConfig());

    [Fact]
    public void 登録から手順書生成まで通しで動く()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var services = CreateServices();
        var projectId = services.Projects.Save(TestData.BuildAnalysis(services.Master.GetGlossary()), "通し試験");

        var (document, tutorialId) = services.TutorialGeneration.GenerateAndSave(projectId);

        Assert.True(tutorialId > 0);
        Assert.True(document.StepCount > 30);
        Assert.Contains(document.Steps, s => s.Kind == StepKind.AddFile);
        Assert.Contains(document.Terms, t => t.Term == "ソリューション");
    }

    [Fact]
    public void 登録済みから解析結果を組み立て直せる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var services = CreateServices();
        var projectId = services.Projects.Save(TestData.BuildAnalysis(), "再解析");

        var analysis = services.Registration.RebuildFromDatabase(projectId);

        Assert.Equal(13, analysis.Files.Count);
        Assert.Equal(3, analysis.Projects.Count);
        Assert.NotEmpty(analysis.Dependencies);
    }

    [Fact]
    public void 手順書をファイルに書き出せる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        var services = CreateServices();
        var projectId = services.Projects.Save(TestData.BuildAnalysis(), "書き出し");
        var (document, _) = services.TutorialGeneration.GenerateAndSave(projectId);

        var folder = Path.Combine(Path.GetTempPath(), "SourceTutorTests", Guid.NewGuid().ToString("N"));
        try
        {
            var markdown = services.TutorialGeneration.Export(document, ExportFormat.Markdown, folder);
            var html = services.TutorialGeneration.Export(document, ExportFormat.Html, folder);
            var text = services.TutorialGeneration.Export(document, ExportFormat.Text, folder);

            Assert.True(File.Exists(markdown));
            Assert.True(File.Exists(html));
            Assert.True(File.Exists(text));
            Assert.Contains("# ", File.ReadAllText(markdown));
            Assert.True(new FileInfo(html).Length > 10_000);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void マスタからスキャン条件を組み立てる()
    {
        SkipIfUnavailable();
        var services = CreateServices();

        var options = services.BuildScanOptions();

        Assert.Contains(".cs", options.IncludeExtensions);
        Assert.Contains("obj", options.ExcludeDirectories);
        Assert.True(options.MaxFileKilobytes > 0);
    }

    [Fact]
    public void マスタから手順書オプションを組み立てる()
    {
        SkipIfUnavailable();
        var services = CreateServices();

        var options = services.BuildTutorialOptions();

        Assert.True(options.IncludeGlossary);
        Assert.True(options.MaxCodeLines > 0);
    }

    [Fact]
    public void 存在しないプロジェクトIDは例外になる()
    {
        SkipIfUnavailable();
        var services = CreateServices();
        Assert.Throws<InvalidOperationException>(() => services.TutorialGeneration.GenerateAndSave(-1));
    }

    [Fact]
    public void 出力先が未指定なら例外になる()
    {
        var services = new TutorialServiceStub();
        Assert.Throws<ArgumentException>(() => services.ExportWithEmptyFolder());
    }

    private sealed class AppConfigStub
    {
        private readonly string _connectionString;

        public AppConfigStub(string connectionString)
        {
            _connectionString = connectionString;
        }

        public Core.Data.AppConfig ToConfig() => new()
        {
            ConnectionString = _connectionString,
            SourceDescription = "テスト",
        };
    }

    private sealed class TutorialServiceStub
    {
        public void ExportWithEmptyFolder()
        {
            var service = new TutorialService(
                new ProjectRepository(new Core.Data.SqlDatabase("Server=.;Database=x;")),
                new TutorialRepository(new Core.Data.SqlDatabase("Server=.;Database=x;")),
                new MasterRepository(new Core.Data.SqlDatabase("Server=.;Database=x;")));
            service.Export(new TutorialDocument { Title = "t" }, ExportFormat.Markdown, "   ");
        }
    }
}
