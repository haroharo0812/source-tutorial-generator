using System.ComponentModel;
using System.Windows.Forms;
using SourceTutor.App.Forms;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Views;

/// <summary>
/// ①ソース登録。
/// フォルダーを選んで読み込み、内容を確認したうえでデータベースへ登録する。
/// </summary>
internal sealed class RegisterView : ViewBase
{
    private readonly TextBox _folder = new() { Width = 520, Font = UiTheme.BaseFont };
    private readonly TextBox _projectName = new() { Width = 260, Font = UiTheme.BaseFont };
    private readonly TextBox _note = new() { Width = 520, Font = UiTheme.BaseFont };
    private readonly TextBox _extensions = new() { Width = 520, Font = UiTheme.BaseFont };
    private readonly TextBox _excludes = new() { Width = 520, Font = UiTheme.BaseFont };
    private readonly NumericUpDown _maxKb = new() { Minimum = 16, Maximum = 8192, Value = 512, Width = 90 };
    private readonly CheckBox _includeBuildOutput = new() { Text = "obj / bin も読み込む（自動生成物を確認したいとき）", AutoSize = true };
    private readonly Button _scanButton = UiTheme.SecondaryButton("読み込んで解析", 150);
    private readonly Button _registerButton = UiTheme.PrimaryButton("データベースへ登録", 170);
    private readonly Button _bulkButton = UiTheme.SecondaryButton("一括登録…", 120);
    private readonly Button _cancelButton = UiTheme.SecondaryButton("中止", 80);
    private readonly Button _deleteButton = UiTheme.SecondaryButton("選択を削除", 110);
    private readonly Button _resetButton = UiTheme.SecondaryButton("すべて消して初期状態に戻す…", 210);
    private readonly Button _toGenerateButton = UiTheme.PrimaryButton("選んだプロジェクトの手順書を作る（④へ）", 290);
    private Panel? _nextBar;
    private readonly ProgressBar _progress = new()
    {
        Width = 460,
        Height = 18,
        Style = ProgressBarStyle.Marquee,
        Visible = false,
        MarqueeAnimationSpeed = 30,
    };

    private CancellationTokenSource? _cancellation;
    private bool _running;
    private readonly Label _summary = new() { AutoSize = true, Font = UiTheme.SubHeadingFont, ForeColor = UiTheme.Accent };
    private readonly DataGridView _scanGrid = UiTheme.Grid();
    private readonly DataGridView _projectGrid = UiTheme.Grid();
    private readonly BindingList<ScanRow> _scanRows = new();
    private readonly BindingList<ProjectRow> _projectRows = new();

    private AnalysisResult? _analysis;

    public RegisterView(AppServices services, AppState state) : base(services, state)
    {
        var options = Services.BuildScanOptions();
        _extensions.Text = string.Join(";", options.IncludeExtensions);
        _excludes.Text = string.Join(";", options.ExcludeDirectories);
        _maxKb.Value = Math.Clamp(options.MaxFileKilobytes, (int)_maxKb.Minimum, (int)_maxKb.Maximum);

        BuildScanGrid();
        BuildProjectGrid();

        _scanButton.Click += async (_, _) => await ScanAsync();
        _registerButton.Click += async (_, _) => await RegisterAsync();
        _bulkButton.Click += (_, _) => OpenBulkRegister();
        _cancelButton.Click += (_, _) => _cancellation?.Cancel();
        _deleteButton.Click += (_, _) => DeleteSelected();
        _resetButton.Click += (_, _) => ResetDatabase();
        _toGenerateButton.Click += (_, _) => GoToGenerate();
        _registerButton.Enabled = false;
        _cancelButton.Enabled = false;
        _toGenerateButton.Enabled = false;

        Controls.Add(BuildLayout());
        _nextBar = UiTheme.NextStepBar(
            "下の「登録済みプロジェクト」で行を選び、このボタンを押します。",
            _toGenerateButton);
        Controls.Add(_nextBar);
        State.ProjectsChanged += (_, _) => LoadProjectList();
    }

    public override void OnActivated() => LoadProjectList();

