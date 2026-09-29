using SourceTutor.Core.Export;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.Tests;

/// <summary>
/// このリポジトリ自身のソースを読み込んで、登録 → 解析 → 手順書生成 → 書き出しまでを通す。
/// 作ったサンプルではなく実物で動くことを確かめるための試験。
/// </summary>
[Collection("database")]
public class SelfScanTests
{
    private readonly DatabaseFixture _fixture;

    public SelfScanTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private void SkipIfUnavailable() =>
        Assert.True(_fixture.IsAvailable,
            $"SQL Server の SQLEXPRESS インスタンスに接続できません。{_fixture.SkipReason}");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SourceTutorialGenerator.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("リポジトリのルートが見つかりません。");
    }

    [Fact]
    public void 自分自身のソースで通しで動く()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();

        var services = new AppServices(new Core.Data.AppConfig
        {
            ConnectionString = _fixture.ConnectionString,
            SourceDescription = "テスト",
        });

        var root = RepositoryRoot();
        var scanOptions = services.BuildScanOptions();

        // samples フォルダーには生成済みの手順書（1 MB 超）が入っているので、解析対象から外す
        scanOptions.ExcludeDirectories.Add("samples");

        // 1) 読み込みと解析
        var (projectId, analysis) = services.Registration.Register(root, scanOptions,
            "SourceTutorialGenerator（自己解析）");

        Assert.True(projectId > 0);
        Assert.True(analysis.Files.Count >= 30, $"読み込んだファイルが少なすぎます: {analysis.Files.Count}");
        Assert.Equal(3, analysis.Projects.Count);
        Assert.NotNull(analysis.Solution);
        Assert.Contains("Windows フォーム アプリ", analysis.DetectedKind);
        Assert.Contains("SQL Server 利用", analysis.DetectedKind);

        // 2) 役割の判定（実物で確かめる）
        Assert.Contains(analysis.Files, f => f.Role == FileRole.EntryPoint && f.FileName == "Program.cs");
        Assert.Contains(analysis.Files, f => f.Role == FileRole.WinFormsForm && f.FileName == "MainForm.cs");
        Assert.Contains(analysis.Files, f => f.Role == FileRole.SqlScript);
        Assert.Contains(analysis.Files, f => f.Role == FileRole.Test);
        Assert.Contains(analysis.Files, f => f.Role == FileRole.Config && f.FileName == "appsettings.json");

        // 3) 作る順番（ライブラリ → アプリ → 起動処理）
        var models = analysis.Files.First(f => f.RelativePath.EndsWith(@"Models\Enums.cs"));
        var repository = analysis.Files.First(f => f.RelativePath.EndsWith(@"Repositories\ProjectRepository.cs"));
        var mainForm = analysis.Files.First(f => f.RelativePath.EndsWith(@"Forms\MainForm.cs"));
        var program = analysis.Files.First(f => f.RelativePath.EndsWith(@"SourceTutor.App\Program.cs"));
        Assert.True(models.TeachOrder < repository.TeachOrder);
        Assert.True(repository.TeachOrder < mainForm.TeachOrder);
        Assert.True(mainForm.TeachOrder < program.TeachOrder);

        // 4) 手順書の生成
        var (document, tutorialId) = services.TutorialGeneration.GenerateAndSave(projectId);
        Assert.True(tutorialId > 0);
        Assert.True(document.StepCount >= 50, $"手順が少なすぎます: {document.StepCount}");
        Assert.True(document.ChapterCount >= 8, $"章が少なすぎます: {document.ChapterCount}");
        Assert.Contains(document.Steps, s => s.Kind == StepKind.Environment);
        Assert.Contains(document.Steps, s => s.Kind == StepKind.CreateSolution);
        Assert.Contains(document.Steps, s => s.Kind == StepKind.AddPackage);
        Assert.Contains(document.Steps, s => s.Kind == StepKind.Database);
        Assert.Contains(document.Steps, s => s.Kind == StepKind.Build);
        Assert.Contains(document.Steps, s => s.Kind == StepKind.Run);
        Assert.Contains(document.Steps, s => s.Kind == StepKind.IdeGenerated);
        Assert.NotEmpty(document.Terms);

        // 5) コードを載せる手順には必ずコードと操作と解説が入っている
        var fileSteps = document.Steps.Where(s => s.Kind == StepKind.AddFile).ToList();
        Assert.True(fileSteps.Count >= 25, $"ファイル作成手順が少なすぎます: {fileSteps.Count}");
        Assert.All(fileSteps, step =>
        {
            Assert.False(string.IsNullOrWhiteSpace(step.CodeBlock), $"{step.TargetPath} にコードがありません。");
            Assert.NotEmpty(step.IdeOperations);
            Assert.False(string.IsNullOrWhiteSpace(step.Explanation), $"{step.TargetPath} に解説がありません。");
            Assert.NotEmpty(step.CheckPoints);
        });

        // 6) 読み込んだ全ソースが、どこかの手順に現れている（取りこぼしがない）
        var coveredPaths = document.Steps
            .Where(s => s.TargetPath is not null)
            .Select(s => s.TargetPath!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = analysis.Files
            .Where(f => f.Role != FileRole.Document)
            .Select(f => f.RelativePath)
            .Where(p => !coveredPaths.Contains(p))
            .ToList();
        Assert.Empty(missing);

        // 7) 書き出し
        var folder = Path.Combine(Path.GetTempPath(), "SourceTutorSelfScan", Guid.NewGuid().ToString("N"));
        try
        {
            var markdown = services.TutorialGeneration.Export(document, ExportFormat.Markdown, folder);
            var html = services.TutorialGeneration.Export(document, ExportFormat.Html, folder);

            var markdownText = File.ReadAllText(markdown);
            Assert.Contains("## 目次", markdownText);
            Assert.Contains("Visual Studio Community 2022", markdownText);
            Assert.True(markdownText.Length > 100_000, $"Markdown が短すぎます: {markdownText.Length} 文字");

            var htmlText = File.ReadAllText(html);
            Assert.StartsWith("<!DOCTYPE html>", htmlText);
            Assert.Contains("target=\"_blank\" rel=\"noopener\"", htmlText);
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
    public void 自分自身のソースで自動生成ファイルを含めても通る()
    {
        SkipIfUnavailable();
        _fixture.CleanTransactionalData();

        var services = new AppServices(new Core.Data.AppConfig
        {
            ConnectionString = _fixture.ConnectionString,
            SourceDescription = "テスト",
        });

        var options = services.BuildScanOptions();
        options.IncludeBuildOutput = true;
        options.MaxFileKilobytes = 256;
        options.ExcludeDirectories.Add("samples");

        var analysis = services.Registration.ScanAndAnalyze(RepositoryRoot(), options, "自己解析（生成物あり）");

        var generated = analysis.IdeGeneratedFiles.ToList();
        Assert.Contains(generated, f => f.RelativePath.Contains(@"obj\", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(generated, f => f.FileName.EndsWith(".GlobalUsings.g.cs", StringComparison.OrdinalIgnoreCase));
        Assert.All(generated, f => Assert.False(string.IsNullOrWhiteSpace(f.IdeReason)));

        var document = services.TutorialGeneration.Generate(analysis);
        var generatedSteps = document.Steps.Where(s => s.IsIdeGenerated).ToList();
        Assert.NotEmpty(generatedSteps);
        Assert.Contains(generatedSteps, s => s.Body!.Contains("obj フォルダー"));
    }
}
