using System.Text;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Export;

/// <summary>手順書を Markdown に書き出す。GitHub や VS Code でそのまま読める形にする。</summary>
public static class MarkdownExporter
{
    public static string Export(TutorialDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var builder = new StringBuilder();

        builder.AppendLine($"# {document.Title}");
        builder.AppendLine();
        if (!string.IsNullOrWhiteSpace(document.Subtitle))
        {
            builder.AppendLine($"> {document.Subtitle}");
            builder.AppendLine();
        }

        builder.AppendLine($"- 生成日時: {document.GeneratedAt:yyyy-MM-dd HH:mm}");
        builder.AppendLine($"- 章: {document.ChapterCount} 章 / 手順: {document.StepCount} 件");
        builder.AppendLine();
        builder.AppendLine("---");
        builder.AppendLine();

        // 目次
        builder.AppendLine("## 目次");
        builder.AppendLine();
        foreach (var (chapterNo, title, _) in document.Chapters)
        {
            builder.AppendLine($"- **{title}**");
            foreach (var step in document.Steps.Where(s => s.ChapterNo == chapterNo))
            {
                var mark = step.IsIdeGenerated ? " 〔自動生成〕" : string.Empty;
                builder.AppendLine($"    - {step.StepLabel}　{step.Title}{mark}");
            }
        }

        builder.AppendLine();
        builder.AppendLine("---");
        builder.AppendLine();

        var currentChapter = -1;
        foreach (var step in document.Steps.OrderBy(s => s.StepNo))
        {
            if (step.ChapterNo != currentChapter)
            {
                currentChapter = step.ChapterNo;
                builder.AppendLine($"## {step.ChapterTitle}");
                builder.AppendLine();
            }

            AppendStep(builder, step);
        }

        if (document.Terms.Count > 0)
        {
            builder.AppendLine("---");
            builder.AppendLine();
            builder.AppendLine("## 付録　用語一覧（五十音・アルファベット順）");
            builder.AppendLine();
            builder.AppendLine("| 用語 | 分類 | 説明 |");
            builder.AppendLine("| --- | --- | --- |");
            foreach (var term in document.Terms.OrderBy(t => t.Term, StringComparer.Ordinal))
            {
                builder.AppendLine($"| {Escape(term.Term)} | {Escape(term.Category)} | {Escape(term.Description)} |");
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static void AppendStep(StringBuilder builder, TutorialStep step)
    {
        var mark = step.IsIdeGenerated ? "　〔このファイルは自動生成／手で作らない〕" : string.Empty;
        builder.AppendLine($"### {step.StepLabel}　{step.Title}{mark}");
        builder.AppendLine();

        if (!string.IsNullOrWhiteSpace(step.Goal))
        {
            builder.AppendLine($"**ねらい**　{step.Goal}");
            builder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(step.TargetPath))
        {
            builder.AppendLine($"**対象ファイル**　`{step.TargetPath}`");
            builder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(step.Body))
        {
            builder.AppendLine(step.Body);
            builder.AppendLine();
        }

        if (step.IdeOperations.Count > 0)
        {
            builder.AppendLine($"**{step.OperationsTitle}**");
            builder.AppendLine();
            var number = 0;
            foreach (var operation in step.IdeOperations)
            {
                if (operation.StartsWith('―') || operation.StartsWith('※') || operation.StartsWith('　'))
                {
                    builder.AppendLine($"    {operation}");
                    continue;
                }

                builder.AppendLine($"{++number}. {operation}");
            }

            builder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(step.CodeBlock))
        {
            builder.AppendLine("**入力するコード**");
            builder.AppendLine();
            builder.AppendLine($"```{step.CodeLanguage ?? "text"}");
            builder.AppendLine(step.CodeBlock.TrimEnd());
            builder.AppendLine("```");
            builder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(step.Explanation))
        {
            builder.AppendLine("**コードの解説**");
            builder.AppendLine();
            builder.AppendLine(step.Explanation);
            builder.AppendLine();
        }

        if (step.CheckPoints.Count > 0)
        {
            builder.AppendLine("**確認**");
            builder.AppendLine();
            foreach (var check in step.CheckPoints)
            {
                builder.AppendLine($"- [ ] {check}");
            }

            builder.AppendLine();
        }

        if (step.Pitfalls.Count > 0)
        {
            builder.AppendLine("**つまずきやすい点**");
            builder.AppendLine();
            foreach (var pitfall in step.Pitfalls)
            {
                builder.AppendLine($"- {pitfall}");
            }

            builder.AppendLine();
        }

        builder.AppendLine();
    }

    private static string Escape(string text) =>
        text.Replace("|", "\\|").Replace("\r", string.Empty).Replace("\n", " ");
}
