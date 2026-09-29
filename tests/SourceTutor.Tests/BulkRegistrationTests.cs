using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.Tests;

/// <summary>一括登録の候補探索（データベース不要な部分）。</summary>
public sealed class BulkCandidateTests : IDisposable
{
    private readonly string _root;

    public BulkCandidateTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "SourceTutorBulk", Guid.NewGuid().ToString("N"));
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
        }
    }

    private void Write(string relativePath, string content = "class A { }")
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static BulkRegistrationService Service() =>
        new(new RegistrationService(
                new Core.Repositories.ProjectRepository(new Core.Data.SqlDatabase("Server=.;Database=x;")),
                new Core.Repositories.MasterRepository(new Core.Data.SqlDatabase("Server=.;Database=x;"))),
            new Core.Repositories.ProjectRepository(new Core.Data.SqlDatabase("Server=.;Database=x;")));

    [Fact]
    public void slnを持つフォルダーを候補にする()
    {
        Write(@"projA\projA.sln", "Microsoft Visual Studio Solution File");
        Write(@"projA\src\App\App.cs");

        var candidates = Service().FindCandidates(_root);

        var candidate = Assert.Single(candidates);
        Assert.Equal("projA", candidate.Name);
        Assert.Equal(".sln", candidate.Marker);
    }

    [Fact]
    public void csprojだけでも候補にする()
    {
        Write(@"projB\projB.csproj", "<Project />");
        Write(@"projB\Program.cs");

        var candidate = Assert.Single(Service().FindCandidates(_root));

        Assert.Equal(".csproj", candidate.Marker);
    }

    [Fact]
    public void ソースだけのフォルダーも候補にする()
    {
        Write(@"docsOnly\memo.cs");

        var candidate = Assert.Single(Service().FindCandidates(_root));

        Assert.Equal("ソースのみ", candidate.Marker);
    }

    [Fact]
    public void 対象ファイルが無いフォルダーは候補にしない()
    {
        Directory.CreateDirectory(Path.Combine(_root, "empty"));
        Write(@"images\logo.png", "binary");

        Assert.Empty(Service().FindCandidates(_root));
    }

    [Fact]
    public void 複数のプロジェクトを見つけて相対パス順に並べる()
    {
        Write(@"zeta\zeta.csproj", "<Project />");
        Write(@"alpha\alpha.sln", "sln");
        Write(@"mid\mid.cs");

        var candidates = Service().FindCandidates(_root);

        Assert.Equal(new[] { "alpha", "mid", "zeta" }, candidates.Select(c => c.Name));
    }

    [Fact]
    public void slnが見つかったらその下は掘らない()
    {
        Write(@"solution\solution.sln", "sln");
        Write(@"solution\src\Core\Core.csproj", "<Project />");
        Write(@"solution\src\App\App.csproj", "<Project />");

        var candidate = Assert.Single(Service().FindCandidates(_root, maxDepth: 3));

        Assert.Equal("solution", candidate.Name);
    }

    [Fact]
    public void 探索の深さで見つかる範囲が変わる()
    {
        Write(Path.Combine("group", "nested", "nested.csproj"), "<Project />");
        Write(Path.Combine("group", "readme.txt"), "memo");

        // 直下だけを見ると、group が 1 プロジェクトとして拾われる
        var shallow = Assert.Single(Service().FindCandidates(_root, maxDepth: 1));
        Assert.Equal("group", shallow.Name);

        // 2 階層見ると、子の nested が候補になり、親の group は候補にならない
        var deep = Assert.Single(Service().FindCandidates(_root, maxDepth: 2));

        // 下の階層のフォルダーは「親\子」がそのままプロジェクト名になる
        Assert.Equal(Path.Combine("group", "nested"), deep.Name);
        Assert.Equal(".csproj", deep.Marker);
    }

    [Fact]
    public void まとめただけの親フォルダーを1プロジェクトにしない()
    {
        Write(@"category\projX\projX.sln", "sln");
        Write(@"category\projY\projY.csproj", "<Project />");

        var candidates = Service().FindCandidates(_root, maxDepth: 2);

        Assert.Equal(
            new[] { Path.Combine("category", "projX"), Path.Combine("category", "projY") },
            candidates.Select(c => c.Name));
        Assert.DoesNotContain(candidates, c => c.Name == "category");
    }

    [Fact]
    public void 直下にslnがあれば子は見ない()
    {
        Write(@"outer\outer.sln", "sln");
        Write(@"outer\inner\inner.csproj", "<Project />");

        var candidate = Assert.Single(Service().FindCandidates(_root, maxDepth: 3));

        Assert.Equal("outer", candidate.Name);
        Assert.Equal(".sln", candidate.Marker);
    }

    [Fact]
    public void 対象ファイル数を数える()
    {
        Write(@"counted\counted.csproj", "<Project />");
        Write(@"counted\A.cs");
        Write(@"counted\B.cs");
        Write(@"counted\logo.png", "binary");
        Write(@"counted\obj\Debug\generated.cs");

        var candidate = Assert.Single(Service().FindCandidates(_root));

        // .csproj + A.cs + B.cs = 3 件。png と obj 配下は数えない
        Assert.Equal(3, candidate.FileCount);
    }

    [Fact]
    public void 除外フォルダーは候補にしない()
    {
        Write(@"obj\Debug\x.cs");
        Write(@"node_modules\pkg\index.js");
        Write(@"real\real.csproj", "<Project />");

        var candidate = Assert.Single(Service().FindCandidates(_root));

        Assert.Equal("real", candidate.Name);
    }

    [Fact]
    public void 存在しないフォルダーは例外になる()
    {
        Assert.Throws<DirectoryNotFoundException>(() =>
            Service().FindCandidates(Path.Combine(_root, "missing")));
        Assert.Throws<ArgumentException>(() => Service().FindCandidates("  "));
    }

    [Fact]
    public void 中止できる()
    {
        for (var i = 0; i < 5; i++)
        {
            Write($@"p{i}\p{i}.csproj", "<Project />");
        }

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            Service().FindCandidates(_root, 2, null, null, cancellation.Token));
    }
}

