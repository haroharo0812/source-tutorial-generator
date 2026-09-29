using System.Text.Json;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>
/// package.json を読んで、1 つの npm プロジェクトの設定にする。
/// .NET 側の <see cref="ProjectFileParser"/>（.csproj）と同じ位置づけで、
/// 「どのテンプレートで作るか」「何を npm install するか」「どのコマンドで動かすか」を取り出す。
/// </summary>
public static class PackageJsonParser
{
    /// <summary>よく使うパッケージの「何のために入れるか」。手順書の説明に使う。</summary>
    private static readonly Dictionary<string, string> KnownPurposes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["react"] = "画面を部品（コンポーネント）に分けて組み立てるためのライブラリ。",
        ["react-dom"] = "React で組み立てた画面を、ブラウザーの HTML に反映させる部分。",
        ["react-router-dom"] = "1 つのページの中で URL に応じて表示を切り替える（画面遷移）。",
        ["vue"] = "画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。",
        ["vue-router"] = "Vue で URL に応じて表示を切り替える（画面遷移）。",
        ["pinia"] = "Vue の画面どうしで共有する状態（データ）を置く場所。",
        ["vite"] = "開発サーバーとビルドの道具。保存するとブラウザーへ即反映される。",
        ["@vitejs/plugin-react"] = "Vite で React の JSX を扱えるようにするプラグイン。",
        ["@vitejs/plugin-vue"] = "Vite で .vue ファイルを扱えるようにするプラグイン。",
        ["express"] = "Node.js で HTTP サーバー（API）を書くための枠組み。",
        ["cors"] = "別のポートで動く画面から API を呼べるようにする（CORS の許可）。",
        ["dotenv"] = ".env ファイルに書いた設定を環境変数として読み込む。",
        ["mssql"] = "SQL Server に接続してクエリを実行する。",
        ["tedious"] = "SQL Server 用の接続ドライバー（mssql が内部で使う）。",
        ["pg"] = "PostgreSQL に接続してクエリを実行する。",
        ["better-sqlite3"] = "SQLite のファイルを読み書きする。",
        ["typescript"] = "型を書けるようにする。ビルド時に型の誤りを見つける。",
        ["vitest"] = "Vite と同じ設定のまま動く単体テストの実行ツール。",
        ["jest"] = "単体テストの実行ツール。",
        ["eslint"] = "書き方の誤りやうっかりミスを指摘する静的チェック。",
        ["prettier"] = "コードの見た目（改行・空白）を自動でそろえる。",
        ["axios"] = "HTTP リクエストを送るライブラリ。",
        ["zod"] = "入力値の形を宣言して検証する。",
        ["nodemon"] = "ソースを保存するたびにサーバーを再起動する開発用の道具。",
        ["concurrently"] = "画面とサーバーの開発サーバーを 1 コマンドで同時に起動する。",
        ["exceljs"] = "Excel ファイル（.xlsx）を読み書きする。",
        ["recharts"] = "React でグラフを描く。",
        ["chart.js"] = "グラフを描くライブラリ。",
    };

    /// <summary>package.json を解析する。</summary>
    public static ProjectDescriptor Parse(string relativePath, string content)
    {
        var descriptor = new ProjectDescriptor
        {
            ProjectFilePath = relativePath,
            Stack = StackKind.JavaScript,
            Name = Path.GetFileName(Path.GetDirectoryName(relativePath) ?? string.Empty),
        };

        if (string.IsNullOrWhiteSpace(descriptor.Name))
        {
            descriptor.Name = "（ルート）";
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            return descriptor;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(content, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
        }
        catch (JsonException)
        {
            // 壊れた package.json でも解析全体は止めない
            return descriptor;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return descriptor;
            }

            if (TryGetString(root, "name", out var name))
            {
                descriptor.Name = name;
                descriptor.AssemblyName = name;
            }

            if (TryGetString(root, "version", out var version))
            {
                descriptor.Properties["version"] = version;
            }

            if (TryGetString(root, "description", out var description))
            {
                descriptor.Properties["description"] = description;
            }

            if (TryGetString(root, "type", out var moduleType))
            {
                descriptor.ModuleType = moduleType;
            }

            if (root.TryGetProperty("engines", out var engines)
                && engines.ValueKind == JsonValueKind.Object
                && TryGetString(engines, "node", out var nodeVersion))
            {
                descriptor.NodeEngine = nodeVersion;
            }

            if (root.TryGetProperty("scripts", out var scripts) && scripts.ValueKind == JsonValueKind.Object)
            {
                foreach (var script in scripts.EnumerateObject())
                {
                    if (script.Value.ValueKind == JsonValueKind.String)
                    {
                        descriptor.Scripts[script.Name] = script.Value.GetString() ?? string.Empty;
                    }
                }
            }

            AddPackages(descriptor, root, "dependencies", isDev: false);
            AddPackages(descriptor, root, "devDependencies", isDev: true);

            if (root.TryGetProperty("workspaces", out var workspaces) && workspaces.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in workspaces.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        descriptor.ProjectReferences.Add(item.GetString() ?? string.Empty);
                    }
                }
            }
        }

        DetectRoles(descriptor);
        return descriptor;
    }

    private static void AddPackages(ProjectDescriptor descriptor, JsonElement root, string propertyName, bool isDev)
    {
        if (!root.TryGetProperty(propertyName, out var section) || section.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var entry in section.EnumerateObject())
        {
            var package = new PackageReferenceInfo
            {
                PackageId = entry.Name,
                Version = entry.Value.ValueKind == JsonValueKind.String ? entry.Value.GetString() : null,
                OwningProject = descriptor.Name,
                Purpose = DescribePurpose(entry.Name, isDev),
            };
            descriptor.Packages.Add(package);

            if (isDev)
            {
                descriptor.DevPackages.Add(entry.Name);
            }
        }
    }

    /// <summary>パッケージの説明。表に無いものは、開発用かどうかだけ書く。</summary>
    public static string DescribePurpose(string packageId, bool isDev)
    {
        if (KnownPurposes.TryGetValue(packageId, out var purpose))
        {
            return isDev ? purpose + "（開発時だけ使う）" : purpose;
        }

        return isDev
            ? "開発時だけ使うパッケージ。npm install --save-dev で入れる。"
            : "アプリの動作に必要なパッケージ。";
    }

    /// <summary>依存とスクリプトから、フレームワーク・ビルドツール・サーバーかどうかを決める。</summary>
    private static void DetectRoles(ProjectDescriptor descriptor)
    {
        bool Has(string id) => descriptor.Packages.Any(p =>
            string.Equals(p.PackageId, id, StringComparison.OrdinalIgnoreCase));

        descriptor.Framework = Has("react") || Has("react-dom")
            ? WebFramework.React
            : Has("vue")
                ? WebFramework.Vue
                : WebFramework.None;

        descriptor.BuildTool = Has("vite")
            ? "vite"
            : Has("webpack") ? "webpack" : Has("parcel") ? "parcel" : null;

        descriptor.IsServer = Has("express") || Has("fastify") || Has("koa")
                              || descriptor.Scripts.Values.Any(s =>
                                  s.Contains("node ", StringComparison.OrdinalIgnoreCase)
                                  && !s.Contains("vite", StringComparison.OrdinalIgnoreCase));

        // ルート直下にあり、依存を持たず、別フォルダーへコマンドを渡すだけなら「まとめ役」
        var atRoot = !descriptor.ProjectFilePath.Contains(Path.DirectorySeparatorChar)
                     && !descriptor.ProjectFilePath.Contains('/');
        var delegatesToOthers = descriptor.ProjectReferences.Count > 0
                                || descriptor.Scripts.Values.Any(s =>
                                    s.Contains("--prefix", StringComparison.OrdinalIgnoreCase)
                                    || s.Contains("--workspace", StringComparison.OrdinalIgnoreCase)
                                    || s.Contains('/'));
        descriptor.IsWorkspaceRoot = atRoot && descriptor.Packages.Count == 0 && delegatesToOthers;

        if (descriptor.IsWorkspaceRoot)
        {
            // まとめ役は「サーバーそのもの」ではない（起動コマンドを持っているだけ）
            descriptor.IsServer = false;
        }

        descriptor.IsTestProject = descriptor.Scripts.TryGetValue("test", out var test)
                                   && !string.IsNullOrWhiteSpace(test)
                                   && !test.Contains("no test specified", StringComparison.OrdinalIgnoreCase);

        descriptor.OutputType = descriptor.BuildTool is not null || descriptor.Framework != WebFramework.None
            ? "Web"
            : descriptor.IsServer ? "Server" : "Library";

        descriptor.TargetFramework = descriptor.NodeEngine is null
            ? null
            : $"Node.js {descriptor.NodeEngine}";
    }

    /// <summary>テスト・起動・ビルドに使う npm script を選ぶ。</summary>
    public static string? FindScript(ProjectDescriptor descriptor, params string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (descriptor.Scripts.ContainsKey(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool TryGetString(JsonElement element, string name, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return value.Length > 0;
    }
}
