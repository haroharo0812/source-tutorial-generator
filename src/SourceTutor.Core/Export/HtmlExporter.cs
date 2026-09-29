using System.Text;
using System.Text.RegularExpressions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Export;

/// <summary>
/// 手順書を 1 枚の HTML に書き出す。
/// 外部ファイルを読み込まないので、そのままブラウザーで開ける（社内共有もしやすい）。
/// 左に目次、右に本文を出し、キーワード絞り込みと進捗チェックを付ける。
/// </summary>
public static class HtmlExporter
{
    private static readonly Regex UrlRegex = new(@"https?://[^\s、。）\)""']+", RegexOptions.Compiled);

    public static string Export(TutorialDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var builder = new StringBuilder();

        builder.AppendLine("<!DOCTYPE html>");
        builder.AppendLine("<html lang=\"ja\">");
        builder.AppendLine("<head>");
        builder.AppendLine("<meta charset=\"utf-8\">");
        builder.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        builder.AppendLine($"<title>{Html(document.Title)}</title>");
        AppendStyle(builder);
        builder.AppendLine("</head>");
        builder.AppendLine("<body>");

        builder.AppendLine("<header class=\"page-header\">");
        builder.AppendLine($"<h1>{Html(document.Title)}</h1>");
        if (!string.IsNullOrWhiteSpace(document.Subtitle))
        {
            builder.AppendLine($"<p class=\"subtitle\">{Html(document.Subtitle!)}</p>");
        }

        builder.AppendLine("<p class=\"meta\">生成日時 " + Html(document.GeneratedAt.ToString("yyyy-MM-dd HH:mm"))
                           + $" ／ {document.ChapterCount} 章 ／ {document.StepCount} 手順</p>");
        builder.AppendLine("</header>");

        builder.AppendLine("<div class=\"layout\">");

        // 目次
        builder.AppendLine("<nav class=\"toc\">");
        builder.AppendLine("<input type=\"search\" id=\"filter\" placeholder=\"キーワードで絞り込み\">");
        builder.AppendLine("<p class=\"progress\" id=\"progress\"></p>");
        foreach (var (chapterNo, title, _) in document.Chapters)
        {
            builder.AppendLine($"<div class=\"toc-chapter\"><a href=\"#chapter-{chapterNo}\">{Html(title)}</a><ul>");
            foreach (var step in document.Steps.Where(s => s.ChapterNo == chapterNo))
            {
                var cls = step.IsIdeGenerated ? " class=\"generated\"" : string.Empty;
                builder.AppendLine(
                    $"<li{cls}><a href=\"#step-{step.StepNo}\">{Html(step.StepLabel)} {Html(step.Title)}</a></li>");
            }

            builder.AppendLine("</ul></div>");
        }

        builder.AppendLine("</nav>");

        // 本文
        builder.AppendLine("<main class=\"content\">");
        var currentChapter = -1;
        foreach (var step in document.Steps.OrderBy(s => s.StepNo))
        {
            if (step.ChapterNo != currentChapter)
            {
                if (currentChapter >= 0)
                {
                    builder.AppendLine("</section>");
                }

                currentChapter = step.ChapterNo;
                builder.AppendLine($"<section class=\"chapter\" id=\"chapter-{step.ChapterNo}\">");
                builder.AppendLine($"<h2>{Html(step.ChapterTitle)}</h2>");
            }

            AppendStep(builder, step);
        }

        if (currentChapter >= 0)
        {
            builder.AppendLine("</section>");
        }

        if (document.Terms.Count > 0)
        {
            builder.AppendLine("<section class=\"chapter\" id=\"appendix\">");
            builder.AppendLine("<h2>付録　用語一覧</h2>");
            builder.AppendLine("<table class=\"terms\"><thead><tr><th>用語</th><th>分類</th><th>説明</th></tr></thead><tbody>");
            foreach (var term in document.Terms.OrderBy(t => t.Term, StringComparer.Ordinal))
            {
                builder.AppendLine($"<tr><td>{Html(term.Term)}</td><td>{Html(term.Category)}</td>"
                                   + $"<td>{Html(term.Description)}</td></tr>");
            }

            builder.AppendLine("</tbody></table>");
            builder.AppendLine("</section>");
        }

        builder.AppendLine("</main>");
        builder.AppendLine("</div>");
        AppendScript(builder);
        builder.AppendLine("</body>");
        builder.AppendLine("</html>");

        return builder.ToString();
    }

