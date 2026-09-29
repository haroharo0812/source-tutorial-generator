using Microsoft.Data.SqlClient;
using SourceTutor.Core.Data;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Repositories;

/// <summary>生成した手順書の保存と読み出し。</summary>
public sealed class TutorialRepository
{
    /// <summary>ide_operation / check_point / pitfalls は 1 行 1 項目でまとめて 1 列に入れる。</summary>
    private const string ListSeparator = "\n";

    private readonly SqlDatabase _database;

    public TutorialRepository(SqlDatabase database)
    {
        _database = database;
    }

    public int Save(TutorialDocument document, int projectId)
    {
        ArgumentNullException.ThrowIfNull(document);

        return _database.RunInTransaction((connection, transaction) =>
        {
            var tutorialId = SqlDatabase.ExecuteScalar<int>(connection, transaction,
                """
                SET NOCOUNT ON;
                INSERT INTO dbo.t_tutorial (project_id, title, subtitle, options_json, step_count, chapter_count, generated_at)
                VALUES (@projectId, @title, @subtitle, @optionsJson, @stepCount, @chapterCount, @generatedAt);
                SELECT CAST(SCOPE_IDENTITY() AS int);
                """,
                new
                {
                    projectId,
                    title = Truncate(document.Title, 500),
                    subtitle = Truncate(document.Subtitle, 600),
                    optionsJson = document.OptionsJson,
                    stepCount = document.StepCount,
                    chapterCount = document.ChapterCount,
                    generatedAt = document.GeneratedAt,
                });

            foreach (var step in document.Steps)
            {
                var stepId = SqlDatabase.ExecuteScalar<int>(connection, transaction,
                    """
                    SET NOCOUNT ON;
                    INSERT INTO dbo.t_tutorial_step
                        (tutorial_id, chapter_no, chapter_title, step_no, step_label, title, step_kind, target_path,
                         source_file_id, is_ide_generated, goal, operations_title, ide_operation, body, code_block,
                         code_language, explanation, check_point, pitfalls)
                    VALUES
                        (@tutorialId, @chapterNo, @chapterTitle, @stepNo, @stepLabel, @title, @stepKind, @targetPath,
                         @sourceFileId, @isGenerated, @goal, @operationsTitle, @ideOperation, @body, @codeBlock,
                         @codeLanguage, @explanation, @checkPoint, @pitfalls);
                    SELECT CAST(SCOPE_IDENTITY() AS int);
                    """,
                    new
                    {
                        tutorialId,
                        chapterNo = step.ChapterNo,
                        chapterTitle = Truncate(step.ChapterTitle, 500),
                        stepNo = step.StepNo,
                        stepLabel = Truncate(step.StepLabel, 40),
                        title = Truncate(step.Title, 400),
                        stepKind = step.Kind.ToString(),
                        targetPath = Truncate(step.TargetPath, 1000),
                        sourceFileId = step.SourceFileId is > 0 ? step.SourceFileId : null,
                        isGenerated = step.IsIdeGenerated,
                        goal = Truncate(step.Goal, 1000),
                        operationsTitle = Truncate(step.OperationsTitle, 60),
                        ideOperation = Join(step.IdeOperations),
                        body = step.Body,
                        codeBlock = step.CodeBlock,
                        codeLanguage = Truncate(step.CodeLanguage, 30),
                        explanation = step.Explanation,
                        checkPoint = Join(step.CheckPoints),
                        pitfalls = Join(step.Pitfalls),
                    });

                step.TutorialStepId = stepId;
                step.TutorialId = tutorialId;
            }

            foreach (var term in document.Terms)
            {
                SqlDatabase.Execute(connection, transaction,
                    """
                    SET NOCOUNT ON;
                    INSERT INTO dbo.t_tutorial_term (tutorial_id, term, category, description)
                    VALUES (@tutorialId, @term, @category, @description);
                    """,
                    new
                    {
                        tutorialId,
                        term = Truncate(term.Term, 120),
                        category = Truncate(term.Category, 40),
                        description = Truncate(term.Description, 1200),
                    });
            }

            document.TutorialId = tutorialId;
            document.ProjectId = projectId;
            return tutorialId;
        });
    }

    public List<TutorialDocument> ListTutorials(int? projectId = null)
    {
        var filter = projectId is null ? string.Empty : "WHERE project_id = @projectId";
        return _database.Query(
            $"""
             SET NOCOUNT ON;
             SELECT tutorial_id, project_id, title, subtitle, options_json, step_count, chapter_count, generated_at
             FROM dbo.t_tutorial
             {filter}
             ORDER BY tutorial_id DESC;
             """,
            reader => new TutorialDocument
            {
                TutorialId = SqlDatabase.GetInt32(reader, "tutorial_id"),
                ProjectId = SqlDatabase.GetInt32(reader, "project_id"),
                Title = SqlDatabase.GetString(reader, "title"),
                Subtitle = SqlDatabase.GetNullableString(reader, "subtitle"),
                OptionsJson = SqlDatabase.GetNullableString(reader, "options_json"),
                GeneratedAt = SqlDatabase.GetDateTime(reader, "generated_at"),
            }, projectId is null ? null : new { projectId });
    }

