using System.Text;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Export;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Models;
using SourceTutor.Core.Repositories;

namespace SourceTutor.Core.Services;

/// <summary>手順書の生成・保存・書き出し。</summary>
public sealed class TutorialService
{
    private readonly ProjectRepository _projects;
    private readonly TutorialRepository _tutorials;
    private readonly MasterRepository _master;
    private readonly LanguageDefinitionRepository? _definitions;

    public TutorialService(ProjectRepository projects, TutorialRepository tutorials, MasterRepository master,
        LanguageDefinitionRepository? definitions = null)
    {
        _projects = projects;
        _tutorials = tutorials;
        _master = master;
        _definitions = definitions;
    }

    /// <summary>解析結果から手順書を作る（DB 保存はしない）。</summary>
    public TutorialDocument Generate(AnalysisResult analysis, TutorialOptions? options = null)
    {
        var glossary = LoadSafely(_master.GetGlossary);
        var templates = LoadSafely(_master.GetItemTemplates);
        var keywords = _definitions is null
            ? new List<LanguageKeyword>()
            : LoadSafely(_definitions.GetKeywords);
        var builder = new TutorialBuilder(new ItemTemplateResolver(templates), new CodeExplainer(glossary), keywords);
        return builder.Build(analysis, options);
    }

    /// <summary>登録済みプロジェクトから手順書を作って保存する。</summary>
    public (TutorialDocument Document, int TutorialId) GenerateAndSave(int projectId, TutorialOptions? options = null,
        IProgress<string>? progress = null)
    {
        progress?.Report("登録済みのソースを読み出しています…");
        var project = _projects.GetProject(projectId)
                      ?? throw new InvalidOperationException($"プロジェクト（ID {projectId}）が見つかりません。");
        var files = _projects.GetFiles(projectId, includeContent: true);
        var scan = new ScanResult { RootPath = project.RootPath };
        scan.Files.AddRange(files);

        progress?.Report("ソースコードを解析しています…");
        var analyzer = new SolutionAnalyzer(LoadSafely(_master.GetGlossary));
        var analysis = analyzer.Analyze(scan, project.ProjectName);

        progress?.Report("手順書を組み立てています…");
        var document = Generate(analysis, options);

        progress?.Report("手順書を保存しています…");
        var tutorialId = _tutorials.Save(document, projectId);
        progress?.Report($"完了（{document.ChapterCount} 章 / {document.StepCount} 手順）");
        return (document, tutorialId);
    }

    public List<TutorialDocument> List(int? projectId = null) => _tutorials.ListTutorials(projectId);

    public TutorialDocument? Load(int tutorialId) => _tutorials.Load(tutorialId);

    public int Delete(int tutorialId) => _tutorials.Delete(tutorialId);

    /// <summary>指定した形式でファイルに書き出す。戻り値は書き出したファイルのパス。</summary>
    public string Export(TutorialDocument document, ExportFormat format, string folder, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new ArgumentException("出力先フォルダーを指定してください。", nameof(folder));
        }

        Directory.CreateDirectory(folder);
        var name = fileName ?? MakeFileName(document, format);
        var path = Path.Combine(folder, name);

        var text = format switch
        {
            ExportFormat.Markdown => MarkdownExporter.Export(document),
            ExportFormat.Html => HtmlExporter.Export(document),
            ExportFormat.Text => TextExporter.Export(document),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };

        // BOM 付き UTF-8 で書き出す。Windows のメモ帳や Excel でも文字化けしないようにする
        File.WriteAllText(path, text, new UTF8Encoding(true));
        return path;
    }

    internal static string MakeFileName(TutorialDocument document, ExportFormat format)
    {
        var extension = format switch
        {
            ExportFormat.Markdown => ".md",
            ExportFormat.Html => ".html",
            _ => ".txt",
        };

        var safeTitle = new string(document.Title
            .Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)
            .ToArray());
        if (safeTitle.Length > 80)
        {
            safeTitle = safeTitle[..80];
        }

        return $"{safeTitle}_{document.GeneratedAt:yyyyMMdd_HHmm}{extension}";
    }

    private static List<T> LoadSafely<T>(Func<List<T>> load)
    {
        try
        {
            return load();
        }
        catch (Exception)
        {
            return new List<T>();
        }
    }
}

/// <summary>書き出し形式。</summary>
public enum ExportFormat
{
    Markdown = 0,
    Html = 1,
    Text = 2,
}
