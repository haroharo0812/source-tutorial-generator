using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;
using SourceTutor.Core.Repositories;

namespace SourceTutor.Core.Services;

/// <summary>フォルダーを読み込んで解析し、データベースに登録するまでの流れ。</summary>
public sealed class RegistrationService
{
    private readonly ProjectRepository _projects;
    private readonly MasterRepository _master;

    public RegistrationService(ProjectRepository projects, MasterRepository master)
    {
        _projects = projects;
        _master = master;
    }

    /// <summary>読み込み → 解析（DB 保存はしない）。画面で内容を見せてから登録したい場合に使う。</summary>
    public AnalysisResult ScanAndAnalyze(string rootPath, ScanOptions? scanOptions = null, string? projectName = null,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        var scanner = new SourceScanner(scanOptions);
        var scan = scanner.Scan(rootPath, progress, cancellationToken);

        var glossary = LoadGlossarySafely();
        var analyzer = new SolutionAnalyzer(glossary);
        return analyzer.Analyze(scan, projectName);
    }

    /// <summary>読み込み → 解析 → 登録。</summary>
    public (int ProjectId, AnalysisResult Analysis) Register(string rootPath, ScanOptions? scanOptions = null,
        string? projectName = null, string? note = null, IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var analysis = ScanAndAnalyze(rootPath, scanOptions, projectName, progress, cancellationToken);
        var name = string.IsNullOrWhiteSpace(projectName) ? analysis.ProjectName : projectName!;
        var projectId = _projects.Save(analysis, name, note);
        return (projectId, analysis);
    }

    /// <summary>登録済みプロジェクトを、DB の内容から解析結果として組み立て直す。</summary>
    public AnalysisResult RebuildFromDatabase(int projectId)
    {
        var project = _projects.GetProject(projectId)
                      ?? throw new InvalidOperationException($"プロジェクト（ID {projectId}）が見つかりません。");

        var files = _projects.GetFiles(projectId, includeContent: true);
        var scan = new ScanResult { RootPath = project.RootPath };
        scan.Files.AddRange(files);

        var analyzer = new SolutionAnalyzer(LoadGlossarySafely());
        var analysis = analyzer.Analyze(scan, project.ProjectName);
        return analysis;
    }

    private List<GlossaryEntry> LoadGlossarySafely()
    {
        try
        {
            return _master.GetGlossary();
        }
        catch (Exception)
        {
            // 用語集が読めなくても解析自体は続けられるようにする
            return new List<GlossaryEntry>();
        }
    }
}
