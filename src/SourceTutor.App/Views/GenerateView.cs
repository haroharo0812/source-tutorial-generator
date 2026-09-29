using System.Windows.Forms;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Views;

/// <summary>
/// ④手順書を作る。
/// 登録済みのソースから「ゼロから同じものを作る手順」を生成し、データベースへ保存する。
/// </summary>
internal sealed class GenerateView : ViewBase
{
    private readonly ComboBox _projects = ProjectSelector();
    private readonly TextBox _title = new() { Width = 460, Font = UiTheme.BaseFont };
    private readonly ComboBox _depth = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly CheckBox _environment = new() { Text = "開発環境の用意（Visual Studio / SDK / SQL Server）を含める", AutoSize = true, Checked = true };
    private readonly CheckBox _database = new() { Text = "データベース構築（.sql の実行）を含める", AutoSize = true, Checked = true };
    private readonly CheckBox _generated = new() { Text = "IDE / ビルドが自動生成するファイルの説明を含める", AutoSize = true, Checked = true };
    private readonly CheckBox _tests = new() { Text = "単体テストの手順を含める", AutoSize = true, Checked = true };
    private readonly CheckBox _glossary = new() { Text = "用語集を付ける", AutoSize = true, Checked = true };
    private readonly CheckBox _lineExplanations = new() { Text = "コードの行ごとの読み進め方を付ける", AutoSize = true, Checked = true };
    private readonly CheckBox _documents = new() { Text = "ドキュメント（.md / .txt）も手順に含める", AutoSize = true };
    private readonly NumericUpDown _maxCodeLines = new() { Minimum = 50, Maximum = 5000, Value = 600, Width = 90, Increment = 50 };
    private readonly Button _generate = UiTheme.PrimaryButton("手順書を生成する", 180);
    private readonly Button _toReader = UiTheme.PrimaryButton("⑤ 手順書を読む へ進む", 200);
    private readonly Button _toExport = UiTheme.PrimaryButton("⑥ 書き出し（ファイルを作る）へ進む", 260);
    private Panel? _nextBar;

