using System.Text.Json;

namespace SourceTutor.Core.Analysis;

/// <summary>Properties\launchSettings.json の 1 プロファイル。</summary>
public sealed class LaunchProfileInfo
{
    public string Name { get; init; } = string.Empty;
    /// <summary>http://localhost:5190 のような待ち受け先（複数あれば ; で区切られている）。</summary>
    public string? ApplicationUrl { get; init; }
    public bool LaunchBrowser { get; init; }
    /// <summary>ASPNETCORE_ENVIRONMENT の値（Development など）。</summary>
    public string? Environment { get; init; }
    /// <summary>"Project"（自分で起動）か "IISExpress" か。</summary>
    public string? CommandName { get; init; }

    /// <summary>いちばん先に書かれている URL（ブラウザーで開く先）。</summary>
    public string? FirstUrl => ApplicationUrl?.Split(';', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();

    public override string ToString() => $"{Name} → {ApplicationUrl}";
}

/// <summary>
/// ASP.NET Core の launchSettings.json を読む。
/// 「F5 を押すとどの URL でブラウザーが開くか」を手順書に書くために使う。
/// このファイルは Visual Studio がプロジェクト作成時に作り、
/// ［デバッグ］のプロパティ画面で編集されるので、手順書では「自動生成される」側として扱う。
/// </summary>
public static class LaunchSettingsParser
{
    public static List<LaunchProfileInfo> Parse(string? content)
    {
        var profiles = new List<LaunchProfileInfo>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return profiles;
        }

        try
        {
            using var document = JsonDocument.Parse(content);
            if (!document.RootElement.TryGetProperty("profiles", out var root)
                || root.ValueKind != JsonValueKind.Object)
            {
                return profiles;
            }

            foreach (var profile in root.EnumerateObject())
            {
                if (profile.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                string? environment = null;
                if (profile.Value.TryGetProperty("environmentVariables", out var variables)
                    && variables.ValueKind == JsonValueKind.Object
                    && variables.TryGetProperty("ASPNETCORE_ENVIRONMENT", out var env)
                    && env.ValueKind == JsonValueKind.String)
                {
                    environment = env.GetString();
                }

                profiles.Add(new LaunchProfileInfo
                {
                    Name = profile.Name,
                    ApplicationUrl = GetString(profile.Value, "applicationUrl"),
                    LaunchBrowser = profile.Value.TryGetProperty("launchBrowser", out var launch)
                                    && launch.ValueKind == JsonValueKind.True,
                    Environment = environment,
                    CommandName = GetString(profile.Value, "commandName"),
                });
            }
        }
        catch (JsonException)
        {
            // 壊れていても登録は続ける。URL が分からないときは手順書側で一般的な書き方にする
        }

        return profiles;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>launchSettings.json のファイルか。</summary>
    public static bool IsLaunchSettings(string relativePath) =>
        relativePath.EndsWith("Properties\\launchSettings.json", StringComparison.OrdinalIgnoreCase)
        || string.Equals(relativePath, "launchSettings.json", StringComparison.OrdinalIgnoreCase);
}
