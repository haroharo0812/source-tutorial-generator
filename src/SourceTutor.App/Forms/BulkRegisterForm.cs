using System.ComponentModel;
using System.Windows.Forms;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Forms;

/// <summary>
/// 一括登録の画面。
/// 親フォルダーの下にあるプロジェクトを探し、選んだものを続けて登録する。
/// 時間のかかる処理はバックグラウンドで動かし、進み具合をプログレスバーに出す。
/// </summary>
internal sealed class BulkRegisterForm : Form
{
    private readonly AppServices _services;

    private readonly TextBox _rootFolder = new() { Width = 520, Font = UiTheme.BaseFont };
    private readonly NumericUpDown _depth = new() { Minimum = 1, Maximum = 4, Value = 1, Width = 60 };
    private readonly TextBox _note = new() { Width = 320, Font = UiTheme.BaseFont };
    private readonly CheckBox _skipRegistered = new()
    {
        Text = "登録済みのフォルダーは飛ばす",
        Checked = true,
        AutoSize = true,
    };

    private readonly Button _search = UiTheme.SecondaryButton("候補を探す", 130);
    private readonly Button _selectAll = UiTheme.SecondaryButton("すべて選択", 110);
    private readonly Button _selectNone = UiTheme.SecondaryButton("すべて解除", 110);
    private readonly Button _selectNew = UiTheme.SecondaryButton("未登録のみ選択", 130);
    private readonly Button _register = UiTheme.PrimaryButton("選択したものを一括登録", 200);
    private readonly Button _cancel = UiTheme.SecondaryButton("中止", 90);
    private readonly Button _close = UiTheme.SecondaryButton("閉じる", 90);
    private readonly Button _toGenerate = UiTheme.PrimaryButton("④ 手順書を作る へ進む", 210);
    private readonly bool _standalone;

    private readonly DataGridView _grid = UiTheme.Grid();
    private readonly BindingList<CandidateRow> _rows = new();

    private readonly ProgressBar _progress = new()
    {
        Dock = DockStyle.Top,
        Height = 22,
        Minimum = 0,
        Maximum = 100,
        Style = ProgressBarStyle.Continuous,
    };

    private readonly Label _phase = new()
    {
        Dock = DockStyle.Top,
        Height = 22,
        Font = UiTheme.BoldFont,
        ForeColor = UiTheme.Accent,
        TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
    };

    private readonly TextBox _log = UiTheme.ReadOnlyBox(multiline: true);
    private readonly List<string> _logLines = new();

    private CancellationTokenSource? _cancellation;
    private bool _running;

    /// <param name="standalone">
    /// この画面だけを単独で開くか（--bulk 起動）。true ならタスクバーに出し、最小化もできるようにする。
    /// </param>
    public BulkRegisterForm(AppServices services, string? initialFolder = null, bool standalone = true)
    {
        _services = services;
        _standalone = standalone;

        Text = "一括登録";
        StartPosition = standalone ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
        MinimumSize = new Size(1000, 640);
        Size = new Size(1200, 780);
        Font = UiTheme.BaseFont;
        BackColor = UiTheme.Surface;
        UiTheme.ApplyAppIcon(this);
        ShowInTaskbar = standalone;
        MinimizeBox = standalone;

        if (!string.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder))
        {
            // 前の画面で選んでいたフォルダーの「親」を初期値にする
            _rootFolder.Text = Path.GetDirectoryName(initialFolder.TrimEnd('\\')) ?? initialFolder;
        }

        BuildGrid();
        Controls.Add(BuildLayout());

        _search.Click += async (_, _) => await SearchAsync();
        _register.Click += async (_, _) => await RegisterAsync();
        _cancel.Click += (_, _) => _cancellation?.Cancel();
        _close.Click += (_, _) => Close();
        _selectAll.Click += (_, _) => SetAllSelected(_ => true);
        _selectNone.Click += (_, _) => SetAllSelected(_ => false);
        _selectNew.Click += (_, _) => SetAllSelected(row => !row.AlreadyRegistered);
        _toGenerate.Click += (_, _) =>
        {
            ProceedToGenerate = true;
            Close();
        };

        _cancel.Enabled = false;
        _register.Enabled = false;

