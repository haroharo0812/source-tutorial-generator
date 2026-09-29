using System.ComponentModel;
using System.Windows.Forms;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Views;

/// <summary>
/// ③解析結果を見る。
/// 「どのファイルがどのファイルを使っているか」「どの順番で作るか」「何が自動生成か」を確認する。
/// </summary>
internal sealed class AnalysisView : ViewBase
{
    private readonly ComboBox _projects = ProjectSelector();
    private readonly Button _reload = UiTheme.SecondaryButton("再解析", 100);
    private readonly TextBox _overview = UiTheme.ReadOnlyBox(multiline: true);
    private readonly DataGridView _dependencies = UiTheme.Grid();
    private readonly DataGridView _packages = UiTheme.Grid();
    private readonly DataGridView _generated = UiTheme.Grid();
    private readonly BindingList<DependencyRow> _dependencyRows = new();
    private readonly BindingList<PackageRow> _packageRows = new();
    private readonly BindingList<GeneratedRow> _generatedRows = new();

    public AnalysisView(AppServices services, AppState state) : base(services, state)
    {
        BuildGrids();
        Controls.Add(BuildLayout());
        var toGenerate = UiTheme.PrimaryButton("④ 手順書を作る へ進む", 210);
        toGenerate.Click += (_, _) => GoTo(AppTab.Generate);
        Controls.Add(UiTheme.NextStepBar("作る順番を確かめたら、手順書を生成します。", toGenerate));

        _projects.SelectedIndexChanged += (_, _) => LoadAnalysis();
        _reload.Click += (_, _) => LoadAnalysis();
        State.ProjectsChanged += (_, _) => LoadProjects(_projects);
    }

