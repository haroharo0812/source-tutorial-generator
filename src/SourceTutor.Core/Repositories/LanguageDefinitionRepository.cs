using Microsoft.Data.SqlClient;
using SourceTutor.Core.Data;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Repositories;

/// <summary>C# 言語定義（取得元・キーワード・機能・更新履歴）の読み書き。</summary>
public sealed class LanguageDefinitionRepository
{
    private readonly SqlDatabase _database;

    public LanguageDefinitionRepository(SqlDatabase database)
    {
        _database = database;
    }

    public List<DefinitionSource> GetSources(bool onlyEnabled = false)
    {
        var filter = onlyEnabled ? "WHERE is_enabled = 1" : string.Empty;
        return _database.Query(
            $"""
             SET NOCOUNT ON;
             SELECT source_key, tech, title, url, source_kind, is_enabled, remarks,
                    last_fetched_at, last_status, last_content_hash, document_updated_on
             FROM dbo.m_definition_source
             {filter}
             ORDER BY tech, source_key;
             """,
            reader => new DefinitionSource
            {
                SourceKey = SqlDatabase.GetString(reader, "source_key"),
                Title = SqlDatabase.GetString(reader, "title"),
                Url = SqlDatabase.GetString(reader, "url"),
                Kind = ProjectRepository.ParseEnum(SqlDatabase.GetString(reader, "source_kind"),
                    DefinitionSourceKind.Keywords),
                Tech = DefinitionTechNames.Parse(SqlDatabase.GetString(reader, "tech")),
                IsEnabled = SqlDatabase.GetBoolean(reader, "is_enabled"),
                Remarks = SqlDatabase.GetNullableString(reader, "remarks"),
                LastFetchedAt = reader.IsDBNull(reader.GetOrdinal("last_fetched_at"))
                    ? null
                    : SqlDatabase.GetDateTime(reader, "last_fetched_at"),
                LastStatus = SqlDatabase.GetNullableString(reader, "last_status"),
                LastContentHash = SqlDatabase.GetNullableString(reader, "last_content_hash"),
                DocumentUpdatedOn = SqlDatabase.GetNullableString(reader, "document_updated_on"),
            });
    }

