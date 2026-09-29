using System.Diagnostics;
using System.Windows.Forms;
using SourceTutor.App.Views;
using SourceTutor.Core.Generation;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Forms;

/// <summary>
/// メイン画面。6 つのタブを左から順に進めば、登録 → 解析 → 生成 → 閲覧 → 書き出しまで完了する。
/// </summary>
internal sealed class MainForm : Form
{
    private readonly AppServices _services;
    private readonly AppState _state = new();
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Font = UiTheme.BaseFont, Padding = new Point(14, 6) };
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _statusLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _connectionLabel = new();

    /// <summary>
    /// どのタブにいても見える「最新の仕様を取り込む」帯。
    /// 定義の更新（⑦）は ①→④→⑥ の流れから外れているため、
    /// 画面の上端に常設して、いつでも押せる場所に置いている。
    /// </summary>
    private readonly Panel _definitionBar = new()
    {
        Dock = DockStyle.Top,
        Height = 44,
        BackColor = UiTheme.AccentLight,
        Padding = new Padding(12, 6, 12, 6),
    };

    private readonly Label _definitionLabel = new()
    {
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = UiTheme.BaseFont,
        ForeColor = UiTheme.Accent,
    };

    private readonly Button _definitionButton =
        UiTheme.PrimaryButton("⑦ 最新の仕様を公式から取り込む", 240);

    public MainForm(AppServices services)
    {
        _services = services;

        Text = "ソースコード解説手順書ジェネレーター";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1100, 700);
        Size = new Size(1500, 950);
        Font = UiTheme.BaseFont;
        BackColor = UiTheme.Surface;
        UiTheme.ApplyAppIcon(this);

        BuildMenu();
        BuildTabs();
        BuildDefinitionBar();

        _status.Items.Add(_statusLabel);
        _status.Items.Add(_connectionLabel);
        _connectionLabel.Text = "接続先: " + _services.Database.DescribeTarget();
        Controls.Add(_tabs);
        Controls.Add(_definitionBar);
        Controls.Add(_status);

        // ドッキングは「インデックスの大きいものから外側へ」並ぶ。
        // 0 番にすると最後に配置されるので、メニューバーの下・タブの上に入る
        Controls.SetChildIndex(_definitionBar, 0);

        _tabs.SelectedIndexChanged += (_, _) => ActivateCurrent();
        _state.TabRequested += (_, tab) => ShowTab(tab);
        _state.DefinitionsChanged += (_, _) => RefreshDefinitionBar();
        Shown += (_, _) =>
        {
            ActivateCurrent();
            RefreshDefinitionBar();
        };
        SetStatus("進め方: ① 登録 → ④ 手順書を作る → ⑥ 書き出し。各タブの下にある青いボタンで次へ進めます。"
                  + "　最新の仕様の取り込みは、画面上の［⑦ 最新の仕様を公式から取り込む］から。");
    }

    private void BuildMenu()
    {
        var menu = new MenuStrip { Font = UiTheme.BaseFont };

        var file = new ToolStripMenuItem("ファイル(&F)");
        file.DropDownItems.Add("終了(&X)", null, (_, _) => Close());

        var tools = new ToolStripMenuItem("ツール(&T)");
        tools.DropDownItems.Add("最新の仕様を公式から取り込む(&U)　⑦", null, (_, _) => ShowTab(AppTab.Definitions));
        tools.DropDownItems.Add(new ToolStripSeparator());
        tools.DropDownItems.Add("登録データをすべて消して初期状態に戻す(&R)…", null, (_, _) => ResetDatabase());
        tools.DropDownItems.Add(new ToolStripSeparator());
        tools.DropDownItems.Add("接続の確認(&C)", null, (_, _) => CheckConnection());
        tools.DropDownItems.Add("データベースの場所を表示(&D)", null, (_, _) =>
            MessageBox.Show(this,
                "接続文字列:" + Environment.NewLine + _services.Config.ConnectionString + Environment.NewLine
                + Environment.NewLine + "設定の読み込み元:" + Environment.NewLine + _services.Config.SourceDescription,
                "接続情報", MessageBoxButtons.OK, MessageBoxIcon.Information));

        var help = new ToolStripMenuItem("ヘルプ(&H)");
        help.DropDownItems.Add("使い方(&U)", null, (_, _) => ShowUsage());
        help.DropDownItems.Add("Visual Studio のショートカット(&S)", null, (_, _) => ShowShortcuts());
        help.DropDownItems.Add("バージョン情報(&A)", null, (_, _) =>
            MessageBox.Show(this,
                "ソースコード解説手順書ジェネレーター" + Environment.NewLine
                + "指定したフォルダーのソースコードを読み込み、" + Environment.NewLine
                + "ゼロベースの初心者向けに「同じものを作る手順」を自動生成します。" + Environment.NewLine + Environment.NewLine
                + "C# / .NET 10 / Windows フォーム / SQL Server 2022 Express",
                "バージョン情報", MessageBoxButtons.OK, MessageBoxIcon.Information));

        menu.Items.Add(file);
        menu.Items.Add(tools);
        menu.Items.Add(help);
        MainMenuStrip = menu;
        Controls.Add(menu);
    }

    /// <summary>画面の上端に常設する「最新の仕様を取り込む」帯を組み立てる。</summary>
    private void BuildDefinitionBar()
    {
        _definitionButton.Dock = DockStyle.Right;
        _definitionButton.Margin = new Padding(0);
        _definitionButton.Click += (_, _) => ShowTab(AppTab.Definitions);

        var spacer = new Panel { Dock = DockStyle.Right, Width = 8 };

        _definitionLabel.Text = "C# / ASP.NET Core / JavaScript などの最新の仕様を、公式ドキュメントから取り込めます。";

        _definitionBar.Controls.Add(_definitionLabel);
        _definitionBar.Controls.Add(spacer);
        _definitionBar.Controls.Add(_definitionButton);

        var line = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UiTheme.Border };
        _definitionBar.Controls.Add(line);
    }

    /// <summary>帯に出す「いまの定義の件数と最終取得日時」を読み直す。</summary>
    private void RefreshDefinitionBar()
    {
        try
        {
            var keywords = _services.Definitions.GetKeywords().Count;
            var features = _services.Definitions.GetFeatures().Count;
            var lastFetched = _services.Definitions.GetSources()
                .Where(s => s.LastFetchedAt is not null)
                .Select(s => s.LastFetchedAt!.Value)
                .DefaultIfEmpty()
                .Max();

            _definitionLabel.Text = keywords == 0 && features == 0
                ? "最新の仕様（C# / ASP.NET Core / JavaScript など）を公式から取り込めます。まだ一度も取り込んでいません。"
                : $"いまの定義: 語 {keywords} 件 / 機能 {features} 件"
                  + (lastFetched == default ? string.Empty : $"　最終取得: {lastFetched:yyyy-MM-dd HH:mm}")
                  + "　… 公式の更新を取り込むときは右のボタンから。";
        }
        catch (Exception ex)
        {
            _definitionLabel.Text = "定義の件数を読み取れませんでした: " + ex.Message;
        }
    }

    private void BuildTabs()
    {
        AddTab("① ソース登録", new RegisterView(_services, _state));
        AddTab("② ソース閲覧", new SourceBrowserView(_services, _state));
        AddTab("③ 解析結果", new AnalysisView(_services, _state));
        AddTab("④ 手順書を作る", new GenerateView(_services, _state));
        AddTab("⑤ 手順書を読む", new ReaderView(_services, _state));
        AddTab("⑥ 書き出し", new ExportView(_services, _state));
        AddTab("⑦ 定義の更新", new DefinitionView(_services, _state));
    }

    private void AddTab(string title, ViewBase view)
    {
        var page = new TabPage(title) { BackColor = UiTheme.Surface, Padding = new Padding(4) };
        view.StatusChanged += (_, message) => SetStatus(message);
        page.Controls.Add(view);
        page.Tag = view;
        _tabs.TabPages.Add(page);
    }

    /// <summary>
    /// 「次へ進む」ボタンからタブを切り替える。
    /// 同じタブが選ばれている場合は SelectedIndexChanged が起きないので、明示的に読み直す。
    /// </summary>
    private void ShowTab(AppTab tab)
    {
        var index = (int)tab;
        if (index < 0 || index >= _tabs.TabPages.Count)
        {
            return;
        }

        if (_tabs.SelectedIndex == index)
        {
            ActivateCurrent();
        }
        else
        {
            _tabs.SelectedIndex = index;
        }

        if (_tabs.TabPages[index].Tag is ViewBase view)
        {
            view.OnNavigatedTo();
        }
    }

    private void ActivateCurrent()
    {
        if (_tabs.SelectedTab?.Tag is ViewBase view)
        {
            try
            {
                view.OnActivated();
            }
            catch (Exception ex)
            {
                SetStatus("読み込みに失敗しました: " + ex.Message);
            }
        }
    }

    private void SetStatus(string message) => _statusLabel.Text = message;

    /// <summary>
    /// ［ツール］メニューからの全消去。
    /// 実際の処理は ① タブが持っているので、そこへ移動してから同じボタンを押させる。
    /// 消したあとの画面（読み込み結果・一覧）も一緒に片付ける必要があるため。
    /// </summary>
    private void ResetDatabase()
    {
        ShowTab(AppTab.Register);
        if (_tabs.TabPages[(int)AppTab.Register].Tag is RegisterView view)
        {
            view.RequestReset();
        }
    }

    private void CheckConnection()
    {
        if (_services.Database.TryConnect(out var message))
        {
            MessageBox.Show(this, message, "接続の確認", MessageBoxButtons.OK, MessageBoxIcon.Information);
            SetStatus(message);
            return;
        }

        MessageBox.Show(this, "接続できません。" + Environment.NewLine + message, "接続の確認",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void ShowUsage()
    {
        var text = string.Join(Environment.NewLine,
            "【使い方】",
            string.Empty,
            "① ソース登録",
            "　解説したいプログラムのフォルダーを選び、[読み込んで解析] を押します。",
            "　一覧で内容を確認したら [データベースへ登録] を押します。",
            "　bin / obj などは既定で読み飛ばします（自動生成物を見たい場合はチェックを入れてください）。",
            string.Empty,
            "② ソース閲覧",
            "　登録したファイルの本文と、クラス・メソッドの構造を確認できます。",
            "　黄色い行は「Visual Studio が自動生成するファイル」です。",
            string.Empty,
            "③ 解析結果",
            "　どのファイルがどのファイルを使っているか（依存関係）と、作る順番を確認できます。",
            string.Empty,
            "④ 手順書を作る",
            "　オプションを選んで [手順書を生成する] を押すと、章立てされた手順書ができます。",
            string.Empty,
            "⑤ 手順書を読む",
            "　1 手順ずつ、Visual Studio の操作・コード・解説・確認・つまずきを確認できます。",
            string.Empty,
            "⑥ 書き出し",
            "　Markdown / HTML / テキストで保存します。HTML は進捗チェックが付きます。",
            string.Empty,
            "⑦ 定義の更新",
            "　C# / ASP.NET Core / JavaScript / Node.js / React / Vue の定義を、それぞれの公式から取り込みます。",
            "　［公式から取得して差分を確認］→ 内容を見てから［差分を反映する］の 2 段階です。");

        MessageBox.Show(this, text, "使い方", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowShortcuts()
    {
        var lines = VisualStudioGuide.Shortcuts().Select(s => $"{s.Key,-14} {s.Meaning}");
        MessageBox.Show(this, string.Join(Environment.NewLine, lines),
            "Visual Studio のショートカット", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
