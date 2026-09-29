using System.Windows.Forms;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Views;

/// <summary>タブの並び。ボタンから「次のタブへ進む」ときに使う。</summary>
internal enum AppTab
{
    Register = 0,
    SourceBrowser = 1,
    Analysis = 2,
    Generate = 3,
    Reader = 4,
    Export = 5,
    Definitions = 6,
}

/// <summary>画面間で共有する状態。どのプロジェクト・どの手順書を見ているかを持つ。</summary>
internal sealed class AppState
{
    /// <summary>登録プロジェクトが増えた／消えた。</summary>
    public event EventHandler? ProjectsChanged;

    /// <summary>手順書が増えた／消えた。</summary>
    public event EventHandler? TutorialsChanged;

    /// <summary>「次へ進む」ボタンからタブの切り替えを頼む。</summary>
    public event EventHandler<AppTab>? TabRequested;

    /// <summary>言語・フレームワークの定義を取り込んだ（画面上端の帯を書き直す）。</summary>
    public event EventHandler? DefinitionsChanged;

    /// <summary>いま選んでいるプロジェクト。</summary>
    public int? ProjectId { get; set; }

    /// <summary>いま選んでいる手順書。</summary>
    public int? TutorialId { get; set; }

    public void NotifyProjectsChanged() => ProjectsChanged?.Invoke(this, EventArgs.Empty);

    public void NotifyTutorialsChanged() => TutorialsChanged?.Invoke(this, EventArgs.Empty);

    public void RequestTab(AppTab tab) => TabRequested?.Invoke(this, tab);

    public void NotifyDefinitionsChanged() => DefinitionsChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>各タブの共通処理。</summary>
internal abstract class ViewBase : UserControl
{
    protected ViewBase(AppServices services, AppState state)
    {
        Services = services;
        State = state;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);
        BackColor = UiTheme.Surface;
        Font = UiTheme.BaseFont;
    }

    protected AppServices Services { get; }
    protected AppState State { get; }

    /// <summary>ステータスバーへ出す文字列。</summary>
    public event EventHandler<string>? StatusChanged;

    /// <summary>タブが表示されたときに呼ばれる。</summary>
    public virtual void OnActivated()
    {
    }

    /// <summary>
    /// 他のタブの「次へ進む」ボタンから移ってきたときに呼ばれる。
    /// 次に押してほしいボタンへフォーカスを当てるために使う。
    /// </summary>
    public virtual void OnNavigatedTo()
    {
    }

    protected void SetStatus(string message) => StatusChanged?.Invoke(this, message);

    /// <summary>指定のタブへ移動する。</summary>
    protected void GoTo(AppTab tab) => State.RequestTab(tab);

    protected void ShowError(string title, Exception ex)
    {
        SetStatus($"エラー: {ex.Message}");
        MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    /// <summary>プロジェクト選択のコンボボックスを作る。</summary>
    protected static ComboBox ProjectSelector() => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 460,
        Font = UiTheme.BaseFont,
        DisplayMember = nameof(ProjectItem.Display),
        ValueMember = nameof(ProjectItem.ProjectId),
    };

    /// <summary>コンボボックスに登録済みプロジェクトを読み込む。選択を保てる場合は保つ。</summary>
    protected void LoadProjects(ComboBox combo)
    {
        var selected = (combo.SelectedItem as ProjectItem)?.ProjectId ?? State.ProjectId;
        combo.BeginUpdate();
        try
        {
            combo.Items.Clear();
            foreach (var project in Services.Projects.ListProjects())
            {
                combo.Items.Add(new ProjectItem(project));
            }

            if (combo.Items.Count == 0)
            {
                return;
            }

            var index = 0;
            for (var i = 0; i < combo.Items.Count; i++)
            {
                if (combo.Items[i] is ProjectItem item && item.ProjectId == selected)
                {
                    index = i;
                    break;
                }
            }

            combo.SelectedIndex = index;
        }
        finally
        {
            combo.EndUpdate();
        }
    }

    /// <summary>コンボボックスの表示用ラッパー。</summary>
    protected sealed class ProjectItem
    {
        public ProjectItem(SourceProject project)
        {
            Project = project;
        }

        public SourceProject Project { get; }
        public int ProjectId => Project.ProjectId;

        public string Display =>
            $"[{Project.ProjectId}] {Project.ProjectName}　（{Project.FileCount} ファイル / {Project.ScannedAt:yyyy-MM-dd HH:mm}）";

        public override string ToString() => Display;
    }
}