    private static void AppendStep(StringBuilder builder, TutorialStep step)
    {
        var generated = step.IsIdeGenerated ? " generated" : string.Empty;
        builder.AppendLine($"<article class=\"step{generated}\" id=\"step-{step.StepNo}\" data-step=\"{step.StepNo}\">");
        builder.AppendLine("<h3>");
        builder.AppendLine($"<label><input type=\"checkbox\" class=\"done\" data-step=\"{step.StepNo}\"> "
                           + $"<span class=\"label\">{Html(step.StepLabel)}</span> {Html(step.Title)}</label>");
        builder.AppendLine($"<span class=\"kind\">{Html(DescribeKind(step.Kind))}</span>");
        if (step.IsIdeGenerated)
        {
            builder.AppendLine("<span class=\"badge\">自動生成／手で作らない</span>");
        }

        builder.AppendLine("</h3>");

        if (!string.IsNullOrWhiteSpace(step.Goal))
        {
            builder.AppendLine($"<p class=\"goal\"><b>ねらい</b>　{Linkify(step.Goal!)}</p>");
        }

        if (!string.IsNullOrWhiteSpace(step.TargetPath))
        {
            builder.AppendLine($"<p class=\"target\">対象ファイル: <code>{Html(step.TargetPath!)}</code></p>");
        }

        if (!string.IsNullOrWhiteSpace(step.Body))
        {
            builder.AppendLine($"<div class=\"body\">{Paragraphs(step.Body!)}</div>");
        }

        if (step.IdeOperations.Count > 0)
        {
            builder.AppendLine($"<h4>{Linkify(step.OperationsTitle)}</h4>");
            builder.AppendLine("<ol class=\"operations\">");
            foreach (var operation in step.IdeOperations)
            {
                var cls = operation.StartsWith('―') || operation.StartsWith('※') || operation.StartsWith('　')
                    ? " class=\"note\""
                    : string.Empty;
                builder.AppendLine($"<li{cls}>{Linkify(operation)}</li>");
            }

            builder.AppendLine("</ol>");
        }

        if (!string.IsNullOrWhiteSpace(step.CodeBlock))
        {
            var lines = step.CodeBlock.Replace("\r\n", "\n").Split('\n');
            builder.AppendLine($"<h4>入力するコード　<span class=\"lines\">{lines.Length} 行</span></h4>");
            builder.AppendLine("<pre class=\"code\"><code>");
            var number = 0;
            foreach (var line in lines)
            {
                builder.Append($"<span class=\"ln\">{++number,5}</span> {Html(line)}\n");
            }

            builder.AppendLine("</code></pre>");
        }

        if (!string.IsNullOrWhiteSpace(step.Explanation))
        {
            builder.AppendLine("<h4>コードの解説</h4>");
            builder.AppendLine($"<div class=\"explain\">{Paragraphs(step.Explanation!)}</div>");
        }

        if (step.CheckPoints.Count > 0)
        {
            builder.AppendLine("<h4>確認</h4>");
            builder.AppendLine("<ul class=\"checks\">");
            foreach (var check in step.CheckPoints)
            {
                builder.AppendLine($"<li>{Linkify(check)}</li>");
            }

            builder.AppendLine("</ul>");
        }

        if (step.Pitfalls.Count > 0)
        {
            builder.AppendLine("<h4>つまずきやすい点</h4>");
            builder.AppendLine("<ul class=\"pitfalls\">");
            foreach (var pitfall in step.Pitfalls)
            {
                builder.AppendLine($"<li>{Linkify(pitfall)}</li>");
            }

            builder.AppendLine("</ul>");
        }

        builder.AppendLine("</article>");
    }

