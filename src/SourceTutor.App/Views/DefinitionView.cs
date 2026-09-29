using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Forms;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Views;

/// <summary>
/// ⑦ C# の定義を更新する。
///
/// C# の仕様は版が上がるたびに増えるので、キーワード・演算子・各版の新機能を
/// Microsoft 公式のドキュメントから取り込み直せるようにしている。
/// いきなり書き換えず、［公式から取得して差分を確認］→［差分を反映］の 2 段階にしている。
/// </summary>
internal sealed class DefinitionView : ViewBase
{
    private readonly Button _fetch = UiTheme.PrimaryButton("公式から取得して差分を確認", 230);
    private readonly Button _apply = UiTheme.PrimaryButton("差分を反映する", 160);
    private readonly Button _cancel = UiTheme.SecondaryButton("中止", 80);
    private readonly Button _openSource = UiTheme.SecondaryButton("取得元を開く", 120);
    private readonly ProgressBar _progress = new()
    {
        Width = 240,
        Height = 18,
        Style = ProgressBarStyle.Marquee,
        Visible = false,
        MarqueeAnimationSpeed = 30,
    };

    private readonly Button _toGenerate = UiTheme.SecondaryButton("④ 手順書を作る へ進む", 190);

    /// <summary>いま登録されている定義の件数と、最後に取得した日時。</summary>
    private readonly Label _summary = new()
    {
        AutoSize = true,
        Font = UiTheme.SubHeadingFont,
        ForeColor = UiTheme.Accent,
        Margin = new Padding(0, 4, 0, 0),
    };

    /// <summary>STEP 1（取得）の結果。</summary>
    private readonly Label _step1Status = new()
    {
        Text = "まだ取得していません。",
        AutoSize = true,
        Font = UiTheme.BoldFont,
        ForeColor = UiTheme.Muted,
        Margin = new Padding(0, 6, 0, 0),
    };

    /// <summary>STEP 2（反映）が押せるか、押せないならその理由。</summary>
    private readonly Label _step2Status = new()
    {
        AutoSize = true,
        Font = UiTheme.BoldFont,
        ForeColor = UiTheme.Muted,
        Margin = new Padding(0, 6, 0, 0),
    };

    private Panel? _nextBar;
    private TabControl? _tabs;
    private TabPage? _sourcePage;
    private TabPage? _changePage;
    private TabPage? _keywordPage;
    private TabPage? _featurePage;
    private TabPage? _unknownPage;
    private TabPage? _logPage;

    private readonly DataGridView _sources = UiTheme.Grid();
    private readonly DataGridView _changes = UiTheme.Grid();
    private readonly DataGridView _keywords = UiTheme.Grid();
    private readonly DataGridView _features = UiTheme.Grid();
    private readonly DataGridView _unknown = UiTheme.Grid();
    private readonly DataGridView _logs = UiTheme.Grid();

    private readonly BindingList<SourceRow> _sourceRows = new();
    private readonly BindingList<ChangeRow> _changeRows = new();
    private readonly BindingList<KeywordRow> _keywordRows = new();
    private readonly BindingList<FeatureRow> _featureRows = new();
    private readonly BindingList<KeywordRow> _unknownRows = new();
    private readonly BindingList<LogRow> _logRows = new();

    private readonly TextBox _log = UiTheme.ReadOnlyBox(multiline: true);
    private readonly List<string> _logLines = new();

    private DefinitionUpdatePlan? _plan;
    private CancellationTokenSource? _cancellation;
    private bool _running;

    public DefinitionView(AppServices services, AppState state) : base(services, state)
    {
        BuildGrids();
        Controls.Add(BuildLayout());
        _nextBar = UiTheme.NextStepBar(
            "［公式から取得して差分を確認］（STEP 1）を押します。",
            _toGenerate);
        Controls.Add(_nextBar);

        _fetch.Click += async (_, _) => await FetchAsync();
        _apply.Click += (_, _) => Apply();
        _cancel.Click += (_, _) => _cancellation?.Cancel();
        _openSource.Click += (_, _) => OpenSelectedSource();
        _sources.SelectionChanged += (_, _) =>
            _openSource.Enabled = !_running && _sources.CurrentRow?.DataBoundItem is SourceRow;
        _sources.CellDoubleClick += (_, _) => OpenSelectedSource();
        _toGenerate.Click += (_, _) => GoTo(AppTab.Generate);
        _apply.Enabled = false;
        _cancel.Enabled = false;
        _openSource.Enabled = false;
        UpdateStepGuidance();
    }

