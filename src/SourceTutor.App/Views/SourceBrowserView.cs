using System.ComponentModel;
using System.Windows.Forms;
using SourceTutor.App.Controls;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Views;

/// <summary>
/// ②登録したソースを見る。
/// ファイル一覧・本文・構造（クラスとメンバー）を並べて、何が入っているかを確認する。
/// </summary>
internal sealed class SourceBrowserView : ViewBase
{
    private readonly ComboBox _projects = ProjectSelector();
    private readonly ComboBox _roleFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly TextBox _keyword = new() { Width = 220, Font = UiTheme.BaseFont };
    private readonly CheckBox _hideGenerated = new() { Text = "自動生成ファイルを隠す", AutoSize = true };
    private readonly DataGridView _files = UiTheme.Grid();
    private readonly BindingList<FileRow> _rows = new();
    private readonly CodeViewer _code = new();
    private readonly TreeView _structure = new()
    {
        Dock = DockStyle.Fill,
        Font = UiTheme.BaseFont,
        HideSelection = false,
        BorderStyle = BorderStyle.FixedSingle,
    };

    private readonly TextBox _detail = UiTheme.ReadOnlyBox(multiline: true);
    private List<SourceFileRecord> _allFiles = new();

    public SourceBrowserView(AppServices services, AppState state) : base(services, state)
    {
        _roleFilter.Items.Add("すべての役割");
        foreach (FileRole role in Enum.GetValues<FileRole>())
        {
            _roleFilter.Items.Add(FileClassifier.DescribeRole(role));
        }

        _roleFilter.SelectedIndex = 0;

        BuildGrid();
        Controls.Add(BuildLayout());
        var toGenerate = UiTheme.PrimaryButton("④ 手順書を作る へ進む", 210);
        toGenerate.Click += (_, _) => GoTo(AppTab.Generate);
        Controls.Add(UiTheme.NextStepBar("内容を確かめたら、手順書を生成します。", toGenerate));

        _projects.SelectedIndexChanged += (_, _) => LoadFiles();
        _roleFilter.SelectedIndexChanged += (_, _) => ApplyFilter();
        _keyword.TextChanged += (_, _) => ApplyFilter();
        _hideGenerated.CheckedChanged += (_, _) => ApplyFilter();
        _files.SelectionChanged += (_, _) => ShowSelected();
        _structure.AfterSelect += (_, e) => ShowElement(e.Node?.Tag as CodeElementNode);
        State.ProjectsChanged += (_, _) => LoadProjects(_projects);
    }

