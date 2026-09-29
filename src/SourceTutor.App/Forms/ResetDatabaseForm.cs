using System.Text;
using SourceTutor.Core.Services;

namespace SourceTutor.App.Forms;

/// <summary>
/// 「登録したデータを全部消して初期状態に戻す」ときの確認画面。
///
/// 元に戻せない操作なので、
///   ・いま何件入っているか
///   ・何が消えて、何が残るか
/// を数字で見せてから実行する。⑦ で取り込んだ定義を残すかどうかは選べるようにしている
/// （取り直すには通信と時間がかかるため、既定は「残す」）。
/// </summary>
internal sealed class ResetDatabaseForm : Form
{
    private readonly CheckBox _includeDefinitions = new()
    {
        AutoSize = true,
        Font = UiTheme.BaseFont,
    };

    private readonly CheckBox _understand = new()
    {
        Text = "元に戻せないことを理解しました（バックアップは取りません）",
        AutoSize = true,
        Font = UiTheme.BoldFont,
        ForeColor = UiTheme.WarnFore,
    };

    private readonly Button _run = UiTheme.PrimaryButton("すべて消して初期状態に戻す", 230);
    private readonly Button _cancel = UiTheme.SecondaryButton("キャンセル", 120);

    public ResetDatabaseForm(DatabaseContents contents)
    {
        Text = "登録データの全消去";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(660, 480);
        Font = UiTheme.BaseFont;
        BackColor = UiTheme.Surface;
        UiTheme.ApplyAppIcon(this);

        _includeDefinitions.Text =
            $"⑦ で公式から取り込んだ定義も消す（語 {contents.Keywords} 件 / 機能 {contents.Features} 件）";

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(16),
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(UiTheme.Heading("データベースを最初の状態に戻します"), 0, 0);

        var detail = UiTheme.ReadOnlyBox(multiline: true);
        detail.Dock = DockStyle.Fill;
        detail.Text = BuildDetail(contents);
        // 開いた直後に本文が全選択されて青く見えないように、入力の順番から外す
        detail.TabStop = false;
        root.Controls.Add(detail, 0, 1);

        root.Controls.Add(_includeDefinitions, 0, 2);
        root.Controls.Add(_understand, 0, 3);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0),
        };
        buttons.Controls.Add(_run);
        buttons.Controls.Add(_cancel);
        root.Controls.Add(buttons, 0, 4);

        Controls.Add(root);

        _run.Enabled = false;
        _understand.CheckedChanged += (_, _) => _run.Enabled = _understand.Checked;
        _run.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        AcceptButton = _cancel;
        CancelButton = _cancel;
        Shown += (_, _) => _understand.Focus();
    }

    /// <summary>⑦ で取り込んだ定義も消すか。</summary>
    public bool IncludeDefinitions => _includeDefinitions.Checked;

    private static string BuildDetail(DatabaseContents contents)
    {
        var text = new StringBuilder();
        text.AppendLine("■ 消えるもの（① で登録したソースと、④ で作った手順書）");
        text.AppendLine($"　・登録プロジェクト　　　{contents.Projects,7:N0} 件");
        text.AppendLine($"　・ソースファイル　　　　{contents.Files,7:N0} 件");
        text.AppendLine($"　・解析した構造（型など）{contents.Elements,7:N0} 件");
        text.AppendLine($"　・手順書　　　　　　　　{contents.Tutorials,7:N0} 冊");
        text.AppendLine($"　・手順　　　　　　　　　{contents.Steps,7:N0} 件");
        text.AppendLine($"　・読み込みログ　　　　　{contents.ScanLogs,7:N0} 件");
        text.AppendLine();
        text.AppendLine("■ 残るもの（マスタ。setup-database.ps1 を実行した直後と同じ状態）");
        text.AppendLine("　・スキャン条件などの設定");
        text.AppendLine("　・項目テンプレート（どのテンプレートで追加するか）");
        text.AppendLine("　・用語集の辞書");
        text.AppendLine("　・⑦ の取得元（どの公式ドキュメントから取り込むか）");
        text.AppendLine();
        text.AppendLine("■ 選べるもの");
        text.AppendLine($"　・⑦ で取り込んだ定義（語 {contents.Keywords:N0} 件 / 機能 {contents.Features:N0} 件）");
        text.AppendLine("　　下のチェックを入れると、これも消します。");
        text.AppendLine("　　消した場合は、⑦ の［公式から取得して差分を確認］→［差分を反映する］で入れ直せます");
        text.AppendLine("　　（通信が必要で、17 か所の取得に 1 分ほどかかります）。");
        text.AppendLine();
        text.AppendLine("■ 注意");
        text.AppendLine("　この操作は元に戻せません。バックアップは取りません。");
        text.AppendLine("　すでに書き出した Markdown / HTML のファイルは消えません（DB の中だけを消します）。");
        text.AppendLine("　ID の採番も 1 からに戻ります。");
        return text.ToString();
    }
}
