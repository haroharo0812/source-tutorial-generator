using SourceTutor.Core.Data;
using SourceTutor.Core.Models;
using SourceTutor.Core.Repositories;

namespace SourceTutor.Core.Services;

/// <summary>
/// アプリ全体で使い回す部品をまとめて作る場所（簡易 DI）。
/// 画面側は new AppServices(config) だけを知っていればよいようにする。
/// </summary>
public sealed class AppServices
{
    public AppServices(AppConfig config)
    {
        Config = config;
        Database = new SqlDatabase(config.ConnectionString);
        Master = new MasterRepository(Database);
        Projects = new ProjectRepository(Database);
        Tutorials = new TutorialRepository(Database);
        LanguageDefinitions = new LanguageDefinitionRepository(Database);
        Registration = new RegistrationService(Projects, Master);
        BulkRegistration = new BulkRegistrationService(Registration, Projects);
        TutorialGeneration = new TutorialService(Projects, Tutorials, Master, LanguageDefinitions);
        Definitions = new LanguageDefinitionService(LanguageDefinitions, Master);
        Maintenance = new MaintenanceService(Database);
    }

    public AppConfig Config { get; }
    public SqlDatabase Database { get; }
    public MasterRepository Master { get; }
    public ProjectRepository Projects { get; }
    public TutorialRepository Tutorials { get; }
    public LanguageDefinitionRepository LanguageDefinitions { get; }
    public RegistrationService Registration { get; }
    public BulkRegistrationService BulkRegistration { get; }
    public TutorialService TutorialGeneration { get; }

    /// <summary>C# の言語定義を Microsoft 公式から取り込む。</summary>
    public LanguageDefinitionService Definitions { get; }

    /// <summary>登録したデータをまとめて消して、初期状態へ戻す。</summary>
    public MaintenanceService Maintenance { get; }

    /// <summary>スキャン条件の既定値をマスタから作る。</summary>
    public ScanOptions BuildScanOptions()
    {
        var options = new ScanOptions();
        try
        {
            var settings = Master.GetSettings();
            options.IncludeExtensions.Clear();
            options.IncludeExtensions.AddRange(
                MasterRepository.GetList(settings, "scan.include_extensions", ScanOptions.DefaultIncludeExtensions));
            options.ExcludeDirectories.Clear();
            options.ExcludeDirectories.AddRange(
                MasterRepository.GetList(settings, "scan.exclude_directories", ScanOptions.DefaultExcludeDirectories));
            options.MaxFileKilobytes = MasterRepository.GetInt(settings, "scan.max_file_kb", 512);
        }
        catch (Exception)
        {
            // マスタが読めないときは組み込みの既定値で動かす（初回起動でも止まらないようにする）
        }

        return options;
    }

    /// <summary>手順書オプションの既定値をマスタから作る。</summary>
    public TutorialOptions BuildTutorialOptions()
    {
        var options = TutorialOptions.Default;
        try
        {
            var settings = Master.GetSettings();
            options.IncludeIdeGeneratedChapter =
                MasterRepository.GetBool(settings, "tutorial.include_ide_generated", true);
            options.IncludeGlossary = MasterRepository.GetBool(settings, "tutorial.include_glossary", true);
            options.MaxCodeLines = MasterRepository.GetInt(settings, "tutorial.max_code_lines", 600);
        }
        catch (Exception)
        {
        }

        return options;
    }
}