    /// <summary>手順書 1 冊を、手順と用語ごと読み出す。</summary>
    public TutorialDocument? Load(int tutorialId)
    {
        var document = _database.QuerySingle(
            """
            SET NOCOUNT ON;
            SELECT tutorial_id, project_id, title, subtitle, options_json, step_count, chapter_count, generated_at
            FROM dbo.t_tutorial WHERE tutorial_id = @tutorialId;
            """,
            reader => new TutorialDocument
            {
                TutorialId = SqlDatabase.GetInt32(reader, "tutorial_id"),
                ProjectId = SqlDatabase.GetInt32(reader, "project_id"),
                Title = SqlDatabase.GetString(reader, "title"),
                Subtitle = SqlDatabase.GetNullableString(reader, "subtitle"),
                OptionsJson = SqlDatabase.GetNullableString(reader, "options_json"),
                GeneratedAt = SqlDatabase.GetDateTime(reader, "generated_at"),
            }, new { tutorialId });

        if (document is null)
        {
            return null;
        }

        var steps = _database.Query(
            """
            SET NOCOUNT ON;
            SELECT tutorial_step_id, tutorial_id, chapter_no, chapter_title, step_no, step_label, title, step_kind,
                   target_path, source_file_id, is_ide_generated, goal, operations_title, ide_operation, body,
                   code_block, code_language,
                   explanation, check_point, pitfalls
            FROM dbo.t_tutorial_step
            WHERE tutorial_id = @tutorialId
            ORDER BY step_no;
            """,
            MapStep, new { tutorialId });
        document.Steps.AddRange(steps);

        var terms = _database.Query(
            """
            SET NOCOUNT ON;
            SELECT term, category, description FROM dbo.t_tutorial_term
            WHERE tutorial_id = @tutorialId ORDER BY term;
            """,
            reader => new GlossaryEntry
            {
                Term = SqlDatabase.GetString(reader, "term"),
                Category = SqlDatabase.GetString(reader, "category"),
                Description = SqlDatabase.GetString(reader, "description"),
            }, new { tutorialId });
        document.Terms.AddRange(terms);

        return document;
    }

    public int Delete(int tutorialId) =>
        // SET NOCOUNT ON を付けると ExecuteNonQuery が -1 を返すので、削除件数を返す文には付けない
        _database.Execute("DELETE FROM dbo.t_tutorial WHERE tutorial_id = @tutorialId;",
            new { tutorialId });

    private static TutorialStep MapStep(SqlDataReader reader)
    {
        var step = new TutorialStep
        {
            TutorialStepId = SqlDatabase.GetInt32(reader, "tutorial_step_id"),
            TutorialId = SqlDatabase.GetInt32(reader, "tutorial_id"),
            ChapterNo = SqlDatabase.GetInt32(reader, "chapter_no"),
            ChapterTitle = SqlDatabase.GetString(reader, "chapter_title"),
            StepNo = SqlDatabase.GetInt32(reader, "step_no"),
            StepLabel = SqlDatabase.GetString(reader, "step_label"),
            Title = SqlDatabase.GetString(reader, "title"),
            Kind = ProjectRepository.ParseEnum(SqlDatabase.GetString(reader, "step_kind"), StepKind.Overview),
            TargetPath = SqlDatabase.GetNullableString(reader, "target_path"),
            SourceFileId = SqlDatabase.GetNullableInt32(reader, "source_file_id"),
            IsIdeGenerated = SqlDatabase.GetBoolean(reader, "is_ide_generated"),
            Goal = SqlDatabase.GetNullableString(reader, "goal"),
            Body = SqlDatabase.GetNullableString(reader, "body"),
            CodeBlock = SqlDatabase.GetNullableString(reader, "code_block"),
            CodeLanguage = SqlDatabase.GetNullableString(reader, "code_language"),
            Explanation = SqlDatabase.GetNullableString(reader, "explanation"),
        };

        step.OperationsTitle = SqlDatabase.GetNullableString(reader, "operations_title")
                               ?? TutorialStep.DefaultOperationsTitle;
        step.IdeOperations.AddRange(Split(SqlDatabase.GetNullableString(reader, "ide_operation")));
        step.CheckPoints.AddRange(Split(SqlDatabase.GetNullableString(reader, "check_point")));
        step.Pitfalls.AddRange(Split(SqlDatabase.GetNullableString(reader, "pitfalls")));
        return step;
    }

    /// <summary>列幅を超える値で保存全体が失敗しないように切り詰める。</summary>
    private static string? Truncate(string? text, int maxLength) =>
        text is null ? null : text.Length <= maxLength ? text : text[..maxLength];

    internal static string? Join(IReadOnlyCollection<string> items) =>
        items.Count == 0 ? null : string.Join(ListSeparator, items);

    internal static IEnumerable<string> Split(string? text) =>
        string.IsNullOrEmpty(text)
            ? Array.Empty<string>()
            : text.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
