using System.Text.RegularExpressions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>.sql から「作られる入れ物」を取り出す。手順書のデータベース章で使う。</summary>
public static class SqlScriptParser
{
    private static readonly Regex CreateTableRegex = new(
        @"CREATE\s+TABLE\s+(?<name>(\[[^\]]+\]|[\w]+)(\s*\.\s*(\[[^\]]+\]|[\w]+))*)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex CreateDatabaseRegex = new(
        @"CREATE\s+DATABASE\s+(?<name>(\[[^\]]+\]|[\w]+))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex CreateModuleRegex = new(
        @"CREATE\s+(OR\s+ALTER\s+)?(?<kind>PROCEDURE|PROC|VIEW|FUNCTION|TRIGGER|INDEX)\s+(?<name>(\[[^\]]+\]|[\w]+)(\s*\.\s*(\[[^\]]+\]|[\w]+))*)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public sealed class SqlScriptSummary
    {
        public List<string> Databases { get; } = new();
        public List<SqlTableInfo> Tables { get; } = new();
        public List<(string Kind, string Name)> Modules { get; } = new();
        public bool HasInsert { get; set; }
        public bool HasMerge { get; set; }
        public int BatchCount { get; set; }
    }

    public sealed class SqlTableInfo
    {
        public string Name { get; set; } = string.Empty;
        public List<string> Columns { get; } = new();
        public int StartLine { get; set; }
        public bool HasPrimaryKey { get; set; }
        public bool HasForeignKey { get; set; }
        public bool HasIdentity { get; set; }
    }

    public static SqlScriptSummary Parse(string content)
    {
        var summary = new SqlScriptSummary();
        if (string.IsNullOrWhiteSpace(content))
        {
            return summary;
        }

        var masked = CodeMasker.MaskSql(content);

        foreach (var match in CreateDatabaseRegex.Matches(masked).Cast<Match>())
        {
            var name = Unbracket(match.Groups["name"].Value);
            if (!summary.Databases.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                summary.Databases.Add(name);
            }
        }

        foreach (var match in CreateTableRegex.Matches(masked).Cast<Match>())
        {
            var info = new SqlTableInfo
            {
                Name = Unbracket(match.Groups["name"].Value),
                StartLine = LineOf(masked, match.Index),
            };

            var body = ExtractParenBody(masked, match.Index + match.Length);
            if (body is not null)
            {
                foreach (var part in CodeMasker.SplitTopLevel(body, ','))
                {
                    var text = Regex.Replace(part.Trim(), @"\s+", " ");
                    if (text.Length == 0)
                    {
                        continue;
                    }

                    if (text.StartsWith("CONSTRAINT", StringComparison.OrdinalIgnoreCase)
                        || text.StartsWith("PRIMARY", StringComparison.OrdinalIgnoreCase)
                        || text.StartsWith("FOREIGN", StringComparison.OrdinalIgnoreCase)
                        || text.StartsWith("UNIQUE", StringComparison.OrdinalIgnoreCase)
                        || text.StartsWith("CHECK", StringComparison.OrdinalIgnoreCase)
                        || text.StartsWith("INDEX", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    info.Columns.Add(text);
                }

                info.HasPrimaryKey = body.Contains("PRIMARY KEY", StringComparison.OrdinalIgnoreCase);
                info.HasForeignKey = body.Contains("FOREIGN KEY", StringComparison.OrdinalIgnoreCase);
                info.HasIdentity = body.Contains("IDENTITY", StringComparison.OrdinalIgnoreCase);
            }

            summary.Tables.Add(info);
        }

        foreach (var match in CreateModuleRegex.Matches(masked).Cast<Match>())
        {
            var kind = match.Groups["kind"].Value.ToUpperInvariant() switch
            {
                "PROC" or "PROCEDURE" => "ストアドプロシージャ",
                "VIEW" => "ビュー",
                "FUNCTION" => "関数",
                "TRIGGER" => "トリガー",
                "INDEX" => "インデックス",
                _ => match.Groups["kind"].Value,
            };
            summary.Modules.Add((kind, Unbracket(match.Groups["name"].Value)));
        }

        summary.HasInsert = Regex.IsMatch(masked, @"\bINSERT\s+INTO\b", RegexOptions.IgnoreCase);
        summary.HasMerge = Regex.IsMatch(masked, @"\bMERGE\b", RegexOptions.IgnoreCase);
        summary.BatchCount = Regex.Matches(masked, @"^\s*GO\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline).Count;

        return summary;
    }

    /// <summary>CREATE TABLE の後ろの ( ... ) の中身を取り出す。</summary>
    private static string? ExtractParenBody(string text, int searchFrom)
    {
        var open = text.IndexOf('(', searchFrom);
        if (open < 0)
        {
            return null;
        }

        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '(')
            {
                depth++;
            }
            else if (text[i] == ')')
            {
                depth--;
                if (depth == 0)
                {
                    return text[(open + 1)..i];
                }
            }
        }

        return null;
    }

    private static string Unbracket(string name) =>
        string.Join('.', name.Split('.', StringSplitOptions.TrimEntries)
            .Select(part => part.Trim().Trim('[', ']')));

    private static int LineOf(string text, int index)
    {
        var line = 1;
        for (var i = 0; i < index && i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    /// <summary>CodeElementNode の形にして返す（DB に保存できるようにする）。</summary>
    public static List<CodeElementNode> ToElements(SqlScriptSummary summary)
    {
        var list = new List<CodeElementNode>();
        foreach (var table in summary.Tables)
        {
            var node = new CodeElementNode
            {
                Kind = CodeElementKind.SqlTable,
                Name = table.Name,
                Signature = $"CREATE TABLE {table.Name}（{table.Columns.Count} 列）",
                StartLine = table.StartLine,
                EndLine = table.StartLine,
            };

            foreach (var column in table.Columns)
            {
                var columnName = column.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? column;
                node.Children.Add(new CodeElementNode
                {
                    Kind = CodeElementKind.SqlColumn,
                    Name = columnName.Trim('[', ']'),
                    Signature = column,
                    StartLine = table.StartLine,
                    EndLine = table.StartLine,
                    Depth = 1,
                });
            }

            list.Add(node);
        }

        return list;
    }
}