    public override void OnActivated() => LoadCurrent();

    public override void OnNavigatedTo()
    {
        _fetch.Focus();
        SetStatus("STEP 1 の［公式から取得して差分を確認］を押してください。");
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(UiTheme.Heading("⑦ 言語・フレームワークの定義を公式から更新する"), 0, 0);

        var caption = UiTheme.Caption(
            "C# も JavaScript も、版が上がるたびに使える語が増えます。"
            + "C# と ASP.NET Core は Microsoft、JavaScript は MDN・TC39・Node.js・React・Vue と、公式の一次情報から取り込みます。"
            + "手順書の用語説明と、解析器が追従できているかの確認に使います。"
            + "取得と反映は分かれています。ボタンを押したときだけ動き、自動では更新しません。");
        caption.Margin = new Padding(0, 0, 0, 4);
        root.Controls.Add(caption, 0, 1);
        root.Controls.Add(_summary, 0, 2);

        root.Controls.Add(BuildStepPanel(), 0, 3);
        root.Controls.Add(BuildTabs(), 0, 4);
        return root;
    }

    /// <summary>
    /// STEP 1（取得して差分を見る）と STEP 2（反映する）を別の枠に分けて並べる。
    /// 1 列に 4 つボタンが並んでいると、どれを先に押すのかが分からないため。
    /// </summary>
    private Control BuildStepPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Margin = new Padding(0, 4, 0, 8),
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        // STEP 1
        var step1 = UiTheme.Group("STEP 1　公式から取得して、差分を確認する");
        step1.Dock = DockStyle.Fill;
        step1.AutoSize = true;
        step1.AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var step1Body = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
        };
        step1Body.Controls.Add(UiTheme.Caption(
            "［取得元］タブに並んでいる公式ドキュメントをすべて読み、いまの定義との違いを［差分］タブに出します。"
            + "この時点ではまだ何も書き換えません。"));

        var step1Buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        step1Buttons.Controls.Add(_fetch);
        step1Buttons.Controls.Add(_cancel);
        _progress.Margin = new Padding(8, 8, 0, 0);
        step1Buttons.Controls.Add(_progress);
        step1Body.Controls.Add(step1Buttons);
        step1Body.Controls.Add(_step1Status);
        step1.Controls.Add(step1Body);
        panel.Controls.Add(step1, 0, 0);

        // STEP 2
        var step2 = UiTheme.Group("STEP 2　確認した差分を反映する");
        step2.Dock = DockStyle.Fill;
        step2.AutoSize = true;
        step2.AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var step2Body = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
        };
        step2Body.Controls.Add(UiTheme.Caption(
            "［差分］タブの内容を確かめてから押します。取得できなかった取得元の定義は、そのまま残します。"));

        var step2Buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        step2Buttons.Controls.Add(_apply);
        step2Body.Controls.Add(step2Buttons);
        step2Body.Controls.Add(_step2Status);
        step2.Controls.Add(step2Body);
        panel.Controls.Add(step2, 1, 0);

        return panel;
    }

    private Control BuildTabs()
    {
        _tabs = new TabControl { Dock = DockStyle.Fill, Font = UiTheme.BaseFont };

        var sourceToolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        sourceToolbar.Controls.Add(_openSource);
        sourceToolbar.Controls.Add(UiTheme.Caption("行を選んで押すと、その公式ページをブラウザーで開きます（行のダブルクリックでも開きます）。"));

        _sourcePage = MakePage("取得元", _sources,
            "どの公式ドキュメントから取り込むか（C# と ASP.NET Core は Microsoft、JavaScript は MDN / TC39 / Node.js / React / Vue）。"
            + "前回いつ取得できたかもここで分かります。", sourceToolbar);
        _changePage = MakePage("差分", _changes,
            "STEP 1 で見つかった違い。緑＝追加 / 黄＝変更 / 赤＝削除。ここを確認してから STEP 2 を押します。");
        _keywordPage = MakePage("キーワード・API", _keywords,
            "いま登録されている語の一覧（予約語・演算子・Node.js のモジュール・React / Vue の API・Razor のディレクティブ・タグヘルパー・ミドルウェア）。"
            + "「解析器の扱い」が未確認の語は、このアプリがまだ確認していない語です。");
        _featurePage = MakePage("バージョン別の機能", _features,
            "C# 1.0 以降・ECMAScript の各版で何が増えたか、Node.js の版とサポート期限。");
        _unknownPage = MakePage("解析器が知らない語", _unknown,
            "公式には載っているのに、このアプリがまだ確認していない語。ここに何か出たら C# に語が増えた合図です。");
        var historyPage = MakePage("更新履歴", _logs,
            "いつ・どの取得元を・何件更新したかの記録。");

        _log.Dock = DockStyle.Fill;
        _log.Font = UiTheme.CodeFont;
        _logPage = MakePage("ログ", _log, "取得・反映の詳しい経過。うまくいかないときはここを見ます。");

        _tabs.TabPages.Add(_sourcePage);
        _tabs.TabPages.Add(_changePage);
        _tabs.TabPages.Add(_keywordPage);
        _tabs.TabPages.Add(_featurePage);
        _tabs.TabPages.Add(_unknownPage);
        _tabs.TabPages.Add(historyPage);
        _tabs.TabPages.Add(_logPage);
        return _tabs;
    }

    /// <summary>中身の上に「このタブで何を見るか」を 1 行で出す。</summary>
    private static TabPage MakePage(string title, Control content, string description, Control? bottom = null)
    {
        var page = new TabPage(title) { BackColor = UiTheme.Surface, Padding = new Padding(6) };
        content.Dock = DockStyle.Fill;
        page.Controls.Add(content);

        if (bottom is not null)
        {
            page.Controls.Add(bottom);
        }

        var header = UiTheme.Caption(description);
        header.Dock = DockStyle.Top;
        header.AutoSize = false;
        header.Height = 22;
        page.Controls.Add(header);
        return page;
    }

    private void BuildGrids()
    {
        UiTheme.AddColumn(_sources, "技術", nameof(SourceRow.Tech), 80);
        UiTheme.AddColumn(_sources, "取得元", nameof(SourceRow.Title), 260, 30);
        UiTheme.AddColumn(_sources, "種別", nameof(SourceRow.Kind), 110);
        UiTheme.AddColumn(_sources, "公式の更新日", nameof(SourceRow.DocumentUpdatedOn), 110);
        UiTheme.AddColumn(_sources, "最終取得", nameof(SourceRow.LastFetchedAt), 130);
        UiTheme.AddColumn(_sources, "状態", nameof(SourceRow.LastStatus), 220, 25);
        UiTheme.AddColumn(_sources, "URL", nameof(SourceRow.Url), 400, 45);
        _sources.DataSource = _sourceRows;

        UiTheme.AddColumn(_changes, "区分", nameof(ChangeRow.Kind), 60);
        UiTheme.AddColumn(_changes, "技術", nameof(ChangeRow.Tech), 80);
        UiTheme.AddColumn(_changes, "種類", nameof(ChangeRow.ItemType), 110);
        UiTheme.AddColumn(_changes, "名前", nameof(ChangeRow.Name), 220, 30);
        UiTheme.AddColumn(_changes, "変更前", nameof(ChangeRow.Before), 240, 35);
        UiTheme.AddColumn(_changes, "変更後", nameof(ChangeRow.After), 240, 35);
        _changes.DataSource = _changeRows;
        _changes.RowPrePaint += (_, e) =>
        {
            if (_changes.Rows[e.RowIndex].DataBoundItem is not ChangeRow row)
            {
                return;
            }

            var style = _changes.Rows[e.RowIndex].DefaultCellStyle;
            style.ForeColor = row.Kind switch
            {
                "追加" => UiTheme.OkFore,
                "削除" => UiTheme.WarnFore,
                _ => UiTheme.GeneratedFore,
            };
        };

        UiTheme.AddColumn(_keywords, "技術", nameof(KeywordRow.Tech), 80);
        UiTheme.AddColumn(_keywords, "分類", nameof(KeywordRow.Category), 130);
        UiTheme.AddColumn(_keywords, "語", nameof(KeywordRow.Keyword), 160, 20);
        UiTheme.AddColumn(_keywords, "補足", nameof(KeywordRow.Detail), 200, 25);
        UiTheme.AddColumn(_keywords, "解析器の扱い", nameof(KeywordRow.ParserState), 150);
        UiTheme.AddColumn(_keywords, "公式の説明", nameof(KeywordRow.DocUrl), 400, 45);
        _keywords.DataSource = _keywordRows;

        UiTheme.AddColumn(_features, "技術", nameof(FeatureRow.Tech), 80);
        UiTheme.AddColumn(_features, "版", nameof(FeatureRow.Version), 90);
        UiTheme.AddColumn(_features, "機能", nameof(FeatureRow.FeatureName), 260, 30);
        UiTheme.AddColumn(_features, "説明", nameof(FeatureRow.Description), 500, 60);
        UiTheme.AddColumn(_features, "関係する語", nameof(FeatureRow.Keywords), 180, 20);
        _features.DataSource = _featureRows;
        _features.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _features.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;

        UiTheme.AddColumn(_unknown, "技術", nameof(KeywordRow.Tech), 80);
        UiTheme.AddColumn(_unknown, "分類", nameof(KeywordRow.Category), 130);
        UiTheme.AddColumn(_unknown, "語", nameof(KeywordRow.Keyword), 160, 20);
        UiTheme.AddColumn(_unknown, "補足", nameof(KeywordRow.Detail), 240, 30);
        UiTheme.AddColumn(_unknown, "公式の説明", nameof(KeywordRow.DocUrl), 400, 50);
        _unknown.DataSource = _unknownRows;

        UiTheme.AddColumn(_logs, "日時", nameof(LogRow.UpdatedAt), 140);
        UiTheme.AddColumn(_logs, "取得元", nameof(LogRow.SourceKey), 150);
        UiTheme.AddColumn(_logs, "追加", nameof(LogRow.Added), 60, rightAligned: true);
        UiTheme.AddColumn(_logs, "変更", nameof(LogRow.Changed), 60, rightAligned: true);
        UiTheme.AddColumn(_logs, "削除", nameof(LogRow.Removed), 60, rightAligned: true);
        UiTheme.AddColumn(_logs, "内容", nameof(LogRow.Message), 400, 60);
        _logs.DataSource = _logRows;
    }

    private void LoadCurrent()
    {
        try
        {
            _sourceRows.Clear();
            foreach (var source in Services.Definitions.GetSources())
            {
                _sourceRows.Add(new SourceRow(source));
            }

            var keywords = Services.Definitions.GetKeywords();
            _keywordRows.Clear();
            foreach (var keyword in keywords)
            {
                _keywordRows.Add(new KeywordRow(keyword));
            }

            var features = Services.Definitions.GetFeatures();
            _featureRows.Clear();
            foreach (var feature in features)
            {
                _featureRows.Add(new FeatureRow(feature));
            }

            _logRows.Clear();
            foreach (var log in Services.Definitions.GetUpdateLogs())
            {
                _logRows.Add(new LogRow(log));
            }

            var lastFetched = Services.Definitions.GetSources()
                .Where(s => s.LastFetchedAt is not null)
                .Select(s => s.LastFetchedAt!.Value)
                .DefaultIfEmpty()
                .Max();

            var byTech = keywords.GroupBy(k => k.TechLabel)
                .Select(g => $"{g.Key} {g.Count()}")
                .ToList();

            _summary.Text = keywords.Count == 0 && features.Count == 0
                ? "いまの定義: まだ一度も取り込んでいません。"
                : $"いまの定義: 語 {keywords.Count} 件（{string.Join(" / ", byTech)}） / 機能 {features.Count} 件"
                  + (lastFetched == default
                      ? "　（取得日時の記録なし）"
                      : $"　最終取得: {lastFetched:yyyy-MM-dd HH:mm}");

            UpdateTabTitles();
            UpdateStepGuidance();
            SetStatus(_summary.Text);
        }
        catch (Exception ex)
        {
            SetStatus("定義の読み込みに失敗しました: " + ex.Message);
        }
    }

    /// <summary>タブの名前に件数を出す。数が見えると、どのタブを見ればよいかが分かる。</summary>
    private void UpdateTabTitles()
    {
        if (_sourcePage is not null)
        {
            _sourcePage.Text = $"取得元（{_sourceRows.Count}）";
        }

        if (_changePage is not null)
        {
            _changePage.Text = _plan is null ? "差分" : $"差分（{_changeRows.Count}）";
        }

        if (_keywordPage is not null)
        {
            _keywordPage.Text = $"キーワード・API（{_keywordRows.Count}）";
        }

        if (_featurePage is not null)
        {
            _featurePage.Text = $"バージョン別の機能（{_featureRows.Count}）";
        }

        if (_unknownPage is not null)
        {
            _unknownPage.Text = _plan is null
                ? "解析器が知らない語"
                : $"解析器が知らない語（{_unknownRows.Count}）";
        }
    }

    /// <summary>
    /// STEP 1 / STEP 2 の状態表示と、画面下の「次にやること」を、いまの状況に合わせて書き換える。
    /// ボタンが押せない理由を必ず文字で出す（無効なボタンだけでは理由が分からないため）。
    /// </summary>
    private void UpdateStepGuidance()
    {
        string guidance;

        if (_running)
        {
            _step2Status.Text = "取得が終わるまでお待ちください。";
            _step2Status.ForeColor = UiTheme.Muted;
            guidance = "取得中です。［中止］で止められます。";
        }
        else if (_plan is null)
        {
            _step2Status.Text = "→ まず STEP 1 を実行してください。";
            _step2Status.ForeColor = UiTheme.Muted;
            guidance = "［公式から取得して差分を確認］（STEP 1）を押します。";
        }
        else if (!_plan.AnySucceeded)
        {
            _step2Status.Text = "取得できていないので反映できません。";
            _step2Status.ForeColor = UiTheme.WarnFore;
            guidance = "取得に失敗しました。［ログ］タブと［取得元］タブを確認してください。";
        }
        else if (!_plan.HasChanges)
        {
            _step2Status.Text = "差分が無いので反映は不要です。";
            _step2Status.ForeColor = UiTheme.OkFore;
            guidance = "いまの定義は公式と同じでした。何もしなくて大丈夫です。";
        }
        else
        {
            _step2Status.Text = $"反映できます（{_plan.Summary}）。";
            _step2Status.ForeColor = UiTheme.Accent;
            guidance = "［差分］タブで内容を確かめてから、［差分を反映する］（STEP 2）を押します。";
        }

        if (_nextBar is not null)
        {
            UiTheme.SetGuidance(_nextBar, guidance);
        }
    }

    private async Task FetchAsync()
    {
        if (_running)
        {
            return;
        }

        SetRunning(true);
        _changeRows.Clear();
        _unknownRows.Clear();
        _plan = null;
        _step1Status.Text = $"取得中…（{_sourceRows.Count} 件の公式ドキュメントを読んでいます）";
        _step1Status.ForeColor = UiTheme.Accent;
        UpdateStepGuidance();
        AppendLog("Microsoft 公式から取得します。");

        _cancellation = new CancellationTokenSource();
        try
        {
            var progress = new Progress<string>(message =>
            {
                AppendLog(message);
                SetStatus(message);
            });

            var plan = await Services.Definitions.FetchAsync(progress, _cancellation.Token);
            _plan = plan;

            foreach (var result in plan.Results)
            {
                AppendLog($"  {result.Source.Title}: {result.StatusText}"
                          + $"（公式の更新日 {result.DocumentUpdatedOn ?? "不明"}）");
            }

            var techBySource = plan.Results.ToDictionary(
                r => r.Source.SourceKey,
                r => DefinitionTechNames.Describe(r.Source.Tech),
                StringComparer.OrdinalIgnoreCase);

            foreach (var change in plan.Changes)
            {
                _changeRows.Add(new ChangeRow(change,
                    techBySource.TryGetValue(change.SourceKey, out var tech) ? tech : string.Empty));
            }

            foreach (var keyword in plan.UnknownToParser)
            {
                _unknownRows.Add(new KeywordRow(keyword));
            }

            var succeeded = plan.Results.Count(r => r.Succeeded);
            _step1Status.Text = plan.AnySucceeded
                ? $"取得できました（{succeeded}/{plan.Results.Count} 件の取得元）。"
                  + (plan.HasChanges ? $"　差分 {plan.Summary}" : "　内容は前回と同じでした。")
                : "取得できませんでした。";
            _step1Status.ForeColor = plan.AnySucceeded ? UiTheme.OkFore : UiTheme.WarnFore;
            _apply.Enabled = plan.AnySucceeded && plan.HasChanges;
            UpdateTabTitles();
            UpdateStepGuidance();

            // 押した結果がどこに出たのかを見せる。差分があれば［差分］タブ、
            // 取得できていなければ［ログ］タブへ自動で切り替える
            if (_tabs is not null)
            {
                if (!plan.AnySucceeded && _logPage is not null)
                {
                    _tabs.SelectedTab = _logPage;
                }
                else if (plan.HasChanges && _changePage is not null)
                {
                    _tabs.SelectedTab = _changePage;
                }
            }

            AppendLog(string.Empty);
            AppendLog($"差分: {plan.Summary}");
            AppendLog($"解析器が知らない語: {plan.UnknownToParser.Count} 件");

            if (plan.UnknownToParser.Count > 0)
            {
                AppendLog("　→ C# に語が増えています。［解析器が知らない語］タブを確認してください。");
            }

            if (!plan.AnySucceeded)
            {
                MessageBox.Show(this,
                    "どの取得元からも取得できませんでした。" + Environment.NewLine
                    + "インターネットに接続できているか、社内プロキシの設定を確認してください。"
                    + Environment.NewLine + Environment.NewLine
                    + string.Join(Environment.NewLine, plan.Results.Select(r => $"・{r.Source.Title}: {r.Error}")),
                    "定義の更新", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (OperationCanceledException)
        {
            AppendLog("中止しました。");
            SetStatus("取得を中止しました。");
            _step1Status.Text = "中止しました（定義は変わっていません）。";
            _step1Status.ForeColor = UiTheme.Muted;
        }
        catch (Exception ex)
        {
            AppendLog("エラー: " + ex.Message);
            _step1Status.Text = "取得に失敗しました: " + ex.Message;
            _step1Status.ForeColor = UiTheme.WarnFore;
            ShowError("取得に失敗しました", ex);
        }
        finally
        {
            SetRunning(false);
            UpdateStepGuidance();
        }
    }

    private void Apply()
    {
        if (_plan is null || !_plan.AnySucceeded)
        {
            return;
        }

        var answer = MessageBox.Show(this,
            $"取得した内容でデータベースの定義を更新します。" + Environment.NewLine
            + _plan.Summary + Environment.NewLine + Environment.NewLine
            + "取得できなかった取得元の定義はそのまま残ります。よろしいですか？",
            "定義の更新", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
        if (answer != DialogResult.OK)
        {
            return;
        }

        try
        {
            var applied = Services.Definitions.Apply(_plan);
            AppendLog($"反映しました（差分 {applied} 件）。");
            _apply.Enabled = false;
            _plan = null;
            _changeRows.Clear();
            _step1Status.Text = $"反映済み（差分 {applied} 件）。もう一度取得すると、また差分を確認できます。";
            _step1Status.ForeColor = UiTheme.OkFore;
            LoadCurrent();
            _step2Status.Text = $"反映しました（差分 {applied} 件）。";
            _step2Status.ForeColor = UiTheme.OkFore;
            // 画面上端の帯（件数と最終取得日時）も書き直す
            State.NotifyDefinitionsChanged();
            if (_nextBar is not null)
            {
                UiTheme.SetGuidance(_nextBar,
                    "反映しました。次に ④ で手順書を作ると、新しい定義で用語集ができます。");
            }

            var next = MessageBox.Show(this,
                $"更新しました（差分 {applied} 件）。" + Environment.NewLine
                + "これ以降に作る手順書の用語説明に反映されます。" + Environment.NewLine + Environment.NewLine
                + "いま「④ 手順書を作る」へ進みますか？",
                "定義の更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (next == DialogResult.Yes)
            {
                GoTo(AppTab.Generate);
            }
        }
        catch (Exception ex)
        {
            ShowError("反映に失敗しました", ex);
        }
    }

    private void OpenSelectedSource()
    {
        if (_sources.CurrentRow?.DataBoundItem is not SourceRow row)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(row.Url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowError("取得元を開けませんでした", ex);
        }
    }

    private void SetRunning(bool running)
    {
        _running = running;
        _fetch.Enabled = !running;
        _openSource.Enabled = !running && _sources.CurrentRow?.DataBoundItem is SourceRow;
        _cancel.Enabled = running;
        _progress.Visible = running;
        if (running)
        {
            _apply.Enabled = false;
        }

        UseWaitCursor = running;
    }

    private void AppendLog(string message)
    {
        _logLines.Add(message.Length == 0 ? string.Empty : $"{DateTime.Now:HH:mm:ss}  {message}");
        _log.Text = string.Join(Environment.NewLine, _logLines);
        _log.SelectionStart = _log.TextLength;
        _log.ScrollToCaret();
    }

    private sealed class SourceRow
    {
        public SourceRow(DefinitionSource source)
        {
            Tech = DefinitionTechNames.Describe(source.Tech);
            Title = source.Title;
            Kind = source.Kind switch
            {
                DefinitionSourceKind.Keywords => "キーワード",
                DefinitionSourceKind.Operators => "演算子",
                DefinitionSourceKind.VersionHistory => "バージョン履歴",
                DefinitionSourceKind.ApiReference => "API 一覧",
                _ => source.Kind.ToString(),
            };
            DocumentUpdatedOn = source.DocumentUpdatedOn ?? string.Empty;
            LastFetchedAt = source.LastFetchedAt?.ToString("yyyy-MM-dd HH:mm") ?? "未取得";
            LastStatus = source.LastStatus ?? string.Empty;
            Url = source.Url;
        }

        public string Tech { get; }
        public string Title { get; }
        public string Kind { get; }
        public string DocumentUpdatedOn { get; }
        public string LastFetchedAt { get; }
        public string LastStatus { get; }
        public string Url { get; }
    }

    private sealed class ChangeRow
    {
        public ChangeRow(DefinitionChange change, string tech)
        {
            Tech = tech;
            Kind = change.KindLabel;
            ItemType = change.ItemType;
            Name = change.Name;
            Before = change.Before ?? string.Empty;
            After = change.After ?? string.Empty;
        }

        public string Tech { get; }
        public string Kind { get; }
        public string ItemType { get; }
        public string Name { get; }
        public string Before { get; }
        public string After { get; }
    }

    private sealed class KeywordRow
    {
        public KeywordRow(LanguageKeyword keyword)
        {
            Tech = keyword.TechLabel;
            Category = keyword.CategoryLabel;
            Keyword = keyword.Keyword;
            Detail = keyword.Detail ?? string.Empty;
            DocUrl = keyword.DocUrl ?? string.Empty;
            ParserState = keyword.Category switch
            {
                KeywordCategory.Reserved or KeywordCategory.Contextual => keyword.Tech switch
                {
                    DefinitionTech.CSharp => CSharpParser.ReviewedKeywords.Contains(keyword.Keyword)
                        ? "確認済み"
                        : "未確認",
                    DefinitionTech.JavaScript => JavaScriptParser.ReviewedKeywords.Contains(keyword.Keyword)
                        ? "確認済み"
                        : "未確認",
                    _ => "―",
                },
                // Razor のディレクティブ（@page など）は、このアプリの Razor 解析器が意味を知っているか
                KeywordCategory.Directive when keyword.Tech == DefinitionTech.AspNet =>
                    RazorParser.IsKnownDirective(keyword.Keyword) ? "確認済み" : "未確認",
                _ => "―",
            };
        }

        public string Tech { get; }
        public string Category { get; }
        public string Keyword { get; }
        public string Detail { get; }
        public string ParserState { get; }
        public string DocUrl { get; }
    }

    private sealed class FeatureRow
    {
        public FeatureRow(LanguageFeature feature)
        {
            Tech = feature.TechLabel;
            Version = feature.Version;
            FeatureName = feature.FeatureName;
            Description = feature.Description ?? string.Empty;
            Keywords = feature.Keywords ?? string.Empty;
        }

        public string Tech { get; }
        public string Version { get; }
        public string FeatureName { get; }
        public string Description { get; }
        public string Keywords { get; }
    }

    private sealed class LogRow
    {
        public LogRow((DateTime UpdatedAt, string SourceKey, int Added, int Changed, int Removed, string? Message) log)
        {
            UpdatedAt = log.UpdatedAt.ToString("yyyy-MM-dd HH:mm");
            SourceKey = log.SourceKey;
            Added = log.Added;
            Changed = log.Changed;
            Removed = log.Removed;
            Message = log.Message ?? string.Empty;
        }

        public string UpdatedAt { get; }
        public string SourceKey { get; }
        public int Added { get; }
        public int Changed { get; }
        public int Removed { get; }
        public string Message { get; }
    }
}