        // この画面だけを単独で開いた（--bulk）ときは移動先のタブが無いので出さない
        _toGenerate.Visible = !standalone;
        _toGenerate.Enabled = false;
        FormClosing += (_, e) =>
        {
            if (!_running)
            {
                return;
            }

            // 処理中に閉じると、途中のトランザクションが残る恐れがあるので止めてもらう
            MessageBox.Show(this, "処理中です。先に [中止] を押してください。", "一括登録",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            e.Cancel = true;
        };
    }

    /// <summary>この画面で 1 件でも登録できたか（呼び出し元の一覧更新に使う）。</summary>
    public bool RegisteredAny { get; private set; }

    /// <summary>閉じたあと、呼び出し元に「④ 手順書を作る」へ移ってほしいか。</summary>
    public bool ProceedToGenerate { get; private set; }

    /// <summary>④ で最初に選んでおくプロジェクト（登録できた最後の 1 件、または登録済みだった 1 件）。</summary>
    public int? TargetProjectId { get; private set; }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(12),
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));

        root.Controls.Add(BuildSearchPanel(), 0, 1 - 1);
        root.Controls.Add(BuildGridPanel(), 0, 1);
        root.Controls.Add(BuildActionPanel(), 0, 2);
        root.Controls.Add(BuildProgressPanel(), 0, 3);
        return root;
    }

    private Control BuildSearchPanel()
    {
        var browse = UiTheme.SecondaryButton("参照…", 80);
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "プロジェクトが並んでいる親フォルダーを選んでください。",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false,
            };
            if (Directory.Exists(_rootFolder.Text))
            {
                dialog.SelectedPath = _rootFolder.Text;
            }

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _rootFolder.Text = dialog.SelectedPath;
            }
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 4,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        grid.Controls.Add(UiTheme.FieldLabel("親フォルダー"), 0, 0);
        grid.Controls.Add(_rootFolder, 1, 0);
        grid.Controls.Add(browse, 2, 0);
        grid.Controls.Add(UiTheme.Caption("この下にあるプロジェクトをまとめて登録します"), 3, 0);

        var depthPanel = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        depthPanel.Controls.Add(_depth);
        depthPanel.Controls.Add(UiTheme.Caption("階層まで探す。1 なら直下のフォルダーがそれぞれ 1 プロジェクト。2 以上にすると、.sln / .csproj を持たないフォルダーはさらに下まで探します"));
        grid.Controls.Add(UiTheme.FieldLabel("探索の深さ"), 0, 1);
        grid.Controls.Add(depthPanel, 1, 1);
        grid.SetColumnSpan(depthPanel, 3);

        grid.Controls.Add(UiTheme.FieldLabel("備考"), 0, 2);
        grid.Controls.Add(_note, 1, 2);
        grid.Controls.Add(UiTheme.Caption("登録するすべてのプロジェクトに同じ備考が入ります"), 3, 2);

        var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        buttons.Controls.Add(_search);
        buttons.Controls.Add(_selectAll);
        buttons.Controls.Add(_selectNone);
        buttons.Controls.Add(_selectNew);
        _skipRegistered.Margin = new Padding(16, 8, 0, 0);
        buttons.Controls.Add(_skipRegistered);
        grid.Controls.Add(buttons, 1, 3);
        grid.SetColumnSpan(buttons, 3);

        var group = UiTheme.Group("探す場所");
        group.Dock = DockStyle.Top;
        group.AutoSize = true;
        group.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        group.Controls.Add(grid);
        return group;
    }

    private Control BuildGridPanel()
    {
        var group = UiTheme.Group("見つかったプロジェクト（チェックを入れたものを登録します）");
        group.Dock = DockStyle.Fill;
        group.Controls.Add(_grid);
        return group;
    }

    private Control BuildActionPanel()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(0, 6, 0, 6),
        };
        panel.Controls.Add(_register);
        panel.Controls.Add(_cancel);
        panel.Controls.Add(_toGenerate);
        panel.Controls.Add(_close);
        return panel;
    }

    private Control BuildProgressPanel()
    {
        var group = UiTheme.Group("進み具合");
        group.Dock = DockStyle.Fill;

        _log.Dock = DockStyle.Fill;
        _log.Font = UiTheme.CodeFont;

        group.Controls.Add(_log);
        group.Controls.Add(_phase);
        group.Controls.Add(_progress);
        return group;
    }

    private void BuildGrid()
    {
        _grid.ReadOnly = false;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;

        var check = new DataGridViewCheckBoxColumn
        {
            HeaderText = "登録",
            DataPropertyName = nameof(CandidateRow.Selected),
            Name = nameof(CandidateRow.Selected),
            Width = 50,
            ReadOnly = false,
        };
        _grid.Columns.Add(check);

        foreach (var column in new[]
                 {
                     UiTheme.AddColumn(_grid, "プロジェクト名（親フォルダーからの相対パス）",
                         nameof(CandidateRow.Name), 320, 60),
                     UiTheme.AddColumn(_grid, "目印", nameof(CandidateRow.Marker), 90),
                     UiTheme.AddColumn(_grid, "ファイル数", nameof(CandidateRow.FileCount), 80, rightAligned: true),
                     UiTheme.AddColumn(_grid, "登録済み", nameof(CandidateRow.RegisteredText), 80),
                     UiTheme.AddColumn(_grid, "結果", nameof(CandidateRow.Result), 200, 40),
                 })
        {
            column.ReadOnly = true;
        }

        _grid.DataSource = _rows;

        // チェックを入れた瞬間に値を確定させる（そうしないとフォーカスが外れるまで反映されない）
        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty)
            {
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };

        _grid.RowPrePaint += (_, e) =>
        {
            if (_grid.Rows[e.RowIndex].DataBoundItem is not CandidateRow row)
            {
                return;
            }

            var style = _grid.Rows[e.RowIndex].DefaultCellStyle;
            if (row.Failed)
            {
                style.BackColor = System.Drawing.Color.FromArgb(253, 235, 235);
                style.ForeColor = UiTheme.WarnFore;
            }
            else if (row.Done)
            {
                style.BackColor = System.Drawing.Color.FromArgb(235, 248, 240);
                style.ForeColor = UiTheme.OkFore;
            }
            else if (row.AlreadyRegistered)
            {
                style.BackColor = UiTheme.GeneratedBack;
                style.ForeColor = UiTheme.GeneratedFore;
            }
        };
    }

    private void SetAllSelected(Func<CandidateRow, bool> predicate)
    {
        foreach (var row in _rows)
        {
            row.Selected = predicate(row);
        }

        _grid.Refresh();
        UpdateRegisterButton();
    }

    private void UpdateRegisterButton()
    {
        var count = _rows.Count(r => r.Selected);
        _register.Enabled = !_running && count > 0;
        _register.Text = count > 0 ? $"選択した {count} 件を一括登録" : "選択したものを一括登録";
    }

    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(_rootFolder.Text))
        {
            MessageBox.Show(this, "親フォルダーを選んでください。", "一括登録", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        SetRunning(true, "候補を探しています…");
        _progress.Style = ProgressBarStyle.Marquee;
        _rows.Clear();
        AppendLog($"探索開始: {_rootFolder.Text}（{_depth.Value} 階層まで）");

        var folder = _rootFolder.Text;
        var depth = (int)_depth.Value;
        var options = _services.BuildScanOptions();
        _cancellation = new CancellationTokenSource();

        try
        {
            var progress = new Progress<string>(name => _phase.Text = $"調査中: {name}");
            var token = _cancellation.Token;
            var candidates = await Task.Run(
                () => _services.BulkRegistration.FindCandidates(folder, depth, options, progress, token), token);

            foreach (var candidate in candidates)
            {
                _rows.Add(new CandidateRow(candidate));
            }

            SetAllSelected(row => !row.AlreadyRegistered);
            AppendLog($"候補 {candidates.Count} 件（うち登録済み {candidates.Count(c => c.AlreadyRegistered)} 件）");
            _phase.Text = $"候補 {candidates.Count} 件が見つかりました。登録するものにチェックを入れてください。";

            if (candidates.Count == 0)
            {
                MessageBox.Show(this,
                    "プロジェクトらしいフォルダーが見つかりませんでした。" + Environment.NewLine
                    + "探索の深さを増やすか、親フォルダーを見直してください。",
                    "一括登録", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (OperationCanceledException)
        {
            AppendLog("中止しました。");
            _phase.Text = "中止しました。";
        }
        catch (Exception ex)
        {
            AppendLog("エラー: " + ex.Message);
            MessageBox.Show(this, ex.Message, "候補の探索に失敗しました", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _progress.Style = ProgressBarStyle.Continuous;
            SetRunning(false, null);
        }
    }

    private async Task RegisterAsync()
    {
        var targets = _rows.Where(r => r.Selected).ToList();
        if (targets.Count == 0)
        {
            return;
        }

        var answer = MessageBox.Show(this,
            $"{targets.Count} 件のプロジェクトを登録します。" + Environment.NewLine
            + $"対象ファイルは合計 {targets.Sum(t => t.FileCount):N0} 件です。時間がかかる場合があります。"
            + Environment.NewLine + Environment.NewLine + "続けますか？",
            "一括登録の確認", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
        if (answer != DialogResult.OK)
        {
            return;
        }

        SetRunning(true, "登録を開始します…");
        _progress.Value = 0;
        _progress.Maximum = targets.Count;
        foreach (var row in targets)
        {
            row.Result = "待機中";
        }

        _grid.Refresh();

        var byPath = targets.ToDictionary(r => r.Candidate.FullPath, StringComparer.OrdinalIgnoreCase);
        var candidates = targets.Select(r => r.Candidate).ToList();
        var options = _services.BuildScanOptions();
        var skip = _skipRegistered.Checked;
        var note = string.IsNullOrWhiteSpace(_note.Text) ? null : _note.Text.Trim();
        _cancellation = new CancellationTokenSource();

        var progress = new Progress<BulkProgress>(p =>
        {
            _phase.Text = $"[{p.Index}/{p.Total}] {p.Name} … {p.Phase}";
            _progress.Value = Math.Min(_progress.Maximum, p.Completed is null ? p.Index - 1 : p.Index);

            if (p.Completed is null)
            {
                return;
            }

            if (byPath.TryGetValue(p.Completed.FullPath, out var row))
            {
                row.Apply(p.Completed);
            }

            _grid.Refresh();
            AppendLog(Describe(p.Completed));
        });

        try
        {
            var token = _cancellation.Token;
            var results = await Task.Run(
                () => _services.BulkRegistration.RegisterAll(candidates, options, skip, note, progress, token), token);

            var success = results.Count(r => r.Succeeded);
            var skipped = results.Count(r => r.Skipped);
            var failed = results.Count(r => !r.Succeeded && !r.Skipped);
            RegisteredAny |= success > 0;

            _progress.Value = _progress.Maximum;
            _phase.Text = $"完了: 成功 {success} 件 / スキップ {skipped} 件 / 失敗 {failed} 件";
            AppendLog(string.Empty);
            AppendLog($"=== 完了 === 成功 {success} / スキップ {skipped} / 失敗 {failed}"
                      + $" / 合計 {results.Sum(r => r.FileCount):N0} ファイル");

            // 登録できた（すでに登録済みだった）ものがあれば、次の操作をボタンで示す。
            // 登録はソースを取り込むだけで、手順書はまだ無い＝ここで止まると何も出てこない
            var registered = success > 0 || skipped > 0;
            TargetProjectId = ResolveTargetProjectId(results);
            _toGenerate.Enabled = !_standalone && registered;

            var summary = $"成功 {success} 件 / スキップ {skipped} 件 / 失敗 {failed} 件";
            if (failed > 0)
            {
                AppendLog("手順書は「④ 手順書を作る」で生成します（登録＝ソースの取り込みまで）。");
                MessageBox.Show(this,
                    summary + Environment.NewLine + Environment.NewLine + "失敗した分は下のログに理由が出ています。",
                    "一括登録", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (registered && !_standalone)
            {
                var allSkipped = success == 0
                    ? "選んだフォルダーはすべて登録済みでした。" + Environment.NewLine
                    : string.Empty;
                var proceed = MessageBox.Show(this,
                    summary + Environment.NewLine + Environment.NewLine + allSkipped
                    + "ここまでで終わっているのは「ソースの取り込み」までです。" + Environment.NewLine
                    + "手順書のファイルは「④ 手順書を作る」で生成します。" + Environment.NewLine + Environment.NewLine
                    + "いま進みますか？（[いいえ] なら、この画面の［④ 手順書を作る へ進む］から後でも進めます）",
                    "一括登録", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (proceed == DialogResult.Yes)
                {
                    ProceedToGenerate = true;

                    // クリック処理を抜けたあとで閉じる（処理中の後片付けより先に閉じないようにする）
                    BeginInvoke(new Action(Close));
                }
            }
            else
            {
                MessageBox.Show(this,
                    summary + Environment.NewLine + Environment.NewLine
                    + "手順書のファイルは「④ 手順書を作る」で生成します（登録＝ソースの取り込みまで）。",
                    "一括登録", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (OperationCanceledException)
        {
            _phase.Text = "中止しました（登録済みの分はそのまま残ります）。";
            AppendLog("中止しました。ここまでに登録した分は「④ 手順書を作る」で手順書にできます。");
            RegisteredAny = true;
            _toGenerate.Enabled = !_standalone;
        }
        catch (Exception ex)
        {
            AppendLog("エラー: " + ex.Message);
            MessageBox.Show(this, ex.Message, "一括登録に失敗しました", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetRunning(false, null);
        }
    }

    /// <summary>
    /// ④ で最初に選んでおくプロジェクトを決める。
    /// 登録できた最後の 1 件を優先し、すべて登録済みだった場合は同じフォルダーの既存プロジェクトを探す。
    /// </summary>
    private int? ResolveTargetProjectId(IReadOnlyList<BulkRegistrationResult> results)
    {
        var lastSuccess = results.LastOrDefault(r => r.Succeeded);
        if (lastSuccess is not null)
        {
            return lastSuccess.ProjectId;
        }

        var skippedPaths = results
            .Where(r => r.Skipped)
            .Select(r => r.FullPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (skippedPaths.Count == 0)
        {
            return null;
        }

        try
        {
            return _services.Projects.ListProjects()
                .Where(p => skippedPaths.Contains(p.RootPath))
                .Select(p => (int?)p.ProjectId)
                .LastOrDefault();
        }
        catch (Exception)
        {
            // 一覧が読めなくても致命的ではない。④ 側の選択は既定のままにする
            return null;
        }
    }

    private static string Describe(BulkRegistrationResult result)
    {
        var head = $"{result.StatusText,-5} {result.Name}";
        if (result.Succeeded)
        {
            return $"{head}  ID {result.ProjectId} / {result.FileCount:N0} ファイル / {result.LineCount:N0} 行"
                   + $" / {result.Elapsed.TotalSeconds:N1} 秒";
        }

        return result.Skipped ? $"{head}  {result.SkippedReason}" : $"{head}  {result.Error}";
    }

    private void SetRunning(bool running, string? phase)
    {
        _running = running;
        _search.Enabled = !running;
        _selectAll.Enabled = !running;
        _selectNone.Enabled = !running;
        _selectNew.Enabled = !running;
        _close.Enabled = !running;
        _rootFolder.Enabled = !running;
        _depth.Enabled = !running;
        _cancel.Enabled = running;
        _grid.Enabled = !running;
        UseWaitCursor = running;

        if (running)
        {
            // 処理が終わったときに有効化する。ここで戻さないのは、登録後の有効状態を消さないため
            _toGenerate.Enabled = false;
        }

        if (phase is not null)
        {
            _phase.Text = phase;
        }

        UpdateRegisterButton();
    }

    private void AppendLog(string message)
    {
        _logLines.Add(message.Length == 0 ? string.Empty : $"{DateTime.Now:HH:mm:ss}  {message}");
        _log.Text = string.Join(Environment.NewLine, _logLines);
        _log.SelectionStart = _log.TextLength;
        _log.ScrollToCaret();
    }

    /// <summary>一覧に出す 1 行。</summary>
    private sealed class CandidateRow
    {
        public CandidateRow(BulkCandidate candidate)
        {
            Candidate = candidate;
            Selected = !candidate.AlreadyRegistered;
        }

        public BulkCandidate Candidate { get; }

        public bool Selected { get; set; }
        public string Name => Candidate.Name;
        public string RelativePath => Candidate.RelativePath;
        public string Marker => Candidate.Marker;
        public int FileCount => Candidate.FileCount;
        public bool AlreadyRegistered => Candidate.AlreadyRegistered;
        public string RegisteredText => Candidate.AlreadyRegistered ? "○" : string.Empty;
        public string Result { get; set; } = string.Empty;
        public bool Done { get; private set; }
        public bool Failed { get; private set; }

        public void Apply(BulkRegistrationResult result)
        {
            Done = result.Succeeded;
            Failed = !result.Succeeded && !result.Skipped;
            Result = result.Succeeded
                ? $"成功（ID {result.ProjectId} / {result.FileCount:N0} ファイル）"
                : result.Skipped
                    ? "スキップ"
                    : $"失敗: {result.Error}";
        }
    }
}
