using SourceTutor.Core.Models;
using SourceTutor.Core.Repositories;
using SourceTutor.Core.Services;

namespace SourceTutor.Tests;

/// <summary>
/// 「登録したデータを全部消して初期状態に戻す」処理を確かめる。
/// 消しすぎ（マスタまで消える）も、消し足りない（ID が続きから採番される）も困るので、
/// 残るもの・消えるものを 1 つずつ見る。
/// </summary>
[Collection("database")]
public class MaintenanceTests
{
    private readonly DatabaseFixture _fixture;

    public MaintenanceTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private void SkipIfUnavailable() =>
        Assert.True(_fixture.IsAvailable,
            $"SQL Server の SQLEXPRESS インスタンスに接続できません。{_fixture.SkipReason}");

    private MaintenanceService Maintenance => new(_fixture.Database!);
    private ProjectRepository Projects => new(_fixture.Database!);
    private MasterRepository Master => new(_fixture.Database!);
    private LanguageDefinitionRepository Definitions => new(_fixture.Database!);

    private int RegisterSample(string name) => Projects.Save(TestData.BuildAnalysis(), name, "全消去のテスト");

    /// <summary>⑦ で取り込んだ定義があるように見せる。</summary>
    private void SeedDefinition()
    {
        Definitions.Replace(
            new List<string> { "csharp-keywords" },
            new List<LanguageKeyword>
            {
                new()
                {
                    Keyword = "abstract", Category = KeywordCategory.Reserved, Tech = DefinitionTech.CSharp,
                    SourceKey = "csharp-keywords", Detail = "予約語",
                },
            },
            new List<LanguageFeature>());
    }

    [Fact]
    public void いま入っている件数を数える()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        RegisterSample("件数の確認");

        var contents = Maintenance.GetContents();

        Assert.True(contents.Projects >= 1);
        Assert.True(contents.Files >= 1);
        Assert.False(contents.IsEmpty);
        Assert.True(contents.RegisteredTotal > 0);
    }

    [Fact]
    public void 登録と手順書を全部消して初期状態に戻す()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        RegisterSample("全消去の対象");

        var result = Maintenance.ResetAll();

        Assert.True(result.Projects >= 1);
        Assert.False(result.DefinitionsCleared);

        var after = Maintenance.GetContents();
        Assert.Equal(0, after.Projects);
        Assert.Equal(0, after.Files);
        Assert.Equal(0, after.Elements);
        Assert.Equal(0, after.Tutorials);
        Assert.Equal(0, after.Steps);
        Assert.Equal(0, after.ScanLogs);
    }

    [Fact]
    public void マスタは消さない()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        RegisterSample("マスタ保護の確認");

        Maintenance.ResetAll(includeDefinitions: true);

        // 設定・項目テンプレート・用語集・取得元は、初期状態にも入っているもの
        Assert.NotEmpty(Master.GetSettings());
        Assert.NotEmpty(Master.GetItemTemplates());
        Assert.NotEmpty(Master.GetGlossary());
        Assert.NotEmpty(Definitions.GetSources());
    }

    [Fact]
    public void 既定では取り込んだ定義を残す()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        SeedDefinition();
        RegisterSample("定義を残す確認");

        Maintenance.ResetAll(includeDefinitions: false);

        Assert.NotEmpty(Definitions.GetKeywords());
        Assert.Equal(0, Maintenance.GetContents().Projects);
    }

    [Fact]
    public void 指定すれば取り込んだ定義も消す()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        SeedDefinition();

        var result = Maintenance.ResetAll(includeDefinitions: true);

        Assert.True(result.DefinitionsCleared);
        Assert.Empty(Definitions.GetKeywords());
        Assert.Empty(Definitions.GetFeatures());

        // 取得元は残るが、「いつ取れたか」の記録は消える
        var sources = Definitions.GetSources();
        Assert.NotEmpty(sources);
        Assert.All(sources, s => Assert.Null(s.LastFetchedAt));
    }

    [Fact]
    public void 消したあとは採番が1に戻る()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        RegisterSample("採番の確認 1");
        RegisterSample("採番の確認 2");

        Maintenance.ResetAll();
        var newId = RegisterSample("採番の確認 3");

        Assert.Equal(1, newId);
        _fixture.CleanTransactionalData();
    }

    [Fact]
    public void 空のときは何も起きない()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();
        Maintenance.ResetAll(includeDefinitions: true);

        var contents = Maintenance.GetContents();
        Assert.True(contents.IsEmpty);

        // 2 回続けて実行しても落ちない
        var result = Maintenance.ResetAll(includeDefinitions: true);
        Assert.Equal(0, result.Projects);
    }
}