    public override void OnNavigatedTo() => _scanButton.Focus();

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        root.Controls.Add(UiTheme.Heading("① ソースコードを読み込んで登録する"), 0, 0);
        root.Controls.Add(BuildInputPanel(), 0, 1);
        root.Controls.Add(BuildScanPanel(), 0, 2);
        root.Controls.Add(BuildProjectPanel(), 0, 3);
        return root;
    }

    private Control BuildInputPanel()
    {
        var browse = UiTheme.SecondaryButton("参照…", 80);
        browse.Click += (_, _) => Browse();

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var row = 0;
        void Add(string label, Control control, Control? extra = null)
        {
            grid.Controls.Add(UiTheme.FieldLabel(label), 0, row);
            grid.Controls.Add(control, 1, row);
            if (extra is not null)
            {
                grid.Controls.Add(extra, 2, row);
            }

            row++;
        }

        Add("対象フォルダー", _folder, browse);
        Add("プロジェクト名", _projectName, UiTheme.Caption("空ならフォルダー名を使います"));
        Add("備考", _note);
        Add("読み込む拡張子", _extensions, UiTheme.Caption("; 区切り"));
        Add("除外フォルダー", _excludes, UiTheme.Caption("; 区切り"));
        Add("本文を保存する上限", _maxKb, UiTheme.Caption("KB。これより大きいファイルは一覧だけ残します"));

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 6, 0, 0),
        };
        buttons.Controls.Add(_scanButton);
        buttons.Controls.Add(_registerButton);
        buttons.Controls.Add(_bulkButton);
        buttons.Controls.Add(_cancelButton);
        _progress.Margin = new Padding(4, 8, 0, 0);
        buttons.Controls.Add(_progress);
        buttons.Controls.Add(_summary);
        _summary.Margin = new Padding(12, 8, 0, 0);

        grid.Controls.Add(_includeBuildOutput, 1, row);
        row++;
        grid.Controls.Add(buttons, 1, row);
        grid.SetColumnSpan(buttons, 2);

        var group = UiTheme.Group("読み込み条件");
        group.Dock = DockStyle.Top;
        group.AutoSize = true;
        group.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        group.Controls.Add(grid);
        return group;
    }

    private Control BuildScanPanel()
    {
        var group = UiTheme.Group("読み込んだファイル（登録前の確認）");
        group.Dock = DockStyle.Fill;
        group.Controls.Add(_scanGrid);
        return group;
    }

    private Control BuildProjectPanel()
    {
        var group = UiTheme.Group("登録済みプロジェクト");
        group.Dock = DockStyle.Fill;

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        toolbar.Controls.Add(_deleteButton);
        toolbar.Controls.Add(UiTheme.Caption("削除すると、そのプロジェクトの手順書もまとめて消えます。"));
        toolbar.Controls.Add(_resetButton);
        toolbar.Controls.Add(UiTheme.Caption("登録と手順書をすべて消して、入れ直せる状態にします。"));

        group.Controls.Add(_projectGrid);
        group.Controls.Add(toolbar);
        return group;
    }

    private void BuildScanGrid()
    {
        UiTheme.AddColumn(_scanGrid, "順", nameof(ScanRow.TeachOrder), 40, rightAligned: true);
        UiTheme.AddColumn(_scanGrid, "相対パス", nameof(ScanRow.Path), 320, 40);
        UiTheme.AddColumn(_scanGrid, "役割", nameof(ScanRow.Role), 130);
        UiTheme.AddColumn(_scanGrid, "層", nameof(ScanRow.Layer), 130);
        UiTheme.AddColumn(_scanGrid, "自動生成", nameof(ScanRow.Generated), 70);
        UiTheme.AddColumn(_scanGrid, "行数", nameof(ScanRow.Lines), 60, rightAligned: true);
        UiTheme.AddColumn(_scanGrid, "要約", nameof(ScanRow.Summary), 300, 60);
        _scanGrid.DataSource = _scanRows;
        _scanGrid.RowPrePaint += (_, e) =>
        {
            if (_scanGrid.Rows[e.RowIndex].DataBoundItem is ScanRow { IsGenerated: true })
            {
                _scanGrid.Rows[e.RowIndex].DefaultCellStyle.BackColor = UiTheme.GeneratedBack;
                _scanGrid.Rows[e.RowIndex].DefaultCellStyle.ForeColor = UiTheme.GeneratedFore;
            }
        };
    }

    private void BuildProjectGrid()
    {
        UiTheme.AddColumn(_projectGrid, "ID", nameof(ProjectRow.ProjectId), 50, rightAligned: true);
        UiTheme.AddColumn(_projectGrid, "名前", nameof(ProjectRow.Name), 180, 25);
        UiTheme.AddColumn(_projectGrid, "種別", nameof(ProjectRow.Kind), 220, 25);
        UiTheme.AddColumn(_projectGrid, "ファイル", nameof(ProjectRow.Files), 70, rightAligned: true);
        UiTheme.AddColumn(_projectGrid, "行数", nameof(ProjectRow.Lines), 80, rightAligned: true);
        UiTheme.AddColumn(_projectGrid, "登録日時", nameof(ProjectRow.ScannedAt), 130);
        UiTheme.AddColumn(_projectGrid, "ルートパス", nameof(ProjectRow.RootPath), 260, 50);
        _projectGrid.DataSource = _projectRows;
        _projectGrid.SelectionChanged += (_, _) =>
        {
            if (_projectGrid.CurrentRow?.DataBoundItem is ProjectRow row)
            {
                State.ProjectId = row.ProjectId;
                UpdateNextStep(row);
            }
            else
            {
                UpdateNextStep(null);
            }
        };
    }

    private void Browse()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "解説したいプログラムのソースコードが入っているフォルダーを選んでください。",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
        };

        if (!string.IsNullOrWhiteSpace(_folder.Text) && Directory.Exists(_folder.Text))
        {
            dialog.SelectedPath = _folder.Text;
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _folder.Text = dialog.SelectedPath;
            if (string.IsNullOrWhiteSpace(_projectName.Text))
            {
                _projectName.Text = new DirectoryInfo(dialog.SelectedPath).Name;
            }
        }
    }

    private ScanOptions BuildOptions()
    {
        var options = new ScanOptions
        {
            MaxFileKilobytes = (int)_maxKb.Value,
            IncludeBuildOutput = _includeBuildOutput.Checked,
        };
        options.IncludeExtensions.Clear();
        options.IncludeExtensions.AddRange(Split(_extensions.Text));
        options.ExcludeDirectories.Clear();
        options.ExcludeDirectories.AddRange(Split(_excludes.Text));
        return options;
    }

    private static IEnumerable<string> Split(string text) =>
        text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private async Task ScanAsync()
    {
        if (_running)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_folder.Text))
        {
            MessageBox.Show(this, "対象フォルダーを選んでください。", "ソース登録", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var folder = _folder.Text;
        var name = string.IsNullOrWhiteSpace(_projectName.Text) ? null : _projectName.Text;
        var options = BuildOptions();
        _cancellation = new CancellationTokenSource();
        SetRunning(true);
        SetStatus("読み込み中…");

        try
        {
            // 読み込みと解析はファイル数に比例して時間がかかるので、画面が固まらないよう別スレッドで動かす
            var reported = 0;
            var progress = new Progress<string>(path =>
            {
                reported++;
                if (reported % 20 == 0)
                {
                    SetStatus($"読み込み中… {reported} ファイル目（{path}）");
                }
            });

            var token = _cancellation.Token;
            _analysis = await Task.Run(
                () => Services.Registration.ScanAndAnalyze(folder, options, name, progress, token), token);

            _scanRows.Clear();
            foreach (var file in _analysis.TeachOrderedFiles)
            {
                _scanRows.Add(new ScanRow(file));
            }

            _summary.Text = $"{_analysis.Files.Count} ファイル / {_analysis.Files.Sum(f => f.LineCount):N0} 行 / "
                            + $"自動生成 {_analysis.IdeGeneratedFiles.Count()} 件 / 種別: {_analysis.DetectedKind}";
            SetStatus($"読み込み完了: {_analysis.Files.Count} ファイル");

            if (_analysis.Files.Count == 0)
            {
                MessageBox.Show(this, "対象になるファイルが見つかりませんでした。拡張子の指定を確認してください。",
                    "ソース登録", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (OperationCanceledException)
        {
            _analysis = null;
            SetStatus("読み込みを中止しました。");
        }
        catch (Exception ex)
        {
            _analysis = null;
            ShowError("読み込みに失敗しました", ex);
        }
        finally
        {
            SetRunning(false);
        }
    }

    private async Task RegisterAsync()
    {
        if (_running || _analysis is null)
        {
            return;
        }

        var analysis = _analysis;
        var name = string.IsNullOrWhiteSpace(_projectName.Text) ? analysis.ProjectName : _projectName.Text;
        var note = string.IsNullOrWhiteSpace(_note.Text) ? null : _note.Text;
        SetRunning(true);
        SetStatus($"登録中… {analysis.Files.Count} ファイルをデータベースへ書き込んでいます。");

        try
        {
            // 本文をまとめて書き込むので数十秒かかることがある。こちらも別スレッドで動かす
            var projectId = await Task.Run(() => Services.Projects.Save(analysis, name, note));

            State.ProjectId = projectId;
            State.NotifyProjectsChanged();
            SetStatus($"登録しました（ID {projectId}）");
            _analysis = null;
            SelectProject(projectId);

            // 登録しただけでは手順書はできない。ここで次の操作をそのまま選べるようにする
            var answer = MessageBox.Show(this,
                $"登録しました。プロジェクト ID は {projectId} です。" + Environment.NewLine + Environment.NewLine
                + "続けて「④ 手順書を作る」へ進みますか？" + Environment.NewLine
                + "（[いいえ] を選んでも、下の［選んだプロジェクトの手順書を作る（④へ）］から後で進めます）",
                "ソース登録", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer == DialogResult.Yes)
            {
                GoTo(AppTab.Generate);
            }
        }
        catch (Exception ex)
        {
            ShowError("登録に失敗しました", ex);
        }
        finally
        {
            SetRunning(false);
        }
    }

    /// <summary>一括登録の画面を開く。</summary>
    private void OpenBulkRegister()
    {
        using var dialog = new BulkRegisterForm(Services, _folder.Text, standalone: false);
        dialog.ShowDialog(this);

        if (dialog.RegisteredAny)
        {
            State.NotifyProjectsChanged();
            SetStatus("一括登録が終わりました。登録済みプロジェクトの一覧を更新しました。");
        }

        if (!dialog.ProceedToGenerate)
        {
            return;
        }

        // 一括登録の画面で［④ 手順書を作る へ進む］を押されたので、そのまま ④ へ送る
        if (dialog.TargetProjectId is int projectId)
        {
            SelectProject(projectId);
        }

        GoTo(AppTab.Generate);
    }

    /// <summary>一覧で選んでいるプロジェクトを持って「④ 手順書を作る」へ移る。</summary>
    private void GoToGenerate()
    {
        if (_projectGrid.CurrentRow?.DataBoundItem is not ProjectRow row)
        {
            MessageBox.Show(this,
                "「登録済みプロジェクト」の一覧から、手順書を作るプロジェクトの行を選んでください。",
                "手順書を作る", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        State.ProjectId = row.ProjectId;
        GoTo(AppTab.Generate);
    }

    /// <summary>一覧の中から指定 ID の行を選ぶ。</summary>
    private void SelectProject(int projectId)
    {
        State.ProjectId = projectId;
        foreach (DataGridViewRow gridRow in _projectGrid.Rows)
        {
            if (gridRow.DataBoundItem is ProjectRow row && row.ProjectId == projectId)
            {
                gridRow.Selected = true;
                _projectGrid.CurrentCell = gridRow.Cells[0];
                return;
            }
        }
    }

    /// <summary>「次にやること」の帯を、いまの選択に合わせて書き換える。</summary>
    private void UpdateNextStep(ProjectRow? row)
    {
        _toGenerateButton.Enabled = row is not null && !_running;
        if (_nextBar is null)
        {
            return;
        }

        UiTheme.SetGuidance(_nextBar, row is null
            ? "下の「登録済みプロジェクト」で行を選び、このボタンを押します。"
            : $"［{row.ProjectId}］{row.Name} の手順書を作ります。");
    }

    /// <summary>処理中は操作を止め、動いていることが分かるようにする。</summary>
    private void SetRunning(bool running)
    {
        _running = running;
        _scanButton.Enabled = !running;
        _bulkButton.Enabled = !running;
        _deleteButton.Enabled = !running;
        _resetButton.Enabled = !running;
        _folder.Enabled = !running;
        _projectName.Enabled = !running;
        _extensions.Enabled = !running;
        _excludes.Enabled = !running;
        _maxKb.Enabled = !running;
        _includeBuildOutput.Enabled = !running;
        _cancelButton.Enabled = running;
        _progress.Visible = running;
        _registerButton.Enabled = !running && _analysis is { Files.Count: > 0 };
        _toGenerateButton.Enabled = !running && _projectGrid.CurrentRow?.DataBoundItem is ProjectRow;
        UseWaitCursor = running;
    }

    private void LoadProjectList()
    {
        try
        {
            _projectRows.Clear();
            foreach (var project in Services.Projects.ListProjects())
            {
                _projectRows.Add(new ProjectRow(project));
            }

            if (State.ProjectId is int projectId)
            {
                SelectProject(projectId);
            }

            UpdateNextStep(_projectGrid.CurrentRow?.DataBoundItem as ProjectRow);
        }
        catch (Exception ex)
        {
            SetStatus("プロジェクト一覧を読めませんでした: " + ex.Message);
        }
    }

    private void DeleteSelected()
    {
        if (_projectGrid.CurrentRow?.DataBoundItem is not ProjectRow row)
        {
            return;
        }

        var answer = MessageBox.Show(this,
            $"プロジェクト [{row.ProjectId}] {row.Name} を削除します。" + Environment.NewLine
            + "登録したソースと、生成済みの手順書もすべて消えます。よろしいですか？",
            "削除の確認", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        try
        {
            Services.Projects.DeleteProject(row.ProjectId);
            State.NotifyProjectsChanged();
            State.NotifyTutorialsChanged();
            SetStatus($"プロジェクト {row.ProjectId} を削除しました。");
        }
        catch (Exception ex)
        {
            ShowError("削除に失敗しました", ex);
        }
    }

    /// <summary>［ツール］メニューから全消去を頼まれたとき。</summary>
    public void RequestReset() => ResetDatabase();

    /// <summary>登録したソースと手順書をまとめて消して、初期状態へ戻す。</summary>
    private void ResetDatabase()
    {
        try
        {
            var contents = Services.Maintenance.GetContents();
            if (contents.IsEmpty)
            {
                MessageBox.Show(this,
                    "登録したデータはまだありません（すでに初期状態です）。",
                    "登録データの全消去", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dialog = new ResetDatabaseForm(contents);
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                SetStatus("全消去は行いませんでした。");
                return;
            }

            Cursor = Cursors.WaitCursor;
            ResetResult result;
            try
            {
                result = Services.Maintenance.ResetAll(dialog.IncludeDefinitions);
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            _scanRows.Clear();
            _analysis = null;
            _registerButton.Enabled = false;
            _summary.Text = string.Empty;
            State.ProjectId = null;
            State.TutorialId = null;
            LoadProjectList();
            State.NotifyProjectsChanged();
            State.NotifyTutorialsChanged();
            State.NotifyDefinitionsChanged();

            SetStatus($"初期状態に戻しました（{result}）。");
            MessageBox.Show(this,
                "初期状態に戻しました。" + Environment.NewLine + Environment.NewLine
                + result + Environment.NewLine
                + (dialog.IncludeDefinitions
                    ? "定義は ⑦ の［公式から取得して差分を確認］→［差分を反映する］で入れ直せます。"
                    : "⑦ で取り込んだ定義はそのまま残っています。")
                + Environment.NewLine + Environment.NewLine
                + "① でフォルダーを選び、[読み込んで解析] からやり直せます。",
                "登録データの全消去", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            ShowError("全消去に失敗しました", ex);
        }
    }

    private sealed class ScanRow
    {
        public ScanRow(SourceFileRecord file)
        {
            TeachOrder = file.TeachOrder;
            Path = file.RelativePath;
            Role = FileClassifier.DescribeRole(file.Role);
            Layer = FileClassifier.DescribeLayer(file.Layer);
            IsGenerated = file.IsIdeGenerated;
            Generated = file.IsIdeGenerated ? "はい" : string.Empty;
            Lines = file.LineCount;
            Summary = file.Summary ?? string.Empty;
        }

        public int TeachOrder { get; }
        public string Path { get; }
        public string Role { get; }
        public string Layer { get; }
        public bool IsGenerated { get; }
        public string Generated { get; }
        public int Lines { get; }
        public string Summary { get; }
    }

    private sealed class ProjectRow
    {
        public ProjectRow(SourceProject project)
        {
            ProjectId = project.ProjectId;
            Name = project.ProjectName;
            Kind = project.DetectedKind ?? string.Empty;
            Files = project.FileCount;
            Lines = project.TotalLines;
            ScannedAt = project.ScannedAt.ToString("yyyy-MM-dd HH:mm");
            RootPath = project.RootPath;
        }

        public int ProjectId { get; }
        public string Name { get; }
        public string Kind { get; }
        public int Files { get; }
        public int Lines { get; }
        public string ScannedAt { get; }
        public string RootPath { get; }
    }
}