    private static void AppendStyle(StringBuilder builder)
    {
        builder.AppendLine("<style>");
        builder.AppendLine(":root{--fg:#1f2328;--muted:#6b7280;--line:#d8dee4;--bg:#ffffff;--accent:#0b5394;--code-bg:#f6f8fa;--gen:#8a6d1f;--gen-bg:#fff8e1;}");
        builder.AppendLine("*{box-sizing:border-box;}");
        builder.AppendLine("body{margin:0;font-family:'Yu Gothic UI','Meiryo',sans-serif;color:var(--fg);background:var(--bg);line-height:1.8;}");
        builder.AppendLine(".page-header{padding:24px 32px;border-bottom:2px solid var(--accent);}");
        builder.AppendLine(".page-header h1{margin:0 0 4px;font-size:1.6rem;}");
        builder.AppendLine(".subtitle{margin:0;color:var(--muted);}");
        builder.AppendLine(".meta{margin:8px 0 0;color:var(--muted);font-size:.85rem;}");
        builder.AppendLine(".layout{display:flex;align-items:flex-start;}");
        builder.AppendLine(".toc{width:330px;flex:0 0 330px;position:sticky;top:0;max-height:100vh;overflow:auto;padding:16px;border-right:1px solid var(--line);font-size:.85rem;}");
        builder.AppendLine(".toc input{width:100%;padding:6px 8px;margin-bottom:8px;border:1px solid var(--line);border-radius:4px;}");
        builder.AppendLine(".toc .progress{margin:0 0 8px;color:var(--accent);font-weight:bold;}");
        builder.AppendLine(".toc-chapter>a{display:block;font-weight:bold;color:var(--accent);text-decoration:none;margin-top:10px;}");
        builder.AppendLine(".toc ul{list-style:none;margin:4px 0 0;padding-left:12px;}");
        builder.AppendLine(".toc li{margin:2px 0;}");
        builder.AppendLine(".toc li a{color:var(--fg);text-decoration:none;}");
        builder.AppendLine(".toc li a:hover{text-decoration:underline;}");
        builder.AppendLine(".toc li.generated a{color:var(--gen);}");
        builder.AppendLine(".content{flex:1 1 auto;min-width:0;padding:16px 32px 80px;}");
        builder.AppendLine(".chapter>h2{margin-top:32px;padding:8px 12px;background:var(--accent);color:#fff;border-radius:4px;font-size:1.2rem;}");
        builder.AppendLine(".step{border:1px solid var(--line);border-radius:6px;padding:12px 16px;margin:16px 0;}");
        builder.AppendLine(".step.generated{background:var(--gen-bg);border-color:#e6cf8b;}");
        builder.AppendLine(".step.done{opacity:.55;}");
        builder.AppendLine(".step h3{margin:0 0 8px;font-size:1.05rem;display:flex;flex-wrap:wrap;gap:8px;align-items:center;}");
        builder.AppendLine(".step h3 .label{color:var(--accent);}");
        builder.AppendLine(".step h3 label{cursor:pointer;flex:1 1 auto;}");
        builder.AppendLine(".kind{font-size:.7rem;padding:2px 6px;border:1px solid var(--line);border-radius:10px;color:var(--muted);}");
        builder.AppendLine(".badge{font-size:.7rem;padding:2px 6px;border-radius:10px;background:var(--gen);color:#fff;}");
        builder.AppendLine(".goal{margin:4px 0 8px;}");
        builder.AppendLine(".target{margin:0 0 8px;font-size:.85rem;color:var(--muted);}");
        builder.AppendLine("h4{margin:14px 0 4px;font-size:.95rem;border-left:4px solid var(--accent);padding-left:8px;}");
        builder.AppendLine(".lines{font-weight:normal;color:var(--muted);font-size:.8rem;}");
        builder.AppendLine("ol.operations{margin:4px 0;padding-left:24px;}");
        builder.AppendLine("ol.operations li.note{list-style:none;margin-left:-18px;color:var(--muted);}");
        builder.AppendLine("pre.code{background:var(--code-bg);border:1px solid var(--line);border-radius:4px;padding:10px;overflow:auto;font-size:.82rem;line-height:1.5;max-height:620px;}");
        builder.AppendLine("pre.code .ln{color:#9aa4ae;user-select:none;}");
        builder.AppendLine("code{font-family:Consolas,'Courier New',monospace;}");
        builder.AppendLine(".body,.explain{white-space:pre-wrap;}");
        builder.AppendLine(".explain{background:#fbfcfd;border:1px dashed var(--line);border-radius:4px;padding:8px 12px;font-size:.9rem;}");
        builder.AppendLine("ul.checks li{list-style:'☐ ';}");
        builder.AppendLine("ul.pitfalls li{list-style:'⚠ ';}");
        builder.AppendLine("table.terms{border-collapse:collapse;width:100%;font-size:.85rem;}");
        builder.AppendLine("table.terms th,table.terms td{border:1px solid var(--line);padding:6px 8px;text-align:left;vertical-align:top;}");
        builder.AppendLine("table.terms th{background:var(--code-bg);}");
        builder.AppendLine(".hidden{display:none;}");
        builder.AppendLine("@media print{.toc{display:none;}.content{padding:0;}.step{page-break-inside:avoid;}}");
        builder.AppendLine("@media (max-width:900px){.layout{display:block;}.toc{width:auto;position:static;max-height:none;border-right:none;border-bottom:1px solid var(--line);}}");
        builder.AppendLine("</style>");
    }

