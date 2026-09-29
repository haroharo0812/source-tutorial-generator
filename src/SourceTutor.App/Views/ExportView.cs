using System.Diagnostics;
using System.Windows.Forms;
using SourceTutor.Core.Models;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Views;

/// <summary>
/// ⑥手順書を書き出す。
/// Markdown / HTML / テキストの 3 形式で、そのまま配れるファイルにする。
/// </summary>
internal sealed class ExportView : ViewBase
{
    private readonly ComboBox _tutorials = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 520,
        Font = UiTheme.BaseFont,
    };

    private readonly TextBox _folder = new() { Width = 520, Font = UiTheme.BaseFont };
    private readonly CheckBox _markdown = new() { Text = "Markdown（.md）　GitHub や VS Code で読む", AutoSize = true, Checked = true };
    private readonly CheckBox _html = new() { Text = "HTML（.html）　ブラウザーで読む・印刷する（進捗チェック付き）", AutoSize = true, Checked = true };
    private readonly CheckBox _text = new() { Text = "テキスト（.txt）　装飾なし", AutoSize = true };
    private readonly Button _export = UiTheme.PrimaryButton("書き出す", 140);
    private readonly Button _openFolder = UiTheme.SecondaryButton("フォルダーを開く", 140);
    private readonly TextBox _result = UiTheme.ReadOnlyBox(multiline: true);
    private readonly Button _delete = UiTheme.SecondaryButton("この手順書を削除", 150);
    private readonly Button _toGenerate = UiTheme.SecondaryButton("④ 手順書を作る へ戻る", 190);
    private readonly Button _toRegister = UiTheme.SecondaryButton("① ソース登録へ戻る", 170);
    private Panel? _nextBar;

    public ExportView(AppServices services, AppState state) : base(services, state)
    {
        _folder.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "SourceTutor");

        Controls.Add(BuildLayout());
        _nextBar = UiTheme.NextStepBar(
            "形式を選んで［書き出す］を押します。",
            _toGenerate, _toRegister);
        Controls.Add(_nextBar);

        _export.Click += (_, _) => Export();
        _openFolder.Click += (_, _) => OpenFolder();
        _delete.Click += (_, _) => DeleteTutorial();
        _toGenerate.Click += (_, _) => GoTo(AppTab.Generate);
        _toRegister.Click += (_, _) => GoTo(AppTab.Register);
        State.TutorialsChanged += (_, _) => LoadTutorialList();
    }

    public override void OnActivated() => LoadTutorialList();

    public override void OnNavigatedTo()
    {
        _export.Focus();
        SetStatus("書き出し先と形式を確認して［書き出す］を押してください。");
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(UiTheme.Heading("⑥ 手順書を書き出す"), 0, 0);

        var browse = UiTheme.SecondaryButton("参照…", 80);
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog { Description = "書き出し先フォルダー", UseDescriptionForTitle = true };
            if (Directory.Exists(_folder.Text))
            {
                dialog.SelectedPath = _folder.Text;
            }

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _folder.Text = dialog.SelectedPath;
            }
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.Controls.Add(UiTheme.FieldLabel("手順書"), 0, 0);
        grid.Controls.Add(_tutorials, 1, 0);
        grid.Controls.Add(UiTheme.FieldLabel("書き出し先"), 0, 1);
        grid.Controls.Add(_folder, 1, 1);
        grid.Controls.Add(browse, 2, 1);

        var formats = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        formats.Controls.Add(_markdown);
        formats.Controls.Add(_html);
        formats.Controls.Add(_text);
        grid.Controls.Add(UiTheme.FieldLabel("形式"), 0, 2);
        grid.Controls.Add(formats, 1, 2);

        var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        buttons.Controls.Add(_export);
        buttons.Controls.Add(_openFolder);
        buttons.Controls.Add(_delete);
        grid.Controls.Add(buttons, 1, 3);
        grid.SetColumnSpan(buttons, 2);

        var group = UiTheme.Group("書き出しの設定");
        group.Dock = DockStyle.Top;
        group.AutoSize = true;
        group.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        group.Controls.Add(grid);
        root.Controls.Add(group, 0, 1);

        var resultGroup = UiTheme.Group("結果");
        resultGroup.Dock = DockStyle.Fill;
        _result.Dock = DockStyle.Fill;
        _result.Font = UiTheme.CodeFont;
        resultGroup.Controls.Add(_result);
        root.Controls.Add(resultGroup, 0, 2);

        return root;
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
                _export.Enabled = false;
                if (_nextBar is not null)
                {
                    UiTheme.SetGuidance(_nextBar,
                        "手順書がまだありません。［④ 手順書を作る へ戻る］で生成してください。");
                }

                return;
            }

            _export.Enabled = true;
            if (_nextBar is not null)
            {
                UiTheme.SetGuidance(_nextBar, "形式を選んで［書き出す］を押します。");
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

    private void Export()
    {
        if (_tutorials.SelectedItem is not TutorialItem item)
        {
            var answer = MessageBox.Show(this,
                "書き出せる手順書がありません。" + Environment.NewLine
                + "「④ 手順書を作る」で先に手順書を生成してください。" + Environment.NewLine + Environment.NewLine
                + "いま「④ 手順書を作る」へ移動しますか？",
                "書き出し", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer == DialogResult.Yes)
            {
                GoTo(AppTab.Generate);
            }

            return;
        }

        var formats = new List<ExportFormat>();
        if (_markdown.Checked)
        {
            formats.Add(ExportFormat.Markdown);
        }

        if (_html.Checked)
        {
            formats.Add(ExportFormat.Html);
        }

        if (_text.Checked)
        {
            formats.Add(ExportFormat.Text);
        }

        if (formats.Count == 0)
        {
            MessageBox.Show(this, "少なくとも 1 つの形式を選んでください。", "書き出し", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        UseWaitCursor = true;
        try
        {
            var document = Services.TutorialGeneration.Load(item.TutorialId);
            if (document is null)
            {
                MessageBox.Show(this, "手順書が見つかりませんでした。", "書き出し", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var lines = new List<string> { $"{document.Title}", $"{document.ChapterCount} 章 / {document.StepCount} 手順", string.Empty };
            foreach (var format in formats)
            {
                var path = Services.TutorialGeneration.Export(document, format, _folder.Text);
                var size = new FileInfo(path).Length;
                lines.Add($"{format,-8} → {path}　（{size / 1024.0:N1} KB）");
            }

            lines.Add(string.Empty);
            lines.Add("［フォルダーを開く］で、書き出したファイルを確認できます。");
            _result.Text = string.Join(Environment.NewLine, lines);
            SetStatus($"{formats.Count} 形式を書き出しました。");
            if (_nextBar is not null)
            {
                UiTheme.SetGuidance(_nextBar, "書き出しました。［フォルダーを開く］で中身を確認します。");
            }

            _openFolder.Focus();
        }
        catch (Exception ex)
        {
            ShowError("書き出しに失敗しました", ex);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(_folder.Text);
            Process.Start(new ProcessStartInfo(_folder.Text) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowError("フォルダーを開けませんでした", ex);
        }
    }

    private void DeleteTutorial()
    {
        if (_tutorials.SelectedItem is not TutorialItem item)
        {
            return;
        }

        var answer = MessageBox.Show(this, $"手順書 [{item.TutorialId}] を削除します。よろしいですか？",
            "削除の確認", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        try
        {
            Services.TutorialGeneration.Delete(item.TutorialId);
            State.TutorialId = null;
            State.NotifyTutorialsChanged();
            SetStatus($"手順書 {item.TutorialId} を削除しました。");
        }
        catch (Exception ex)
        {
            ShowError("削除に失敗しました", ex);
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