    public List<LanguageKeyword> GetKeywords() =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT language_keyword_id, tech, keyword, category, detail, doc_url, source_key, updated_at
            FROM dbo.m_language_keyword
            ORDER BY tech, category, keyword;
            """,
            reader => new LanguageKeyword
            {
                LanguageKeywordId = SqlDatabase.GetInt32(reader, "language_keyword_id"),
                Keyword = SqlDatabase.GetString(reader, "keyword"),
                Category = ProjectRepository.ParseEnum(SqlDatabase.GetString(reader, "category"),
                    KeywordCategory.Reserved),
                Tech = DefinitionTechNames.Parse(SqlDatabase.GetString(reader, "tech")),
                Detail = SqlDatabase.GetNullableString(reader, "detail"),
                DocUrl = SqlDatabase.GetNullableString(reader, "doc_url"),
                SourceKey = SqlDatabase.GetString(reader, "source_key"),
                UpdatedAt = SqlDatabase.GetDateTime(reader, "updated_at"),
            });

    public List<LanguageFeature> GetFeatures() =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT language_feature_id, tech, version, version_label, feature_name, description, doc_url, keywords,
                   source_key, updated_at
            FROM dbo.m_language_feature
            ORDER BY tech, version DESC, feature_name;
            """,
            reader => new LanguageFeature
            {
                LanguageFeatureId = SqlDatabase.GetInt32(reader, "language_feature_id"),
                Tech = DefinitionTechNames.Parse(SqlDatabase.GetString(reader, "tech")),
                Version = SqlDatabase.GetString(reader, "version"),
                VersionLabel = SqlDatabase.GetNullableString(reader, "version_label"),
                FeatureName = SqlDatabase.GetString(reader, "feature_name"),
                Description = SqlDatabase.GetNullableString(reader, "description"),
                DocUrl = SqlDatabase.GetNullableString(reader, "doc_url"),
                Keywords = SqlDatabase.GetNullableString(reader, "keywords"),
                SourceKey = SqlDatabase.GetString(reader, "source_key"),
                UpdatedAt = SqlDatabase.GetDateTime(reader, "updated_at"),
            });

    /// <summary>
    /// 取得できた取得元の分だけを入れ替える。
    /// 取得に失敗した取得元のデータは触らない（通信できないときに定義が消えないようにする）。
    /// </summary>
    public void Replace(IReadOnlyCollection<string> sourceKeys, IReadOnlyCollection<LanguageKeyword> keywords,
        IReadOnlyCollection<LanguageFeature> features)
    {
        if (sourceKeys.Count == 0)
        {
            return;
        }

        _database.RunInTransaction<object?>((connection, transaction) =>
        {
            foreach (var sourceKey in sourceKeys)
            {
                SqlDatabase.Execute(connection, transaction,
                    "DELETE FROM dbo.m_language_keyword WHERE source_key = @sourceKey;", new { sourceKey });
                SqlDatabase.Execute(connection, transaction,
                    "DELETE FROM dbo.m_language_feature WHERE source_key = @sourceKey;", new { sourceKey });
            }

            // 同じ語が複数の取得元から来ることがある（Vue の API ページなど）。
            // 一意制約（技術・分類・語）に合わせて、先に出てきた方を採る
            var uniqueKeywords = keywords
                .Where(k => sourceKeys.Contains(k.SourceKey))
                .GroupBy(k => k.Key, StringComparer.Ordinal)
                .Select(g => g.First());

            foreach (var keyword in uniqueKeywords)
            {
                SqlDatabase.Execute(connection, transaction,
                    """
                    SET NOCOUNT ON;
                    INSERT INTO dbo.m_language_keyword
                        (tech, keyword, category, detail, doc_url, source_key, updated_at)
                    VALUES (@tech, @keyword, @category, @detail, @docUrl, @sourceKey, SYSDATETIME());
                    """,
                    new
                    {
                        tech = keyword.Tech.ToString(),
                        keyword = Truncate(keyword.Keyword, 80),
                        category = keyword.Category.ToString(),
                        detail = Truncate(keyword.Detail, 200),
                        docUrl = Truncate(keyword.DocUrl, 600),
                        sourceKey = keyword.SourceKey,
                    });
            }

            var uniqueFeatures = features
                .Where(f => sourceKeys.Contains(f.SourceKey))
                .GroupBy(f => f.Key, StringComparer.Ordinal)
                .Select(g => g.First());

            foreach (var feature in uniqueFeatures)
            {
                SqlDatabase.Execute(connection, transaction,
                    """
                    SET NOCOUNT ON;
                    INSERT INTO dbo.m_language_feature
                        (tech, version, version_label, feature_name, description, doc_url, keywords, source_key, updated_at)
                    VALUES (@tech, @version, @versionLabel, @featureName, @description, @docUrl, @keywords, @sourceKey, SYSDATETIME());
                    """,
                    new
                    {
                        tech = feature.Tech.ToString(),
                        version = Truncate(feature.Version, 20),
                        versionLabel = Truncate(feature.VersionLabel, 200),
                        featureName = Truncate(feature.FeatureName, 300),
                        description = Truncate(feature.Description, 1200),
                        docUrl = Truncate(feature.DocUrl, 600),
                        keywords = Truncate(feature.Keywords, 400),
                        sourceKey = feature.SourceKey,
                    });
            }

            return null;
        });
    }

    public void UpdateSourceStatus(DefinitionSource source) =>
        _database.Execute(
            """
            SET NOCOUNT ON;
            UPDATE dbo.m_definition_source
            SET last_fetched_at = @fetchedAt,
                last_status = @status,
                last_content_hash = @hash,
                document_updated_on = @documentUpdatedOn
            WHERE source_key = @sourceKey;
            """,
            new
            {
                sourceKey = source.SourceKey,
                fetchedAt = (object?)source.LastFetchedAt ?? DBNull.Value,
                status = Truncate(source.LastStatus, 200),
                hash = source.LastContentHash,
                documentUpdatedOn = Truncate(source.DocumentUpdatedOn, 40),
            });

    public void AddUpdateLog(string sourceKey, int added, int changed, int removed, string? message) =>
        _database.Execute(
            """
            SET NOCOUNT ON;
            INSERT INTO dbo.t_definition_update_log (source_key, added_count, changed_count, removed_count, message)
            VALUES (@sourceKey, @added, @changed, @removed, @message);
            """,
            new { sourceKey, added, changed, removed, message = Truncate(message, 1000) });

    public List<(DateTime UpdatedAt, string SourceKey, int Added, int Changed, int Removed, string? Message)>
        GetUpdateLogs(int maxRows = 100) =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT TOP (@maxRows) updated_at, source_key, added_count, changed_count, removed_count, message
            FROM dbo.t_definition_update_log
            ORDER BY definition_update_log_id DESC;
            """,
            reader => (
                SqlDatabase.GetDateTime(reader, "updated_at"),
                SqlDatabase.GetString(reader, "source_key"),
                SqlDatabase.GetInt32(reader, "added_count"),
                SqlDatabase.GetInt32(reader, "changed_count"),
                SqlDatabase.GetInt32(reader, "removed_count"),
                SqlDatabase.GetNullableString(reader, "message")),
            new { maxRows });

    private static string? Truncate(string? text, int maxLength) =>
        text is null ? null : text.Length <= maxLength ? text : text[..maxLength];
}
