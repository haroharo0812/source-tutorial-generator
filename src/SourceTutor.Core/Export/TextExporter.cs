using System.Text;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Export;

/// <summary>手順書をプレーンテキストに書き出す。印刷やメール添付など、装飾が不要なとき用。</summary>
public static class TextExporter
{
    private const int LineWidth = 78;

    public static string Export(TutorialDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var builder = new StringBuilder();

        builder.AppendLine(new string('=', LineWidth));
        builder.AppendLine(document.Title);
        if (!string.IsNullOrWhiteSpace(document.Subtitle))
        {
            builder.AppendLine(document.Subtitle);
        }

        builder.AppendLine($"生成日時 {document.GeneratedAt:yyyy-MM-dd HH:mm}　"
                           + $"{document.ChapterCount} 章 / {document.StepCount} 手順");
        builder.AppendLine(new string('=', LineWidth));
        builder.AppendLine();

        builder.AppendLine("【目次】");
        foreach (var (chapterNo, title, stepCount) in document.Chapters)
        {
            builder.AppendLine($"  {title}（{stepCount} 手順）");
            foreach (var step in document.Steps.Where(s => s.ChapterNo == chapterNo))
            {
                builder.AppendLine($"      {step.StepLabel} {step.Title}{(step.IsIdeGenerated ? " [自動生成]" : string.Empty)}");
            }
        }

        builder.AppendLine();

        var currentChapter = -1;
        foreach (var step in document.Steps.OrderBy(s => s.StepNo))
        {
            if (step.ChapterNo != currentChapter)
            {
                currentChapter = step.ChapterNo;
                builder.AppendLine();
                builder.AppendLine(new string('=', LineWidth));
                builder.AppendLine(step.ChapterTitle);
                builder.AppendLine(new string('=', LineWidth));
            }

            builder.AppendLine();
            builder.AppendLine(new string('-', LineWidth));
            builder.AppendLine($"{step.StepLabel}　{step.Title}"
                               + (step.IsIdeGenerated ? "　[自動生成／手で作らない]" : string.Empty));
            builder.AppendLine(new string('-', LineWidth));

            if (!string.IsNullOrWhiteSpace(step.Goal))
            {
                builder.AppendLine($"[ねらい] {step.Goal}");
            }

            if (!string.IsNullOrWhiteSpace(step.TargetPath))
            {
                builder.AppendLine($"[対象ファイル] {step.TargetPath}");
            }

            if (!string.IsNullOrWhiteSpace(step.Body))
            {
                builder.AppendLine();
                builder.AppendLine(step.Body);
            }

            if (step.IdeOperations.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine($"[{step.OperationsTitle}]");
                var number = 0;
                foreach (var operation in step.IdeOperations)
                {
                    if (operation.StartsWith('―') || operation.StartsWith('※') || operation.StartsWith('　'))
                    {
                        builder.AppendLine($"      {operation}");
                        continue;
                    }

                    builder.AppendLine($"  {++number,2}) {operation}");
                }
            }

            if (!string.IsNullOrWhiteSpace(step.CodeBlock))
            {
                builder.AppendLine();
                builder.AppendLine($"[入力するコード] ({step.CodeLanguage})");
                var number = 0;
                foreach (var line in step.CodeBlock.Replace("\r\n", "\n").TrimEnd().Split('\n'))
                {
                    builder.AppendLine($"{++number,5}: {line}");
                }
            }

            if (!string.IsNullOrWhiteSpace(step.Explanation))
            {
                builder.AppendLine();
                builder.AppendLine("[コードの解説]");
                builder.AppendLine(step.Explanation);
            }

            if (step.CheckPoints.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("[確認]");
                foreach (var check in step.CheckPoints)
                {
                    builder.AppendLine($"  □ {check}");
                }
            }

            if (step.Pitfalls.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("[つまずきやすい点]");
                foreach (var pitfall in step.Pitfalls)
                {
                    builder.AppendLine($"  ! {pitfall}");
                }
            }

            builder.AppendLine();
        }

        if (document.Terms.Count > 0)
        {
            builder.AppendLine(new string('=', LineWidth));
            builder.AppendLine("付録　用語一覧");
            builder.AppendLine(new string('=', LineWidth));
            foreach (var term in document.Terms.OrderBy(t => t.Term, StringComparer.Ordinal))
            {
                builder.AppendLine($"● {term.Term}（{term.Category}）");
                builder.AppendLine($"    {term.Description}");
            }
        }

        return builder.ToString();
    }
}
