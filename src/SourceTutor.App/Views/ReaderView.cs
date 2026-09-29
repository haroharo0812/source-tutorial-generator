using System.Windows.Forms;
using SourceTutor.App.Controls;
using SourceTutor.Core.Export;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Views;

/// <summary>
/// ⑤手順書を読む。
/// 左に章と手順、右に 1 手順の内容（ねらい・操作・コード・解説・確認・つまずき）を出す。
/// </summary>
internal sealed class ReaderView : ViewBase
{
    private readonly ComboBox _tutorials = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 520,
        Font = UiTheme.BaseFont,
    };

    private readonly TextBox _search = new() { Width = 220, Font = UiTheme.BaseFont };
    private readonly TreeView _tree = new()
    {
        Dock = DockStyle.Fill,
        Font = UiTheme.BaseFont,
        HideSelection = false,
        BorderStyle = BorderStyle.FixedSingle,
        ShowLines = true,
    };

    private readonly Label _stepTitle = new()
    {
        Dock = DockStyle.Top,
        Font = UiTheme.HeadingFont,
        ForeColor = UiTheme.Accent,
        AutoSize = false,
        Height = 30,
    };

    private readonly Label _generatedBadge = new()
    {
        Dock = DockStyle.Top,
        AutoSize = false,
        Height = 24,
        Font = UiTheme.BoldFont,
        BackColor = UiTheme.GeneratedBack,
        ForeColor = UiTheme.GeneratedFore,
        TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
        Visible = false,
        Padding = new Padding(6, 0, 0, 0),
    };

    private readonly TextBox _goal = UiTheme.ReadOnlyBox(multiline: true);
    private readonly TextBox _body = UiTheme.ReadOnlyBox(multiline: true);
    private readonly ListBox _operations = new() { Font = UiTheme.BaseFont, BorderStyle = BorderStyle.FixedSingle };
    private readonly CodeViewer _code = new();
    private readonly TextBox _explanation = UiTheme.ReadOnlyBox(multiline: true);
    private readonly ListBox _checks = new() { Font = UiTheme.BaseFont, BorderStyle = BorderStyle.FixedSingle };
    private readonly ListBox _pitfalls = new() { Font = UiTheme.BaseFont, BorderStyle = BorderStyle.FixedSingle };
    private readonly Button _previous = UiTheme.SecondaryButton("← 前の手順", 110);
    private readonly Button _next = UiTheme.SecondaryButton("次の手順 →", 110);
    private readonly Label _position = new() { AutoSize = true, Font = UiTheme.BaseFont, ForeColor = UiTheme.Muted, Margin = new Padding(10, 8, 0, 0) };
    private readonly Button _toExport = UiTheme.PrimaryButton("⑥ 書き出し（ファイルを作る）へ進む", 260);
    private readonly Button _toGenerate = UiTheme.SecondaryButton("④ 手順書を作る へ戻る", 190);

    private TutorialDocument? _document;

    /// <summary>操作欄の枠。見出しは手順ごとに変わる（Visual Studio / ターミナル）。</summary>
    private GroupBox? _operationsGroup;

    public ReaderView(AppServices services, AppState state) : base(services, state)
    {
        Controls.Add(BuildLayout());
        Controls.Add(UiTheme.NextStepBar(
            "読み終わったら、配れるファイル（Markdown / HTML）にします。",
            _toExport, _toGenerate));
        _toExport.Click += (_, _) => GoTo(AppTab.Export);
        _toGenerate.Click += (_, _) => GoTo(AppTab.Generate);

        _tutorials.SelectedIndexChanged += (_, _) => LoadTutorial();
        _tree.AfterSelect += (_, e) => ShowStep(e.Node?.Tag as TutorialStep);
        _search.TextChanged += (_, _) => BuildTree();
        _previous.Click += (_, _) => MoveStep(-1);
        _next.Click += (_, _) => MoveStep(1);
        State.TutorialsChanged += (_, _) => LoadTutorialList();
    }

    public override void OnActivated()
    {
        LoadTutorialList();
        if (_document is null)
        {
            LoadTutorial();
        }
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(UiTheme.Heading("⑤ 手順書を読む"), 0, 0);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 0, 0, 8),
        };
        toolbar.Controls.Add(UiTheme.FieldLabel("手順書"));
        toolbar.Controls.Add(_tutorials);
        toolbar.Controls.Add(UiTheme.FieldLabel("検索"));
        toolbar.Controls.Add(_search);
        toolbar.Controls.Add(_previous);
        toolbar.Controls.Add(_next);
        toolbar.Controls.Add(_position);
        root.Controls.Add(toolbar, 0, 1);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
        var treeGroup = UiTheme.Group("章と手順");
        treeGroup.Dock = DockStyle.Fill;
        treeGroup.Controls.Add(_tree);
        split.Panel1.Controls.Add(treeGroup);
        split.Panel2.Controls.Add(BuildDetailPanel());
        UiTheme.ApplySplitRatio(split, 0.34);

        root.Controls.Add(split, 0, 2);
        return root;
    }

    private Control BuildDetailPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8, 0, 4, 0) };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };

        GroupBox AddSection(string caption, Control control, int height)
        {
            var group = UiTheme.Group(caption);
            group.Dock = DockStyle.Top;
            group.Height = height;
            control.Dock = DockStyle.Fill;
            group.Controls.Add(control);
            group.Margin = new Padding(0, 0, 0, 8);
            layout.Controls.Add(group);
            return group;
        }

        layout.Controls.Add(_stepTitle);
        layout.Controls.Add(_generatedBadge);
        AddSection("ねらい", _goal, 80);
        AddSection("説明", _body, 200);
        _operationsGroup = AddSection("Visual Studio での操作（上から順に）", _operations, 220);
        AddSection("入力するコード", _code, 340);
        AddSection("コードの解説", _explanation, 300);
        AddSection("確認", _checks, 120);
        AddSection("つまずきやすい点", _pitfalls, 140);

        _goal.Font = UiTheme.BaseFont;
        _body.Font = UiTheme.BaseFont;
        _explanation.Font = UiTheme.BaseFont;
        _operations.DrawMode = DrawMode.Normal;

        panel.Controls.Add(layout);
        return panel;
    }

    private void LoadTutorialList()
    {
        try
        {
            var selected = (_tutorials.SelectedItem as TutorialItem)?.TutorialId ?? State.TutorialId;
            _tutorials.Items.Clear();
            foreach (var tutorial in Services.TutorialGeneration.List())
            {
                _tutorials.Items.Add(new TutorialItem(tutorial));
            }

            if (_tutorials.Items.Count == 0)
            {
                _document = null;
                _tree.Nodes.Clear();
                return;
            }

            var index = 0;
            for (var i = 0; i < _tutorials.Items.Count; i++)
            {
                if (_tutorials.Items[i] is TutorialItem item && item.TutorialId == selected)
                {
                    index = i;
                    break;
                }
            }

            _tutorials.SelectedIndex = index;
        }
        catch (Exception ex)
        {
            SetStatus("手順書一覧を読めませんでした: " + ex.Message);
        }
    }

    private void LoadTutorial()
    {
        if (_tutorials.SelectedItem is not TutorialItem item)
        {
            return;
        }

        try
        {
            _document = Services.TutorialGeneration.Load(item.TutorialId);
            State.TutorialId = item.TutorialId;
            BuildTree();
            SetStatus(_document is null
                ? "手順書が見つかりません。"
                : $"{_document.Title}（{_document.ChapterCount} 章 / {_document.StepCount} 手順）");
        }
        catch (Exception ex)
        {
            ShowError("手順書の読み込みに失敗しました", ex);
        }
    }

    private void BuildTree()
    {
        _tree.BeginUpdate();
        _tree.Nodes.Clear();

        if (_document is not null)
        {
            var keyword = _search.Text.Trim();
            foreach (var (chapterNo, title, _) in _document.Chapters)
            {
                var steps = _document.Steps
                    .Where(s => s.ChapterNo == chapterNo)
                    .Where(s => keyword.Length == 0 || Matches(s, keyword))
                    .ToList();
                if (steps.Count == 0)
                {
                    continue;
                }

                var chapterNode = new TreeNode(title) { NodeFont = UiTheme.BoldFont };
                foreach (var step in steps)
                {
                    var label = step.IsIdeGenerated
                        ? $"{step.StepLabel} {step.Title}"
                        : $"{step.StepLabel} {step.Title}";
                    var node = new TreeNode(label) { Tag = step };
                    if (step.IsIdeGenerated)
                    {
                        node.ForeColor = UiTheme.GeneratedFore;
                    }

                    chapterNode.Nodes.Add(node);
                }

                _tree.Nodes.Add(chapterNode);
            }

            _tree.ExpandAll();
            if (_tree.Nodes.Count > 0 && _tree.Nodes[0].Nodes.Count > 0)
            {
                _tree.SelectedNode = _tree.Nodes[0].Nodes[0];

                // ExpandAll の直後は末尾までスクロールしているので、先頭へ戻す
                _tree.Nodes[0].EnsureVisible();
            }
        }

        _tree.EndUpdate();
    }

    private static bool Matches(TutorialStep step, string keyword) =>
        step.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || (step.Goal ?? string.Empty).Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || (step.Body ?? string.Empty).Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || (step.CodeBlock ?? string.Empty).Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || (step.Explanation ?? string.Empty).Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || (step.TargetPath ?? string.Empty).Contains(keyword, StringComparison.OrdinalIgnoreCase);

    private void ShowStep(TutorialStep? step)
    {
        if (step is null)
        {
            return;
        }

        _stepTitle.Text = $"{step.StepLabel}　{step.Title}";
        _generatedBadge.Visible = step.IsIdeGenerated;
        _generatedBadge.Text = step.IsIdeGenerated
            ? "このファイルは Visual Studio / ビルドが自動生成します。手順として作る必要はありません。"
            : string.Empty;

        _goal.Text = step.Goal ?? string.Empty;
        _body.Text = step.Body ?? string.Empty;

        _operations.BeginUpdate();
        _operations.Items.Clear();
        if (_operationsGroup is not null)
        {
            _operationsGroup.Text = step.OperationsTitle + "（上から順に）";
        }

        var number = 0;
        foreach (var operation in step.IdeOperations)
        {
            if (operation.StartsWith('―') || operation.StartsWith('※') || operation.StartsWith('　'))
            {
                _operations.Items.Add("　　" + operation);
                continue;
            }

            _operations.Items.Add($"{++number,2}. {operation}");
        }

        _operations.EndUpdate();

        _code.Source = step.CodeBlock ?? string.Empty;
        _code.Info = string.IsNullOrEmpty(step.CodeBlock)
            ? "（この手順に入力するコードはありません）"
            : $"{step.TargetPath}　（{HtmlExporter.DescribeKind(step.Kind)}）";
        _explanation.Text = step.Explanation ?? string.Empty;

        _checks.Items.Clear();
        foreach (var check in step.CheckPoints)
        {
            _checks.Items.Add("□ " + check);
        }

        _pitfalls.Items.Clear();
        foreach (var pitfall in step.Pitfalls)
        {
            _pitfalls.Items.Add("！ " + pitfall);
        }

        _position.Text = _document is null ? string.Empty : $"{step.StepNo} / {_document.StepCount}";
    }

    private void MoveStep(int delta)
    {
        if (_document is null || _tree.SelectedNode?.Tag is not TutorialStep current)
        {
            return;
        }

        var target = current.StepNo + delta;
        foreach (TreeNode chapter in _tree.Nodes)
        {
            foreach (TreeNode node in chapter.Nodes)
            {
                if (node.Tag is TutorialStep step && step.StepNo == target)
                {
                    _tree.SelectedNode = node;
                    node.EnsureVisible();
                    return;
                }
            }
        }
    }

    private sealed class TutorialItem
    {
        public TutorialItem(TutorialDocument document)
        {
            TutorialId = document.TutorialId;
            Display = $"[{document.TutorialId}] {document.Title}　（{document.GeneratedAt:yyyy-MM-dd HH:mm}）";
        }

        public int TutorialId { get; }
        public string Display { get; }

        public override string ToString() => Display;
    }
}
