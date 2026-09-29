using SourceTutor.Core.Data;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Repositories;

/// <summary>マスタ（用語集・項目テンプレート・設定）の読み書き。</summary>
public sealed class MasterRepository
{
    private readonly SqlDatabase _database;

    public MasterRepository(SqlDatabase database)
    {
        _database = database;
    }

    public List<GlossaryEntry> GetGlossary() =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT glossary_id, term, reading, category, description, detect_token
            FROM dbo.m_glossary
            ORDER BY category, term;
            """,
            reader => new GlossaryEntry
            {
                GlossaryId = SqlDatabase.GetInt32(reader, "glossary_id"),
                Term = SqlDatabase.GetString(reader, "term"),
                Reading = SqlDatabase.GetNullableString(reader, "reading"),
                Category = SqlDatabase.GetString(reader, "category"),
                Description = SqlDatabase.GetString(reader, "description"),
                DetectToken = SqlDatabase.GetNullableString(reader, "detect_token"),
            });

    public List<ItemTemplateRule> GetItemTemplates() =>
        _database.Query(
            """
            SET NOCOUNT ON;
            SELECT item_template_id, match_kind, match_value, language, template_name, dialog_path, priority, remarks
            FROM dbo.m_item_template
            ORDER BY priority, match_kind, match_value;
            """,
            reader => new ItemTemplateRule
            {
                ItemTemplateId = SqlDatabase.GetInt32(reader, "item_template_id"),
                MatchKind = SqlDatabase.GetString(reader, "match_kind"),
                MatchValue = SqlDatabase.GetString(reader, "match_value"),
                Language = SqlDatabase.GetString(reader, "language"),
                TemplateName = SqlDatabase.GetString(reader, "template_name"),
                DialogPath = SqlDatabase.GetString(reader, "dialog_path"),
                Priority = SqlDatabase.GetInt32(reader, "priority"),
                Remarks = SqlDatabase.GetNullableString(reader, "remarks"),
            });

    public Dictionary<string, string?> GetSettings()
    {
        var rows = _database.Query(
            """
            SET NOCOUNT ON;
            SELECT setting_key, setting_value FROM dbo.m_setting;
            """,
            reader => (Key: SqlDatabase.GetString(reader, "setting_key"),
                Value: SqlDatabase.GetNullableString(reader, "setting_value")));

        return rows.ToDictionary(r => r.Key, r => r.Value, StringComparer.OrdinalIgnoreCase);
    }

    public void SetSetting(string key, string? value) =>
        _database.Execute(
            """
            SET NOCOUNT ON;
            UPDATE dbo.m_setting SET setting_value = @value, updated_at = SYSDATETIME() WHERE setting_key = @key;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.m_setting (setting_key, setting_value) VALUES (@key, @value);
            """,
            new { key, value });

    /// <summary>設定から数値を取り出す。取れなければ既定値。</summary>
    public static int GetInt(IReadOnlyDictionary<string, string?> settings, string key, int fallback) =>
        settings.TryGetValue(key, out var text) && int.TryParse(text, out var value) ? value : fallback;

    public static bool GetBool(IReadOnlyDictionary<string, string?> settings, string key, bool fallback)
    {
        if (!settings.TryGetValue(key, out var text) || string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        return text.Trim() is "1" or "true" or "True" or "TRUE" or "yes";
    }

    public static List<string> GetList(IReadOnlyDictionary<string, string?> settings, string key,
        IEnumerable<string> fallback)
    {
        if (!settings.TryGetValue(key, out var text) || string.IsNullOrWhiteSpace(text))
        {
            return fallback.ToList();
        }

        return text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }
}