    private static void AppendScript(StringBuilder builder)
    {
        builder.AppendLine("<script>");
        builder.AppendLine("(function(){");
        builder.AppendLine("  var steps = Array.prototype.slice.call(document.querySelectorAll('.step'));");
        builder.AppendLine("  var boxes = Array.prototype.slice.call(document.querySelectorAll('input.done'));");
        builder.AppendLine("  var progress = document.getElementById('progress');");
        builder.AppendLine("  var key = 'sourcetutor:' + document.title;");
        builder.AppendLine("  function load(){ try { return JSON.parse(localStorage.getItem(key)) || {}; } catch(e){ return {}; } }");
        builder.AppendLine("  function save(state){ try { localStorage.setItem(key, JSON.stringify(state)); } catch(e){} }");
        builder.AppendLine("  var state = load();");
        builder.AppendLine("  function render(){");
        builder.AppendLine("    var done = 0;");
        builder.AppendLine("    boxes.forEach(function(box){");
        builder.AppendLine("      var checked = !!state[box.dataset.step];");
        builder.AppendLine("      box.checked = checked;");
        builder.AppendLine("      box.closest('.step').classList.toggle('done', checked);");
        builder.AppendLine("      if (checked) { done++; }");
        builder.AppendLine("    });");
        builder.AppendLine("    if (progress) { progress.textContent = '進捗 ' + done + ' / ' + boxes.length; }");
        builder.AppendLine("  }");
        builder.AppendLine("  boxes.forEach(function(box){");
        builder.AppendLine("    box.addEventListener('change', function(){");
        builder.AppendLine("      state[box.dataset.step] = box.checked;");
        builder.AppendLine("      save(state); render();");
        builder.AppendLine("    });");
        builder.AppendLine("  });");
        builder.AppendLine("  render();");
        builder.AppendLine("  var filter = document.getElementById('filter');");
        builder.AppendLine("  if (filter) {");
        builder.AppendLine("    filter.addEventListener('input', function(){");
        builder.AppendLine("      var word = filter.value.trim().toLowerCase();");
        builder.AppendLine("      steps.forEach(function(step){");
        builder.AppendLine("        var hit = word.length === 0 || step.textContent.toLowerCase().indexOf(word) >= 0;");
        builder.AppendLine("        step.classList.toggle('hidden', !hit);");
        builder.AppendLine("      });");
        builder.AppendLine("    });");
        builder.AppendLine("  }");
        builder.AppendLine("})();");
        builder.AppendLine("</script>");
    }

    public static string DescribeKind(StepKind kind) => kind switch
    {
        StepKind.Overview => "概要",
        StepKind.Environment => "環境準備",
        StepKind.CreateSolution => "ソリューション作成",
        StepKind.CreateProject => "プロジェクト作成",
        StepKind.ConfigureProject => "設定確認",
        StepKind.AddPackage => "NuGet",
        StepKind.AddProjectReference => "参照追加",
        StepKind.CreateFolder => "フォルダー作成",
        StepKind.Database => "データベース",
        StepKind.AddFile => "ファイル作成",
        StepKind.IdeGenerated => "自動生成",
        StepKind.Build => "ビルド",
        StepKind.Run => "実行",
        StepKind.Verify => "動作確認",
        StepKind.Troubleshoot => "困ったときは",
        StepKind.Glossary => "用語",
        _ => kind.ToString(),
    };

    internal static string Html(string text) => text
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;");

    /// <summary>本文中の URL をリンクにする（外部リンクは新しいタブで開く）。</summary>
    internal static string Linkify(string text)
    {
        var escaped = Html(text);
        return UrlRegex.Replace(escaped,
            match => $"<a href=\"{match.Value}\" target=\"_blank\" rel=\"noopener\">{match.Value}</a>");
    }

    private static string Paragraphs(string text) => Linkify(text);
}