    /// <summary>直前に自動で入れたタイトル。利用者が書き換えたかどうかの判定に使う。</summary>
    private string _autoTitle = string.Empty;
    private readonly TextBox _log = UiTheme.ReadOnlyBox(multiline: true);
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Bottom, Height = 6, Style = ProgressBarStyle.Marquee, Visible = false };

    public GenerateView(AppServices services, AppState state) : base(services, state)
    {
        _depth.Items.AddRange(new object[]
        {
            "ゼロベースの初心者向け（操作・用語・コードの読み方まで書く）",
            "一度作ったことがある人向け（操作は要点のみ）",
            "骨格のみ（章と手順の一覧）",
        });
        _depth.SelectedIndex = 0;

        var options = Services.BuildTutorialOptions();
        _generated.Checked = options.IncludeIdeGeneratedChapter;
        _glossary.Checked = options.IncludeGlossary;
        _maxCodeLines.Value = Math.Clamp(options.MaxCodeLines, (int)_maxCodeLines.Minimum, (int)_maxCodeLines.Maximum);

        Controls.Add(BuildLayout());
        _nextBar = UiTheme.NextStepBar(
            "まず［手順書を生成する］を押します。",
            _toReader, _toExport);
        Controls.Add(_nextBar);

        _generate.Click += (_, _) => Generate();
        _toReader.Click += (_, _) => GoTo(AppTab.Reader);
        _toExport.Click += (_, _) => GoTo(AppTab.Export);
        _projects.SelectedIndexChanged += (_, _) => SuggestTitle();
        State.ProjectsChanged += (_, _) => LoadProjects(_projects);
        UpdateNextStep();
    }

    public override void OnActivated()
    {
        LoadProjects(_projects);
        SuggestTitle();
        UpdateNextStep();
    }

    /// <summary>① や一括登録から移ってきたときは、次に押すボタンへフォーカスを当てる。</summary>
    public override void OnNavigatedTo()
    {
        _generate.Focus();
        SetStatus("［手順書を生成する］を押すと、章立てされた手順書ができます。");
    }

    /// <summary>手順書がまだ無いときは ⑤ / ⑥ へのボタンを押せないようにする。</summary>
    private void UpdateNextStep()
    {
        var hasTutorial = State.TutorialId is not null;
        _toReader.Enabled = hasTutorial;
        _toExport.Enabled = hasTutorial;

        if (_nextBar is not null)
        {
            UiTheme.SetGuidance(_nextBar, hasTutorial
                ? "手順書ができました。読んで確認するか、ファイルに書き出します。"
                : "まず［手順書を生成する］を押します。");
        }
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(UiTheme.Heading("④ 手順書を作る"), 0, 0);

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.Controls.Add(UiTheme.FieldLabel("プロジェクト"), 0, 0);
        top.Controls.Add(_projects, 1, 0);
        top.Controls.Add(UiTheme.FieldLabel("タイトル"), 0, 1);
        top.Controls.Add(_title, 1, 1);
        top.Controls.Add(UiTheme.Caption("空欄なら自動で付けます"), 2, 1);
        top.Controls.Add(UiTheme.FieldLabel("解説の細かさ"), 0, 2);
        top.Controls.Add(_depth, 1, 2);
        root.Controls.Add(top, 0, 1);

        var optionsPanel = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Dock = DockStyle.Top,
        };
        optionsPanel.Controls.Add(_environment, 0, 0);
        optionsPanel.Controls.Add(_database, 1, 0);
        optionsPanel.Controls.Add(_generated, 0, 1);
        optionsPanel.Controls.Add(_tests, 1, 1);
        optionsPanel.Controls.Add(_glossary, 0, 2);
        optionsPanel.Controls.Add(_lineExplanations, 1, 2);
        optionsPanel.Controls.Add(_documents, 0, 3);

        var lineRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        lineRow.Controls.Add(UiTheme.FieldLabel("1 手順に載せるコードの上限行数"));
        lineRow.Controls.Add(_maxCodeLines);
        lineRow.Controls.Add(UiTheme.Caption("これを超えるファイルには「一度に貼る」注意を付けます"));
        optionsPanel.Controls.Add(lineRow, 1, 3);

        var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        buttons.Controls.Add(_generate);
        optionsPanel.Controls.Add(buttons, 0, 4);
        optionsPanel.SetColumnSpan(buttons, 2);

        var group = UiTheme.Group("生成する内容");
        group.Dock = DockStyle.Top;
        group.AutoSize = true;
        group.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        group.Controls.Add(optionsPanel);
        root.Controls.Add(group, 0, 2);

        var logGroup = UiTheme.Group("生成結果");
        logGroup.Dock = DockStyle.Fill;
        _log.Dock = DockStyle.Fill;
        _log.Font = UiTheme.CodeFont;
        logGroup.Controls.Add(_log);
        logGroup.Controls.Add(_progress);
        root.Controls.Add(logGroup, 0, 3);

        return root;
    }

    /// <summary>
    /// プロジェクトに合わせてタイトルを入れる。
    /// 自動で入れた文字列のままなら差し替える（そうしないと、別のプロジェクトの名前が付いた手順書ができてしまう）。
    /// 利用者が自分で書き換えた場合はそのまま残す。
    /// </summary>
    private void SuggestTitle()
    {
        if (_projects.SelectedItem is not ProjectItem item)
        {
            return;
        }

        var suggestion = $"{item.Project.ProjectName} を作る手順書（ゼロから作る）";
        if (string.IsNullOrWhiteSpace(_title.Text) || _title.Text == _autoTitle)
        {
            _title.Text = suggestion;
        }

        _autoTitle = suggestion;
    }

    private TutorialOptions BuildOptions() => new()
    {
        Title = string.IsNullOrWhiteSpace(_title.Text) ? null : _title.Text.Trim(),
        Depth = _depth.SelectedIndex switch
        {
            1 => TeachingDepth.Standard,
            2 => TeachingDepth.Outline,
            _ => TeachingDepth.Beginner,
        },
        IncludeEnvironmentChapter = _environment.Checked,
        IncludeDatabaseChapter = _database.Checked,
        IncludeIdeGeneratedChapter = _generated.Checked,
        IncludeTests = _tests.Checked,
        IncludeGlossary = _glossary.Checked,
        IncludeLineExplanations = _lineExplanations.Checked,
        IncludeDocuments = _documents.Checked,
        MaxCodeLines = (int)_maxCodeLines.Value,
    };

    private void Generate()
    {
        if (_projects.SelectedItem is not ProjectItem item)
        {
            var answer = MessageBox.Show(this,
                "手順書を作れるプロジェクトがありません。" + Environment.NewLine
                + "先に「① ソース登録」でソースコードを登録してください。" + Environment.NewLine + Environment.NewLine
                + "いま「① ソース登録」へ移動しますか？",
                "手順書の生成", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer == DialogResult.Yes)
            {
                GoTo(AppTab.Register);
            }

            return;
        }

        _generate.Enabled = false;
        _progress.Visible = true;
        UseWaitCursor = true;
        var lines = new List<string>();

        try
        {
            var progress = new Progress<string>(message =>
            {
                lines.Add($"{DateTime.Now:HH:mm:ss}  {message}");
                _log.Text = string.Join(Environment.NewLine, lines);
                _log.SelectionStart = _log.TextLength;
                _log.ScrollToCaret();
                SetStatus(message);
            });

            var (document, tutorialId) =
                Services.TutorialGeneration.GenerateAndSave(item.ProjectId, BuildOptions(), progress);

            State.TutorialId = tutorialId;
            State.NotifyTutorialsChanged();

            lines.Add(string.Empty);
            lines.Add($"手順書 ID   : {tutorialId}");
            lines.Add($"タイトル    : {document.Title}");
            lines.Add($"章 / 手順   : {document.ChapterCount} 章 / {document.StepCount} 手順");
            lines.Add($"用語        : {document.Terms.Count} 語");
            lines.Add(string.Empty);
            lines.Add("■ 章の一覧");
            foreach (var (_, title, stepCount) in document.Chapters)
            {
                lines.Add($"  {title}　（{stepCount} 手順）");
            }

            lines.Add(string.Empty);
            lines.Add("この下の［⑤ 手順書を読む へ進む］で内容を確認できます。");
            lines.Add("［⑥ 書き出し（ファイルを作る）へ進む］で Markdown / HTML / テキストのファイルになります。");
            _log.Text = string.Join(Environment.NewLine, lines);
            SetStatus($"手順書を生成しました（ID {tutorialId} / {document.StepCount} 手順）");
            UpdateNextStep();
            _toExport.Focus();
        }
        catch (Exception ex)
        {
            ShowError("手順書の生成に失敗しました", ex);
        }
        finally
        {
            _generate.Enabled = true;
            _progress.Visible = false;
            UseWaitCursor = false;
        }
    }
}
