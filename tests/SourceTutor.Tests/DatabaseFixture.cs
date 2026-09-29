using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using SourceTutor.Core.Data;

namespace SourceTutor.Tests;

/// <summary>
/// テスト用データベース SourceTutorDb_Test を、db フォルダーのスクリプトから作る。
/// 本番用の SourceTutorDb には触れない（名前を置き換えて実行する）。
/// SQL Server に接続できない環境ではテストを飛ばせるよう、IsAvailable を見てから使う。
/// </summary>
public sealed class DatabaseFixture : IDisposable
{
    public const string TestDatabaseName = "SourceTutorDb_Test";

    public DatabaseFixture()
    {
        ConnectionString =
            $@"Server=.\SQLEXPRESS;Database={TestDatabaseName};Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;Application Name=SourceTutorTests;";

        try
        {
            var repositoryRoot = FindRepositoryRoot();
            RunScript(Path.Combine(repositoryRoot, "db", "01_schema.sql"));
            RunScript(Path.Combine(repositoryRoot, "db", "02_seed_master.sql"));
            Database = new SqlDatabase(ConnectionString);
            IsAvailable = Database.TryConnect(out _);
            if (IsAvailable)
            {
                CleanTransactionalData();
            }
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            SkipReason = ex.Message;
        }
    }

    public string ConnectionString { get; }
    public SqlDatabase? Database { get; }
    public bool IsAvailable { get; }
    public string? SkipReason { get; private set; }

    /// <summary>登録データだけを消す（マスタは残す）。</summary>
    public void CleanTransactionalData()
    {
        Database?.Execute("SET NOCOUNT ON; DELETE FROM dbo.t_scan_log; DELETE FROM dbo.t_tutorial; DELETE FROM dbo.t_project;");
    }

    public void Dispose()
    {
        // データベース自体は次回のテストで再利用するので削除しない
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "db", "01_schema.sql")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("db\\01_schema.sql が見つかりません。");
    }

    private void RunScript(string path)
    {
        var text = File.ReadAllText(path).Replace("SourceTutorDb", TestDatabaseName, StringComparison.Ordinal);

        // master に接続しておけば、スクリプト中の USE でデータベースが切り替わる
        var master =
            @"Server=.\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;Application Name=SourceTutorTests;";
        using var connection = new SqlConnection(master);
        connection.Open();

        foreach (var batch in SplitBatches(text))
        {
            using var command = new SqlCommand(batch, connection) { CommandTimeout = 120 };
            command.ExecuteNonQuery();
        }
    }

    /// <summary>GO 行で区切って、1 バッチずつ送れるようにする。</summary>
    internal static List<string> SplitBatches(string script) =>
        Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .ToList();
}

[CollectionDefinition("database")]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>;