    public override void OnActivated()
    {
        LoadProjects(_projects);
        if (_rows.Count == 0)
        {
            LoadFiles();
        }
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(UiTheme.Heading("② 登録したソースを見る"), 0, 0);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 0, 0, 8),
        };
        toolbar.Controls.Add(UiTheme.FieldLabel("プロジェクト"));
        toolbar.Controls.Add(_projects);
        toolbar.Controls.Add(UiTheme.FieldLabel("役割"));
        toolbar.Controls.Add(_roleFilter);
        toolbar.Controls.Add(UiTheme.FieldLabel("絞り込み"));
        toolbar.Controls.Add(_keyword);
        _hideGenerated.Margin = new Padding(12, 8, 0, 0);
        toolbar.Controls.Add(_hideGenerated);
        root.Controls.Add(toolbar, 0, 1);

        var right = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
        };
        var codeGroup = UiTheme.Group("ソース本文");
        codeGroup.Dock = DockStyle.Fill;
        codeGroup.Controls.Add(_code);
        right.Panel1.Controls.Add(codeGroup);

        var structureSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
        var treeGroup = UiTheme.Group("構造（クラスとメンバー）");
        treeGroup.Dock = DockStyle.Fill;
        treeGroup.Controls.Add(_structure);
        structureSplit.Panel1.Controls.Add(treeGroup);

        var detailGroup = UiTheme.Group("選択した要素の説明");
        detailGroup.Dock = DockStyle.Fill;
        _detail.Dock = DockStyle.Fill;
        detailGroup.Controls.Add(_detail);
        structureSplit.Panel2.Controls.Add(detailGroup);
        UiTheme.ApplySplitRatio(structureSplit, 0.45);
        right.Panel2.Controls.Add(structureSplit);
        UiTheme.ApplySplitRatio(right, 0.6);

        var main = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
        var listGroup = UiTheme.Group("ファイル一覧（作る順）");
        listGroup.Dock = DockStyle.Fill;
        listGroup.Controls.Add(_files);
        main.Panel1.Controls.Add(listGroup);
        main.Panel2.Controls.Add(right);
        UiTheme.ApplySplitRatio(main, 0.42);

        root.Controls.Add(main, 0, 2);
        return root;
    }

    private void BuildGrid()
    {
        UiTheme.AddColumn(_files, "順", nameof(FileRow.TeachOrder), 40, rightAligned: true);
        UiTheme.AddColumn(_files, "相対パス", nameof(FileRow.Path), 280, 45);
        UiTheme.AddColumn(_files, "役割", nameof(FileRow.Role), 120, 20);
        UiTheme.AddColumn(_files, "層", nameof(FileRow.Layer), 120, 20);
        UiTheme.AddColumn(_files, "行", nameof(FileRow.Lines), 50, rightAligned: true);
        UiTheme.AddColumn(_files, "自動", nameof(FileRow.Generated), 45);
        _files.DataSource = _rows;
        _files.RowPrePaint += (_, e) =>
        {
            if (_files.Rows[e.RowIndex].DataBoundItem is FileRow { IsGenerated: true })
            {
                _files.Rows[e.RowIndex].DefaultCellStyle.BackColor = UiTheme.GeneratedBack;
                _files.Rows[e.RowIndex].DefaultCellStyle.ForeColor = UiTheme.GeneratedFore;
            }
        };
    }

    private void LoadFiles()
    {
        if (_projects.SelectedItem is not ProjectItem item)
        {
            _rows.Clear();
            _allFiles = new List<SourceFileRecord>();
            return;
        }

        try
        {
            State.ProjectId = item.ProjectId;
            _allFiles = Services.Projects.GetFiles(item.ProjectId, includeContent: true);
            foreach (var file in _allFiles)
            {
                file.Elements.AddRange(Services.Projects.GetElements(file.SourceFileId));
            }

            ApplyFilter();
            SetStatus($"{_allFiles.Count} ファイルを読み込みました。");
        }
        catch (Exception ex)
        {
            ShowError("ファイル一覧の取得に失敗しました", ex);
        }
    }

    private void ApplyFilter()
    {
        var keyword = _keyword.Text.Trim();
        var role = _roleFilter.SelectedIndex <= 0 ? null : (string?)_roleFilter.SelectedItem?.ToString();

        _rows.Clear();
        foreach (var file in _allFiles)
        {
            if (_hideGenerated.Checked && file.IsIdeGenerated)
            {
                continue;
            }

            if (role is not null && FileClassifier.DescribeRole(file.Role) != role)
            {
                continue;
            }

            if (keyword.Length > 0
                && !file.RelativePath.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                && !(file.Summary ?? string.Empty).Contains(keyword, StringComparison.OrdinalIgnoreCase)
                && !file.Content.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _rows.Add(new FileRow(file));
        }

        SetStatus($"{_rows.Count} / {_allFiles.Count} ファイルを表示しています。");
    }

    private void ShowSelected()
    {
        if (_files.CurrentRow?.DataBoundItem is not FileRow row)
        {
            return;
        }

        var file = _allFiles.FirstOrDefault(f => f.SourceFileId == row.SourceFileId);
        if (file is null)
        {
            return;
        }

        _code.Source = file.Content;
        _code.Info = $"{file.RelativePath}　（{FileClassifier.DescribeRole(file.Role)} / {file.LineCount:N0} 行）";

        _structure.BeginUpdate();
        _structure.Nodes.Clear();
        foreach (var element in file.Elements)
        {
            _structure.Nodes.Add(BuildNode(element));
        }

        _structure.ExpandAll();
        _structure.EndUpdate();

        _detail.Text = string.Join(Environment.NewLine,
            $"相対パス: {file.RelativePath}",
            $"役割: {FileClassifier.DescribeRole(file.Role)}",
            $"層: {FileClassifier.DescribeLayer(file.Layer)}",
            $"所属プロジェクト: {file.OwningProject ?? "（不明）"}",
            $"作る順番: {file.TeachOrder}",
            $"行数: {file.LineCount:N0}　サイズ: {file.ByteSize:N0} バイト",
            $"SHA-256: {file.Sha256}",
            string.Empty,
            $"要約: {file.Summary}",
            file.IsIdeGenerated
                ? Environment.NewLine + "【自動生成ファイル】" + Environment.NewLine + file.IdeReason
                : string.Empty);
    }

    private static TreeNode BuildNode(CodeElementNode element)
    {
        var label = element.Kind switch
        {
            CodeElementKind.Namespace => $"namespace {element.Name}",
            CodeElementKind.SqlTable => $"テーブル {element.Name}",
            CodeElementKind.SqlColumn => $"列 {element.Name}",
            _ => $"{SolutionAnalyzer.DescribeKind(element.Kind)} {element.Name}",
        };

        var node = new TreeNode($"{label}　({element.StartLine}-{element.EndLine})") { Tag = element };
        foreach (var child in element.Children)
        {
            node.Nodes.Add(BuildNode(child));
        }

        return node;
    }

    private void ShowElement(CodeElementNode? element)
    {
        if (element is null)
        {
            return;
        }

        var lines = new List<string>
        {
            $"種類: {SolutionAnalyzer.DescribeKind(element.Kind)}",
            $"名前: {element.Name}",
            $"位置: {element.StartLine} 行目 〜 {element.EndLine} 行目",
        };

        if (!string.IsNullOrWhiteSpace(element.Modifiers))
        {
            lines.Add($"修飾子: {element.Modifiers}");
        }

        if (!string.IsNullOrWhiteSpace(element.BaseTypes))
        {
            lines.Add($"継承・実装: {element.BaseTypes}");
        }

        if (!string.IsNullOrWhiteSpace(element.DocComment))
        {
            lines.Add($"コメント: {element.DocComment}");
        }

        if (!string.IsNullOrWhiteSpace(element.Signature))
        {
            lines.Add(string.Empty);
            lines.Add("宣言:");
            lines.Add(element.Signature!);
        }

        _detail.Text = string.Join(Environment.NewLine, lines);
    }

    private sealed class FileRow
    {
        public FileRow(SourceFileRecord file)
        {
            SourceFileId = file.SourceFileId;
            TeachOrder = file.TeachOrder;
            Path = file.RelativePath;
            Role = FileClassifier.DescribeRole(file.Role);
            Layer = FileClassifier.DescribeLayer(file.Layer);
            Lines = file.LineCount;
            IsGenerated = file.IsIdeGenerated;
            Generated = file.IsIdeGenerated ? "○" : string.Empty;
        }

        public int SourceFileId { get; }
        public int TeachOrder { get; }
        public string Path { get; }
        public string Role { get; }
        public string Layer { get; }
        public int Lines { get; }
        public bool IsGenerated { get; }
        public string Generated { get; }
    }
}
