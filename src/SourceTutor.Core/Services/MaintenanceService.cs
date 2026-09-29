using SourceTutor.Core.Data;

namespace SourceTutor.Core.Services;

/// <summary>いま入っているデータの件数（消す前の確認に使う）。</summary>
public sealed class DatabaseContents
{
    public int Projects { get; init; }
    public int Files { get; init; }
    public int Elements { get; init; }
    public int Tutorials { get; init; }
    public int Steps { get; init; }
    public int ScanLogs { get; init; }
    public int Keywords { get; init; }
    public int Features { get; init; }
    public int DefinitionLogs { get; init; }

    /// <summary>登録したソースと手順書（① と ④ で増えるもの）。</summary>
    public int RegisteredTotal => Projects + Files + Elements + Tutorials + Steps + ScanLogs;

    /// <summary>⑦ で公式から取り込んだ定義。</summary>
    public int DefinitionTotal => Keywords + Features + DefinitionLogs;

    public bool IsEmpty => RegisteredTotal == 0 && DefinitionTotal == 0;
}

/// <summary>消した件数の内訳。</summary>
public sealed class ResetResult
{
    public int Projects { get; init; }
    public int Tutorials { get; init; }
    public int Keywords { get; init; }
    public int Features { get; init; }
    public bool DefinitionsCleared { get; init; }

    public override string ToString() =>
        DefinitionsCleared
            ? $"登録 {Projects} 件 / 手順書 {Tutorials} 冊 / 定義 語 {Keywords} 件・機能 {Features} 件を削除"
            : $"登録 {Projects} 件 / 手順書 {Tutorials} 冊を削除";
}

/// <summary>
/// データベースの中身を片付ける。
///
/// 「登録したソース・生成した手順書」を全部消して、
/// setup-database.ps1 を実行した直後（マスタだけが入っている状態）へ戻すために使う。
/// マスタ（設定・項目テンプレート・用語・定義の取得元）は消さない。
/// 消した内容は元に戻せないので、呼ぶ側で必ず確認を取ること。
/// </summary>
public sealed class MaintenanceService
{
    private readonly SqlDatabase _database;

    public MaintenanceService(SqlDatabase database)
    {
        _database = database;
    }

    /// <summary>いま入っている件数を数える。</summary>
    public DatabaseContents GetContents()
    {
        const string sql = """
            SET NOCOUNT ON;
            SELECT
                (SELECT COUNT(*) FROM dbo.t_project)               AS projects,
                (SELECT COUNT(*) FROM dbo.t_source_file)           AS files,
                (SELECT COUNT(*) FROM dbo.t_code_element)          AS elements,
                (SELECT COUNT(*) FROM dbo.t_tutorial)              AS tutorials,
                (SELECT COUNT(*) FROM dbo.t_tutorial_step)         AS steps,
                (SELECT COUNT(*) FROM dbo.t_scan_log)              AS scan_logs,
                (SELECT COUNT(*) FROM dbo.m_language_keyword)      AS keywords,
                (SELECT COUNT(*) FROM dbo.m_language_feature)      AS features,
                (SELECT COUNT(*) FROM dbo.t_definition_update_log) AS definition_logs;
            """;

        return _database.QuerySingle(sql, reader => new DatabaseContents
        {
            Projects = SqlDatabase.GetInt32(reader, "projects"),
            Files = SqlDatabase.GetInt32(reader, "files"),
            Elements = SqlDatabase.GetInt32(reader, "elements"),
            Tutorials = SqlDatabase.GetInt32(reader, "tutorials"),
            Steps = SqlDatabase.GetInt32(reader, "steps"),
            ScanLogs = SqlDatabase.GetInt32(reader, "scan_logs"),
            Keywords = SqlDatabase.GetInt32(reader, "keywords"),
            Features = SqlDatabase.GetInt32(reader, "features"),
            DefinitionLogs = SqlDatabase.GetInt32(reader, "definition_logs"),
        }) ?? new DatabaseContents();
    }

    /// <summary>
    /// 登録したソースと手順書をすべて削除して、初期状態に戻す。
    /// </summary>
    /// <param name="includeDefinitions">
    /// true なら、⑦ で公式から取り込んだ定義（キーワード・機能・取得履歴・取得状態）も消す。
    /// false なら定義はそのまま残す（また公式から取り直す手間を省くため、既定は false）。
    /// </param>
    public ResetResult ResetAll(bool includeDefinitions = false)
    {
        var before = GetContents();

        return _database.RunInTransaction((connection, transaction) =>
        {
            // 子テーブルは ON DELETE CASCADE で消えるが、
            // 依存の向きが分かるように、親から順に明示して消す
            var statements = new List<string>
            {
                "DELETE FROM dbo.t_tutorial;",
                "DELETE FROM dbo.t_project;",
                "DELETE FROM dbo.t_scan_log;",
            };

            if (includeDefinitions)
            {
                statements.Add("DELETE FROM dbo.t_definition_update_log;");
                statements.Add("DELETE FROM dbo.m_language_keyword;");
                statements.Add("DELETE FROM dbo.m_language_feature;");

                // 取得元マスタは消さず、「いつ・どう取れたか」の記録だけ消す
                statements.Add("""
                    UPDATE dbo.m_definition_source
                    SET last_fetched_at = NULL, last_status = NULL,
                        last_content_hash = NULL, document_updated_on = NULL;
                    """);
            }

            foreach (var statement in statements)
            {
                SqlDatabase.Execute(connection, transaction, "SET NOCOUNT ON; " + statement);
            }

            // 採番を 1 からに戻す（空の表へ RESEED, 0 を指定すると次が 1 になる）
            foreach (var table in ResetIdentityTables(includeDefinitions))
            {
                SqlDatabase.Execute(connection, transaction,
                    $"SET NOCOUNT ON; DBCC CHECKIDENT ('dbo.{table}', RESEED, 0) WITH NO_INFOMSGS;");
            }

            return new ResetResult
            {
                Projects = before.Projects,
                Tutorials = before.Tutorials,
                Keywords = includeDefinitions ? before.Keywords : 0,
                Features = includeDefinitions ? before.Features : 0,
                DefinitionsCleared = includeDefinitions,
            };
        });
    }

    private static IEnumerable<string> ResetIdentityTables(bool includeDefinitions)
    {
        yield return "t_project";
        yield return "t_source_file";
        yield return "t_code_element";
        yield return "t_file_dependency";
        yield return "t_project_package";
        yield return "t_tutorial";
        yield return "t_tutorial_step";
        yield return "t_tutorial_term";
        yield return "t_scan_log";

        if (includeDefinitions)
        {
            yield return "m_language_keyword";
            yield return "m_language_feature";
            yield return "t_definition_update_log";
        }
    }
}