    public override void OnActivated()
    {
        LoadProjects(_projects);
        if (_dependencyRows.Count == 0 && _generatedRows.Count == 0)
        {
            LoadAnalysis();
        }
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(UiTheme.Heading("③ 解析結果（依存関係と作る順番）"), 0, 0);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 0, 0, 8),
        };
        toolbar.Controls.Add(UiTheme.FieldLabel("プロジェクト"));
        toolbar.Controls.Add(_projects);
        toolbar.Controls.Add(_reload);
        root.Controls.Add(toolbar, 0, 1);

        var tabs = new TabControl { Dock = DockStyle.Fill, Font = UiTheme.BaseFont };

        var overviewPage = new TabPage("概要");
        _overview.Dock = DockStyle.Fill;
        _overview.Font = UiTheme.CodeFont;
        overviewPage.Controls.Add(_overview);
        tabs.TabPages.Add(overviewPage);

        var dependencyPage = new TabPage("依存関係");
        dependencyPage.Controls.Add(_dependencies);
        tabs.TabPages.Add(dependencyPage);

        var packagePage = new TabPage("NuGet パッケージ");
        packagePage.Controls.Add(_packages);
        tabs.TabPages.Add(packagePage);

        var generatedPage = new TabPage("自動生成ファイル");
        generatedPage.Controls.Add(_generated);
        tabs.TabPages.Add(generatedPage);

        root.Controls.Add(tabs, 0, 2);
        return root;
    }

    private void BuildGrids()
    {
        UiTheme.AddColumn(_dependencies, "種類", nameof(DependencyRow.Kind), 110);
        UiTheme.AddColumn(_dependencies, "使う側", nameof(DependencyRow.From), 300, 40);
        UiTheme.AddColumn(_dependencies, "使われる側", nameof(DependencyRow.To), 300, 40);
        UiTheme.AddColumn(_dependencies, "内容", nameof(DependencyRow.Detail), 180, 20);
        _dependencies.DataSource = _dependencyRows;

        UiTheme.AddColumn(_packages, "プロジェクト", nameof(PackageRow.Project), 160);
        UiTheme.AddColumn(_packages, "パッケージ", nameof(PackageRow.PackageId), 230, 30);
        UiTheme.AddColumn(_packages, "バージョン", nameof(PackageRow.Version), 90);
        UiTheme.AddColumn(_packages, "用途", nameof(PackageRow.Purpose), 400, 70);
        _packages.DataSource = _packageRows;

        UiTheme.AddColumn(_generated, "相対パス", nameof(GeneratedRow.Path), 300, 35);
        UiTheme.AddColumn(_generated, "役割", nameof(GeneratedRow.Role), 140);
        UiTheme.AddColumn(_generated, "なぜ自動生成なのか", nameof(GeneratedRow.Reason), 500, 65);
        _generated.DataSource = _generatedRows;
        _generated.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _generated.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
    }

    private void LoadAnalysis()
    {
        if (_projects.SelectedItem is not ProjectItem item)
        {
            return;
        }

        UseWaitCursor = true;
        try
        {
            State.ProjectId = item.ProjectId;
            var analysis = Services.Registration.RebuildFromDatabase(item.ProjectId);

            _overview.Text = BuildOverview(analysis);

            _dependencyRows.Clear();
            foreach (var dependency in analysis.Dependencies
                         .OrderBy(d => d.Kind)
                         .ThenBy(d => d.FromPath, StringComparer.OrdinalIgnoreCase))
            {
                _dependencyRows.Add(new DependencyRow(dependency));
            }

            _packageRows.Clear();
            foreach (var project in analysis.Projects)
            {
                foreach (var package in project.Packages)
                {
                    _packageRows.Add(new PackageRow(project.Name, package));
                }
            }

            _generatedRows.Clear();
            foreach (var file in analysis.IdeGeneratedFiles.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase))
            {
                _generatedRows.Add(new GeneratedRow(file));
            }

            SetStatus($"依存 {_dependencyRows.Count} 件 / NuGet {_packageRows.Count} 件 / 自動生成 {_generatedRows.Count} 件");
        }
        catch (Exception ex)
        {
            ShowError("解析に失敗しました", ex);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private static string BuildOverview(AnalysisResult analysis)
    {
        var lines = new List<string>
        {
            $"ルートパス : {analysis.RootPath}",
            $"推定種別   : {analysis.DetectedKind}",
            $"ファイル数 : {analysis.Files.Count}（うち自動生成 {analysis.IdeGeneratedFiles.Count()}）",
            $"総行数     : {analysis.Files.Sum(f => f.LineCount):N0}",
            $"検出用語   : {analysis.DetectedTerms.Count}",
            string.Empty,
            "■ プロジェクト",
        };

        foreach (var project in analysis.Projects)
        {
            lines.Add($"  ・{project.Name}");
            lines.Add($"      テンプレート : {project.TemplateName}");
            lines.Add($"      フレームワーク: {project.TargetFramework ?? "（既定）"}");
            lines.Add($"      出力         : {project.OutputType ?? "Library"}");
            if (project.Packages.Count > 0)
            {
                lines.Add($"      NuGet        : {string.Join(", ", project.Packages.Select(p => p.PackageId))}");
            }

            if (project.ProjectReferences.Count > 0)
            {
                lines.Add($"      参照         : {string.Join(", ", project.ProjectReferences)}");
            }
        }

        lines.Add(string.Empty);
        lines.Add("■ 層ごとのファイル数（この順番で作る）");
        var layerNo = 0;
        foreach (var group in analysis.Files.GroupBy(f => f.Layer).OrderBy(g => (int)g.Key))
        {
            lines.Add($"  {++layerNo,2}. {FileClassifier.DescribeLayer(group.Key),-16} {group.Count(),3} ファイル");
        }

        lines.Add(string.Empty);
        lines.Add("■ 作る順番");
        foreach (var file in analysis.TeachOrderedFiles)
        {
            var mark = file.IsIdeGenerated ? "（自動生成）" : string.Empty;
            lines.Add($"  {file.TeachOrder,3}. {file.RelativePath}{mark}");
        }

        lines.Add(string.Empty);
        lines.Add("■ 解析ログ");
        foreach (var log in analysis.Logs)
        {
            lines.Add($"  [{log.Level}] {log.Category}: {log.Message}");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private sealed class DependencyRow
    {
        public DependencyRow(FileDependency dependency)
        {
            Kind = dependency.Kind switch
            {
                DependencyKind.TypeReference => "型の参照",
                DependencyKind.ProjectReference => "プロジェクト参照",
                DependencyKind.PackageReference => "NuGet 参照",
                DependencyKind.CompileInclude => "ソース共有",
                _ => dependency.Kind.ToString(),
            };
            From = dependency.FromPath;
            To = dependency.ToPath ?? "（外部）";
            Detail = dependency.Detail ?? string.Empty;
        }

        public string Kind { get; }
        public string From { get; }
        public string To { get; }
        public string Detail { get; }
    }

    private sealed class PackageRow
    {
        public PackageRow(string project, PackageReferenceInfo package)
        {
            Project = project;
            PackageId = package.PackageId;
            Version = package.Version ?? string.Empty;
            Purpose = package.Purpose ?? string.Empty;
        }

        public string Project { get; }
        public string PackageId { get; }
        public string Version { get; }
        public string Purpose { get; }
    }

    private sealed class GeneratedRow
    {
        public GeneratedRow(SourceFileRecord file)
        {
            Path = file.RelativePath;
            Role = FileClassifier.DescribeRole(file.Role);
            Reason = file.IdeReason ?? string.Empty;
        }

        public string Path { get; }
        public string Role { get; }
        public string Reason { get; }
    }
}
