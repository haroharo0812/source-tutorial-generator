using System.ComponentModel;
using System.Text;
using System.Windows.Forms;

namespace SourceTutor.App.Controls;

/// <summary>
/// 行番号を付けてソースコードを表示する読み取り専用ビューアー。
/// 表示用テキストと元のテキストを別に持ち、コピー時は行番号を外せるようにしている。
/// </summary>
internal sealed class CodeViewer : UserControl
{
    private readonly TextBox _text;
    private readonly CheckBox _showLineNumbers;
    private readonly Label _info;
    private string _source = string.Empty;

    public CodeViewer()
    {
        Dock = DockStyle.Fill;

        _text = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            Font = UiTheme.CodeFont,
            BackColor = System.Drawing.Color.FromArgb(250, 251, 252),
            BorderStyle = BorderStyle.FixedSingle,
        };

        _showLineNumbers = new CheckBox
        {
            Text = "行番号",
            Checked = true,
            AutoSize = true,
            Font = UiTheme.BaseFont,
            Margin = new Padding(8, 4, 8, 4),
        };
        _showLineNumbers.CheckedChanged += (_, _) => Render();

        _info = new Label
        {
            AutoSize = true,
            Font = UiTheme.BaseFont,
            ForeColor = UiTheme.Muted,
            Margin = new Padding(8, 6, 8, 4),
        };

        var copyButton = UiTheme.SecondaryButton("本文をコピー", 110);
        copyButton.Margin = new Padding(4);
        copyButton.Click += (_, _) => CopySource();

        var wrapButton = new CheckBox
        {
            Text = "折り返す",
            AutoSize = true,
            Font = UiTheme.BaseFont,
            Margin = new Padding(8, 4, 8, 4),
        };
        wrapButton.CheckedChanged += (_, _) =>
        {
            _text.WordWrap = wrapButton.Checked;
            _text.ScrollBars = wrapButton.Checked ? ScrollBars.Vertical : ScrollBars.Both;
        };

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(0, 0, 0, 4),
        };
        toolbar.Controls.Add(_showLineNumbers);
        toolbar.Controls.Add(wrapButton);
        toolbar.Controls.Add(copyButton);
        toolbar.Controls.Add(_info);

        Controls.Add(_text);
        Controls.Add(toolbar);
    }

    /// <summary>表示するソース。</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Source
    {
        get => _source;
        set
        {
            _source = value ?? string.Empty;
            Render();
        }
    }

    /// <summary>コードの上に出す補足（ファイル名や役割）。</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Info
    {
        get => _info.Text;
        set => _info.Text = value;
    }

    private void Render()
    {
        if (string.IsNullOrEmpty(_source))
        {
            _text.Text = string.Empty;
            return;
        }

        if (!_showLineNumbers.Checked)
        {
            _text.Text = _source;
            _text.Select(0, 0);
            return;
        }

        var lines = _source.Replace("\r\n", "\n").Split('\n');
        var width = Math.Max(3, lines.Length.ToString().Length);
        var builder = new StringBuilder(_source.Length + lines.Length * (width + 3));
        for (var i = 0; i < lines.Length; i++)
        {
            builder.Append((i + 1).ToString().PadLeft(width));
            builder.Append(": ");
            builder.AppendLine(lines[i]);
        }

        _text.Text = builder.ToString();
        _text.Select(0, 0);
    }

    private void CopySource()
    {
        if (string.IsNullOrEmpty(_source))
        {
            return;
        }

        try
        {
            Clipboard.SetText(_source);
            Info = "本文をクリップボードにコピーしました。";
        }
        catch (Exception ex)
        {
            Info = "コピーに失敗しました: " + ex.Message;
        }
    }
}
