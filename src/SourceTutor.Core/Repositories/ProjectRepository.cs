using Microsoft.Data.SqlClient;
using SourceTutor.Core.Data;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Repositories;

/// <summary>
/// 取り込んだソースツリー（プロジェクト・ファイル・構造・依存）の読み書き。
/// 保存は 1 トランザクションで行い、途中で失敗したら何も残さない。
/// </summary>
public sealed class ProjectRepository
{
    private readonly SqlDatabase _database;

    public ProjectRepository(SqlDatabase database)
    {
        _database = database;
    }

    /// <summary>relative_path の列幅（UNIQUE 制約のキー長に収まる上限）。</summary>
    internal const int MaxRelativePathLength = 800;

    /// <summary>解析結果をまとめて登録する。戻り値は付与された project_id。</summary>
    public int Save(AnalysisResult analysis, string projectName, string? note = null)
    {
        ArgumentNullException.ThrowIfNull(analysis);

        // パスだけは切り詰めるとファイルを取り違えるので、保存前に分かりやすく知らせる
        var tooLong = analysis.Files
            .Where(f => f.RelativePath.Length > MaxRelativePathLength)
            .Select(f => f.RelativePath)
            .ToList();
        if (tooLong.Count > 0)
        {
            throw new InvalidOperationException(
                $"相対パスが長すぎるファイルが {tooLong.Count} 件あります（上限 {MaxRelativePathLength} 文字）。"
                + Environment.NewLine
                + "対象フォルダーをより深い階層（プロジェクトのフォルダーなど）に変えて読み込み直してください。"
                + Environment.NewLine
                + string.Join(Environment.NewLine, tooLong.Take(3)));
        }

        return _database.RunInTransaction((connection, transaction) =>
        {
            var projectId = SqlDatabase.ExecuteScalar<int>(connection, transaction,
                """
                SET NOCOUNT ON;
                INSERT INTO dbo.t_project
                    (project_name, root_path, note, detected_kind, file_count, total_lines, total_bytes, scanned_at)
                VALUES
                    (@name, @root, @note, @kind, @fileCount, @totalLines, @totalBytes, SYSDATETIME());
                SELECT CAST(SCOPE_IDENTITY() AS int);
                """,
                new
                {
                    // 列幅を超えた値で登録全体が失敗しないように、表示用の項目は切り詰めて入れる
                    name = Truncate(projectName, 200),
                    root = Truncate(analysis.RootPath, 1000),
                    note = Truncate(note, 1000),
                    kind = Truncate(analysis.DetectedKind, 300),
                    fileCount = analysis.Files.Count,
                    totalLines = analysis.Files.Sum(f => f.LineCount),
                    totalBytes = analysis.Files.Sum(f => f.ByteSize),
                });

            var idByPath = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var file in analysis.Files)
            {
                var fileId = SqlDatabase.ExecuteScalar<int>(connection, transaction,
                    """
                    SET NOCOUNT ON;
                    INSERT INTO dbo.t_source_file
                        (project_id, relative_path, file_name, extension, language, file_role, is_ide_generated,
                         ide_reason, owning_project, line_count, byte_size, sha256, content, teach_order, layer, summary)
                    VALUES
                        (@projectId, @relativePath, @fileName, @extension, @language, @role, @isGenerated,
                         @ideReason, @owningProject, @lineCount, @byteSize, @sha256, @content, @teachOrder, @layer, @summary);
                    SELECT CAST(SCOPE_IDENTITY() AS int);
                    """,
                    new
                    {
                        projectId,
                        relativePath = file.RelativePath,
                        fileName = Truncate(file.FileName, 400),
                        extension = Truncate(file.Extension, 40),
                        language = file.Language.ToString(),
                        role = file.Role.ToString(),
                        isGenerated = file.IsIdeGenerated,
                        ideReason = Truncate(file.IdeReason, 400),
                        owningProject = Truncate(file.OwningProject, 400),
                        lineCount = file.LineCount,
                        byteSize = file.ByteSize,
                        sha256 = file.Sha256,
                        content = file.Content,
                        teachOrder = file.TeachOrder,
                        layer = file.Layer.ToString(),
                        summary = Truncate(file.Summary, 1000),
                    });

                file.SourceFileId = fileId;
                file.ProjectId = projectId;
                idByPath[file.RelativePath] = fileId;

                foreach (var element in file.Elements)
                {
                    InsertElement(connection, transaction, fileId, element, null);
                }
            }

            foreach (var dependency in analysis.Dependencies)
            {
                if (!idByPath.TryGetValue(dependency.FromPath, out var fromId))
                {
                    continue;
                }

                int? toId = dependency.ToPath is not null && idByPath.TryGetValue(dependency.ToPath, out var found)
                    ? found
                    : null;

                SqlDatabase.Execute(connection, transaction,
                    """
                    SET NOCOUNT ON;
                    INSERT INTO dbo.t_file_dependency (project_id, from_file_id, to_file_id, dependency_kind, detail)
                    VALUES (@projectId, @fromId, @toId, @kind, @detail);
                    """,
                    new
                    {
                        projectId,
                        fromId,
                        toId,
                        kind = dependency.Kind.ToString(),
                        detail = Truncate(dependency.Detail, 400),
                    });
            }

            foreach (var project in analysis.Projects)
            {
                foreach (var package in project.Packages)
                {
                    SqlDatabase.Execute(connection, transaction,
                        """
                        SET NOCOUNT ON;
                        INSERT INTO dbo.t_project_package (project_id, owning_project, package_id, package_version, purpose)
                        VALUES (@projectId, @owningProject, @packageId, @version, @purpose);
                        """,
                        new
                        {
                            projectId,
                            owningProject = Truncate(project.Name, 400),
                            packageId = Truncate(package.PackageId, 200),
                            version = Truncate(package.Version, 60),
                            purpose = Truncate(package.Purpose, 600),
                        });
                }
            }

            foreach (var log in analysis.Logs)
            {
                SqlDatabase.Execute(connection, transaction,
                    """
                    SET NOCOUNT ON;
                    INSERT INTO dbo.t_scan_log (project_id, log_level, category, message)
                    VALUES (@projectId, @level, @category, @message);
                    """,
                    new
                    {
                        projectId,
                        level = Truncate(log.Level, 20),
                        category = Truncate(log.Category, 60),
                        message = Truncate(log.Message, 2000) ?? string.Empty,
                    });
            }

            return projectId;
        });
    }

    private static void InsertElement(SqlConnection connection, SqlTransaction transaction, int fileId,
        CodeElementNode element, int? parentId)
    {
        var id = SqlDatabase.ExecuteScalar<int>(connection, transaction,
            """
            SET NOCOUNT ON;
            INSERT INTO dbo.t_code_element
                (source_file_id, parent_id, element_kind, element_name, signature, modifiers, base_types,
                 start_line, end_line, depth, doc_comment, explanation)
            VALUES
                (@fileId, @parentId, @kind, @name, @signature, @modifiers, @baseTypes,
                 @startLine, @endLine, @depth, @docComment, @explanation);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """,
            new
            {
                fileId,
                parentId,
                kind = element.Kind.ToString(),
                name = Truncate(element.Name, 300) ?? string.Empty,
                signature = Truncate(element.Signature, 1000),
                modifiers = Truncate(element.Modifiers, 200),
                baseTypes = Truncate(element.BaseTypes, 400),
                startLine = element.StartLine,
                endLine = element.EndLine,
                depth = element.Depth,
                docComment = Truncate(element.DocComment, 2000),
                explanation = element.Explanation,
            });

        element.CodeElementId = id;
        element.SourceFileId = fileId;
        element.ParentId = parentId;

        foreach (var child in element.Children)
        {
            InsertElement(connection, transaction, fileId, child, id);
        }
    }

    public List<SourceProject> ListProjects() =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT project_id, project_name, root_path, note, detected_kind, file_count, total_lines, total_bytes,
                   scanned_at, created_at
            FROM dbo.t_project
            ORDER BY project_id DESC;
            """,
            MapProject);

    public SourceProject? GetProject(int projectId) =>
        _database.QuerySingle(
            """
            SET NOCOUNT ON;
            SELECT project_id, project_name, root_path, note, detected_kind, file_count, total_lines, total_bytes,
                   scanned_at, created_at
            FROM dbo.t_project WHERE project_id = @projectId;
            """,
            MapProject, new { projectId });

    /// <summary>ファイル一覧。includeContent を false にすると本文を読まない（一覧表示用）。</summary>
    public List<SourceFileRecord> GetFiles(int projectId, bool includeContent = false)
    {
        var contentColumn = includeContent ? "content" : "CAST(NULL AS nvarchar(max)) AS content";
        return _database.Query(
            $"""
             SET NOCOUNT ON;
             SELECT source_file_id, project_id, relative_path, file_name, extension, language, file_role,
                    is_ide_generated, ide_reason, owning_project, line_count, byte_size, sha256, {contentColumn},
                    teach_order, layer, summary, registered_at
             FROM dbo.t_source_file
             WHERE project_id = @projectId
             ORDER BY teach_order, relative_path;
             """,
            MapFile, new { projectId });
    }

    public string GetFileContent(int sourceFileId) =>
        _database.ExecuteScalar<string>(
            "SET NOCOUNT ON; SELECT content FROM dbo.t_source_file WHERE source_file_id = @sourceFileId;",
            new { sourceFileId }) ?? string.Empty;

    public List<CodeElementNode> GetElements(int sourceFileId)
    {
        var flat = _database.Query(
            """
            SET NOCOUNT ON;
            SELECT code_element_id, source_file_id, parent_id, element_kind, element_name, signature, modifiers,
                   base_types, start_line, end_line, depth, doc_comment, explanation
            FROM dbo.t_code_element
            WHERE source_file_id = @sourceFileId
            ORDER BY start_line, code_element_id;
            """,
            reader => new CodeElementNode
            {
                CodeElementId = SqlDatabase.GetInt32(reader, "code_element_id"),
                SourceFileId = SqlDatabase.GetInt32(reader, "source_file_id"),
                ParentId = SqlDatabase.GetNullableInt32(reader, "parent_id"),
                Kind = ParseEnum(SqlDatabase.GetString(reader, "element_kind"), CodeElementKind.Class),
                Name = SqlDatabase.GetString(reader, "element_name"),
                Signature = SqlDatabase.GetNullableString(reader, "signature"),
                Modifiers = SqlDatabase.GetNullableString(reader, "modifiers"),
                BaseTypes = SqlDatabase.GetNullableString(reader, "base_types"),
                StartLine = SqlDatabase.GetInt32(reader, "start_line"),
                EndLine = SqlDatabase.GetInt32(reader, "end_line"),
                Depth = SqlDatabase.GetInt32(reader, "depth"),
                DocComment = SqlDatabase.GetNullableString(reader, "doc_comment"),
                Explanation = SqlDatabase.GetNullableString(reader, "explanation"),
            }, new { sourceFileId });

        // 親子関係を組み立て直す
        var byId = flat.ToDictionary(e => e.CodeElementId);
        var roots = new List<CodeElementNode>();
        foreach (var element in flat)
        {
            if (element.ParentId is int parentId && byId.TryGetValue(parentId, out var parent))
            {
                parent.Children.Add(element);
                continue;
            }

            roots.Add(element);
        }

        return roots;
    }

    public List<FileDependency> GetDependencies(int projectId) =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT d.file_dependency_id, d.project_id, d.from_file_id, d.to_file_id, d.dependency_kind, d.detail,
                   f.relative_path AS from_path, t.relative_path AS to_path
            FROM dbo.t_file_dependency d
            JOIN dbo.t_source_file f ON f.source_file_id = d.from_file_id
            LEFT JOIN dbo.t_source_file t ON t.source_file_id = d.to_file_id
            WHERE d.project_id = @projectId
            ORDER BY from_path, to_path;
            """,
            reader => new FileDependency
            {
                FileDependencyId = SqlDatabase.GetInt32(reader, "file_dependency_id"),
                ProjectId = SqlDatabase.GetInt32(reader, "project_id"),
                FromFileId = SqlDatabase.GetInt32(reader, "from_file_id"),
                ToFileId = SqlDatabase.GetNullableInt32(reader, "to_file_id"),
                Kind = ParseEnum(SqlDatabase.GetString(reader, "dependency_kind"), DependencyKind.TypeReference),
                Detail = SqlDatabase.GetNullableString(reader, "detail"),
                FromPath = SqlDatabase.GetString(reader, "from_path"),
                ToPath = SqlDatabase.GetNullableString(reader, "to_path"),
            }, new { projectId });

    public List<PackageReferenceInfo> GetPackages(int projectId) =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT project_package_id, project_id, owning_project, package_id, package_version, purpose
            FROM dbo.t_project_package
            WHERE project_id = @projectId
            ORDER BY owning_project, package_id;
            """,
            reader => new PackageReferenceInfo
            {
                ProjectPackageId = SqlDatabase.GetInt32(reader, "project_package_id"),
                ProjectId = SqlDatabase.GetInt32(reader, "project_id"),
                OwningProject = SqlDatabase.GetString(reader, "owning_project"),
                PackageId = SqlDatabase.GetString(reader, "package_id"),
                Version = SqlDatabase.GetNullableString(reader, "package_version"),
                Purpose = SqlDatabase.GetNullableString(reader, "purpose"),
            }, new { projectId });

    public List<ScanLogEntry> GetLogs(int projectId, int maxRows = 500) =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT TOP (@maxRows) scan_log_id, project_id, logged_at, log_level, category, message
            FROM dbo.t_scan_log
            WHERE project_id = @projectId
            ORDER BY scan_log_id;
            """,
            reader => new ScanLogEntry
            {
                ScanLogId = SqlDatabase.GetInt32(reader, "scan_log_id"),
                ProjectId = SqlDatabase.GetNullableInt32(reader, "project_id"),
                LoggedAt = SqlDatabase.GetDateTime(reader, "logged_at"),
                Level = SqlDatabase.GetString(reader, "log_level"),
                Category = SqlDatabase.GetString(reader, "category"),
                Message = SqlDatabase.GetString(reader, "message"),
            }, new { projectId, maxRows });

    public int DeleteProject(int projectId) =>
        // SET NOCOUNT ON を付けると ExecuteNonQuery が -1 を返して件数が分からなくなるので、ここでは付けない
        _database.Execute("DELETE FROM dbo.t_project WHERE project_id = @projectId;",
            new { projectId });

    public void UpdateNote(int projectId, string? note) =>
        _database.Execute("SET NOCOUNT ON; UPDATE dbo.t_project SET note = @note WHERE project_id = @projectId;",
            new { projectId, note });

    private static SourceProject MapProject(SqlDataReader reader) => new()
    {
        ProjectId = SqlDatabase.GetInt32(reader, "project_id"),
        ProjectName = SqlDatabase.GetString(reader, "project_name"),
        RootPath = SqlDatabase.GetString(reader, "root_path"),
        Note = SqlDatabase.GetNullableString(reader, "note"),
        DetectedKind = SqlDatabase.GetNullableString(reader, "detected_kind"),
        FileCount = SqlDatabase.GetInt32(reader, "file_count"),
        TotalLines = SqlDatabase.GetInt32(reader, "total_lines"),
        TotalBytes = SqlDatabase.GetInt64(reader, "total_bytes"),
        ScannedAt = SqlDatabase.GetDateTime(reader, "scanned_at"),
        CreatedAt = SqlDatabase.GetDateTime(reader, "created_at"),
    };

    private static SourceFileRecord MapFile(SqlDataReader reader) => new()
    {
        SourceFileId = SqlDatabase.GetInt32(reader, "source_file_id"),
        ProjectId = SqlDatabase.GetInt32(reader, "project_id"),
        RelativePath = SqlDatabase.GetString(reader, "relative_path"),
        FileName = SqlDatabase.GetString(reader, "file_name"),
        Extension = SqlDatabase.GetString(reader, "extension"),
        Language = ParseEnum(SqlDatabase.GetString(reader, "language"), LanguageKind.Unknown),
        Role = ParseEnum(SqlDatabase.GetString(reader, "file_role"), FileRole.Unknown),
        IsIdeGenerated = SqlDatabase.GetBoolean(reader, "is_ide_generated"),
        IdeReason = SqlDatabase.GetNullableString(reader, "ide_reason"),
        OwningProject = SqlDatabase.GetNullableString(reader, "owning_project"),
        LineCount = SqlDatabase.GetInt32(reader, "line_count"),
        ByteSize = SqlDatabase.GetInt64(reader, "byte_size"),
        Sha256 = SqlDatabase.GetNullableString(reader, "sha256"),
        Content = SqlDatabase.GetNullableString(reader, "content") ?? string.Empty,
        TeachOrder = SqlDatabase.GetInt32(reader, "teach_order"),
        Layer = ParseEnum(SqlDatabase.GetString(reader, "layer"), CodeLayer.Other),
        Summary = SqlDatabase.GetNullableString(reader, "summary"),
        RegisteredAt = SqlDatabase.GetDateTime(reader, "registered_at"),
    };

    internal static T ParseEnum<T>(string? text, T fallback) where T : struct, Enum =>
        Enum.TryParse<T>(text, out var value) ? value : fallback;

    private static string? Truncate(string? text, int maxLength) =>
        text is null ? null : text.Length <= maxLength ? text : text[..maxLength];
}