/// <summary>一括登録の本体（データベースを使う）。</summary>
[Collection("database")]
public sealed class BulkRegistrationTests : IDisposable
{
    private readonly DatabaseFixture _fixture;
    private readonly string _root;

    public BulkRegistrationTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
        _root = Path.Combine(Path.GetTempPath(), "SourceTutorBulkDb", Guid.NewGuid().ToString("N"));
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
        }
    }

    private void SkipIfUnavailable() =>
        Assert.True(_fixture.IsAvailable,
            $"SQL Server の SQLEXPRESS インスタンスに接続できません。{_fixture.SkipReason}");

    private AppServices Services() => new(new Core.Data.AppConfig
    {
        ConnectionString = _fixture.ConnectionString,
        SourceDescription = "テスト",
    });

    private void CreateProjectFolder(string name, int sourceCount = 2)
    {
        var folder = Path.Combine(_root, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{name}.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        for (var i = 0; i < sourceCount; i++)
        {
            File.WriteAllText(Path.Combine(folder, $"Class{i}.cs"),
                $"namespace {name};\n\n/// <summary>テスト用の型。</summary>\npublic sealed class Class{i}\n{{\n    public int Value {{ get; set; }}\n}}\n");
        }
    }

    [Fact]
    public void 複数のプロジェクトをまとめて登録できる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        CreateProjectFolder("alpha");
        CreateProjectFolder("beta");
        CreateProjectFolder("gamma");

        var services = Services();
        var candidates = services.BulkRegistration.FindCandidates(_root);
        Assert.Equal(3, candidates.Count);

        var results = services.BulkRegistration.RegisterAll(candidates);

        Assert.Equal(3, results.Count);
        Assert.All(results, r => Assert.True(r.Succeeded, r.Error));
        Assert.All(results, r => Assert.True(r.ProjectId > 0));
        Assert.Equal(3, services.Projects.ListProjects().Count);
        Assert.Contains(services.Projects.ListProjects(), p => p.ProjectName == "beta");
    }

    [Fact]
    public void 進み具合が順番に通知される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        CreateProjectFolder("one");
        CreateProjectFolder("two");

        var services = Services();
        var candidates = services.BulkRegistration.FindCandidates(_root);
        var reports = new List<BulkProgress>();

        services.BulkRegistration.RegisterAll(candidates, progress: new Progress<BulkProgress>(reports.Add));

        // Progress<T> は別スレッドへ投げるので、届くまで少し待つ
        var deadline = DateTime.Now.AddSeconds(5);
        while (reports.Count(r => r.Completed is not null) < 2 && DateTime.Now < deadline)
        {
            Thread.Sleep(50);
        }

        Assert.Equal(2, reports.Count(r => r.Completed is not null));
        Assert.All(reports, r => Assert.Equal(2, r.Total));
        Assert.Contains(reports, r => r.Phase.Contains("読み込み"));
    }

    [Fact]
    public void 登録済みのフォルダーは飛ばせる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        CreateProjectFolder("already");

        var services = Services();
        var first = services.BulkRegistration.FindCandidates(_root);
        services.BulkRegistration.RegisterAll(first);

        // 探索し直すと「登録済み」の印が付く
        var second = services.BulkRegistration.FindCandidates(_root);
        Assert.True(Assert.Single(second).AlreadyRegistered);

        var skipped = services.BulkRegistration.RegisterAll(second, skipAlreadyRegistered: true);

        Assert.True(Assert.Single(skipped).Skipped);
        Assert.Single(services.Projects.ListProjects());
    }

    [Fact]
    public void 飛ばさない指定なら二重に登録する()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        CreateProjectFolder("twice");

        var services = Services();
        services.BulkRegistration.RegisterAll(services.BulkRegistration.FindCandidates(_root));
        var again = services.BulkRegistration.RegisterAll(
            services.BulkRegistration.FindCandidates(_root), skipAlreadyRegistered: false);

        Assert.True(Assert.Single(again).Succeeded);
        Assert.Equal(2, services.Projects.ListProjects().Count);
    }

    [Fact]
    public void 一件失敗しても残りは登録される()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        CreateProjectFolder("good1");
        CreateProjectFolder("good2");

        var services = Services();
        var candidates = services.BulkRegistration.FindCandidates(_root).ToList();

        // 途中に「存在しないフォルダー」を混ぜて、失敗しても止まらないことを確かめる
        candidates.Insert(1, new BulkCandidate
        {
            FullPath = Path.Combine(_root, "missing-folder"),
            Name = "missing-folder",
            RelativePath = "missing-folder",
            Marker = ".csproj",
        });

        var results = services.BulkRegistration.RegisterAll(candidates);

        Assert.Equal(3, results.Count);
        Assert.Equal(2, results.Count(r => r.Succeeded));
        var failed = Assert.Single(results, r => !r.Succeeded && !r.Skipped);
        Assert.False(string.IsNullOrWhiteSpace(failed.Error));
        Assert.Equal(2, services.Projects.ListProjects().Count);
    }

    [Fact]
    public void 備考をすべてのプロジェクトに入れられる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        CreateProjectFolder("noted1");
        CreateProjectFolder("noted2");

        var services = Services();
        services.BulkRegistration.RegisterAll(
            services.BulkRegistration.FindCandidates(_root), note: "2026-09-23 一括登録");

        Assert.All(services.Projects.ListProjects(), p => Assert.Equal("2026-09-23 一括登録", p.Note));
    }

    [Fact]
    public void 登録した内容から手順書を作れる()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        CreateProjectFolder("buildable", sourceCount: 3);

        var services = Services();
        var results = services.BulkRegistration.RegisterAll(services.BulkRegistration.FindCandidates(_root));
        var projectId = Assert.Single(results).ProjectId;

        var (document, tutorialId) = services.TutorialGeneration.GenerateAndSave(projectId);

        Assert.True(tutorialId > 0);
        Assert.Contains(document.Steps, s => s.Kind == StepKind.AddFile);
    }
}
