using System.Text.RegularExpressions;
using System.Xml.Linq;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>
/// .csproj と .sln を読んで、プロジェクトの設定（対象フレームワーク・NuGet・参照）を取り出す。
/// 手順書の「プロジェクトを作る」「パッケージを入れる」章はここで得た情報から書く。
/// </summary>
public static class ProjectFileParser
{
    /// <summary>よく使う NuGet パッケージの用途。手順書に「なぜ入れるか」を書くために持っておく。</summary>
    private static readonly Dictionary<string, string> KnownPackagePurposes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.Data.SqlClient"] = "SQL Server に接続して SQL を実行するための部品（ADO.NET の SQL Server 用ドライバー）。",
        ["System.Data.SqlClient"] = "SQL Server 接続用の旧ドライバー。新規では Microsoft.Data.SqlClient を使う。",
        ["Dapper"] = "SQL の結果をクラスへ自動で詰め替える軽量ライブラリ。",
        ["Microsoft.EntityFrameworkCore"] = "データベースをクラスとして扱う仕組み（O/R マッパー）の本体。",
        ["Microsoft.EntityFrameworkCore.SqlServer"] = "Entity Framework Core を SQL Server 向けに動かすための部品。",
        ["Microsoft.NET.Test.Sdk"] = "単体テストを実行できるようにするための土台。テストプロジェクトには必須。",
        ["xunit"] = "単体テストの記述に使うテストフレームワーク。[Fact] や Assert を提供する。",
        ["xunit.runner.visualstudio"] = "Visual Studio のテストエクスプローラーに xUnit のテストを表示するための部品。",
        ["MSTest.TestFramework"] = "Microsoft 製のテストフレームワーク。[TestMethod] を提供する。",
        ["NUnit"] = "テストフレームワークの一つ。[Test] を提供する。",
        ["coverlet.collector"] = "テストのカバレッジ（どれだけコードを通ったか）を測る部品。",
        ["Newtonsoft.Json"] = "JSON を読み書きするライブラリ。標準の System.Text.Json より古くからある。",
        ["System.Text.Json"] = "標準の JSON 読み書きライブラリ。",
        ["System.Diagnostics.EventLog"] = "Windows のイベントログを読み書きするための部品。",
        ["Microsoft.Extensions.Configuration"] = "appsettings.json などから設定値を読み込む仕組み。",
        ["Microsoft.Extensions.DependencyInjection"] = "必要なクラスを組み立てて渡す仕組み（DI コンテナー）。",
        ["Microsoft.Extensions.Logging"] = "ログ出力の共通の入口を提供する部品。",
        ["Serilog"] = "構造化ログを出力するライブラリ。",
        ["ClosedXML"] = "Excel ファイル（.xlsx）を読み書きするライブラリ。",
        ["EPPlus"] = "Excel ファイルを読み書きするライブラリ。",
        ["System.Drawing.Common"] = "画像や図形の描画を扱う部品。",

        // ASP.NET Core（Web アプリ）でよく使うもの
        ["Microsoft.AspNetCore.Authentication.OpenIdConnect"] =
            "Microsoft Entra ID などの外部サービスでサインインさせるための部品（OpenID Connect）。",
        ["Microsoft.AspNetCore.Authentication.JwtBearer"] = "API の呼び出しをトークン（JWT）で認証するための部品。",
        ["Microsoft.AspNetCore.Identity.EntityFrameworkCore"] = "ユーザー登録・ログイン・パスワード管理の仕組みをデータベース付きで用意する部品。",
        ["Microsoft.AspNetCore.Mvc.NewtonsoftJson"] = "MVC / Web API の JSON 処理を Newtonsoft.Json に差し替える部品。",
        ["Microsoft.AspNetCore.Mvc.Razor.RuntimeCompilation"] = "実行中に .cshtml を書き換えても、再ビルドなしで反映できるようにする部品。",
        ["Microsoft.EntityFrameworkCore.Design"] = "dotnet ef コマンド（マイグレーション作成など）が使う部品。開発時のみ必要。",
        ["Microsoft.EntityFrameworkCore.Tools"] = "Visual Studio のパッケージ マネージャー コンソールから EF Core の操作をするための部品。",
        ["Swashbuckle.AspNetCore"] = "Web API の仕様書（Swagger / OpenAPI）と試せる画面を自動で用意する部品。",
        ["Microsoft.AspNetCore.OpenApi"] = "最小 API の仕様（OpenAPI）を出力するための標準部品。",
        ["Microsoft.AspNetCore.SignalR.Client"] = "サーバーから画面へリアルタイムに通知を送る仕組み（SignalR）のクライアント。",
        ["Microsoft.AspNetCore.Components.WebAssembly"] = "Blazor をブラウザー内（WebAssembly）で動かすための部品。",
        ["Microsoft.AspNetCore.DataProtection"] = "Cookie などを暗号化するときの鍵を扱う部品。",
    };

    public static ProjectDescriptor ParseProject(string relativePath, string content)
    {
        var descriptor = new ProjectDescriptor
        {
            ProjectFilePath = relativePath,
            Name = Path.GetFileNameWithoutExtension(relativePath),
        };

        XDocument document;
        try
        {
            document = XDocument.Parse(content, LoadOptions.PreserveWhitespace);
        }
        catch (Exception)
        {
            // 壊れた XML でも登録自体は続けたいので、分かる範囲だけ正規表現で拾う
            ParseWithRegex(descriptor, content);
            return descriptor;
        }

        var root = document.Root;
        if (root is null)
        {
            return descriptor;
        }

        descriptor.Sdk = root.Attribute("Sdk")?.Value;

        foreach (var property in root.Elements().Where(e => e.Name.LocalName == "PropertyGroup").Elements())
        {
            var name = property.Name.LocalName;
            var value = property.Value.Trim();
            descriptor.Properties[name] = value;

            switch (name)
            {
                case "TargetFramework":
                case "TargetFrameworks":
                    descriptor.TargetFramework = value;
                    break;
                case "OutputType":
                    descriptor.OutputType = value;
                    break;
                case "UseWindowsForms":
                    descriptor.UseWindowsForms = IsTrue(value);
                    break;
                case "UseWPF":
                    descriptor.UseWpf = IsTrue(value);
                    break;
                case "RootNamespace":
                    descriptor.RootNamespace = value;
                    break;
                case "AssemblyName":
                    descriptor.AssemblyName = value;
                    break;
                case "ImplicitUsings":
                    descriptor.ImplicitUsings = string.Equals(value, "enable", StringComparison.OrdinalIgnoreCase);
                    break;
                case "Nullable":
                    descriptor.Nullable = value;
                    break;
                case "LangVersion":
                    descriptor.LangVersion = value;
                    break;
                case "IsTestProject":
                    descriptor.IsTestProject = IsTrue(value);
                    break;
            }
        }

        foreach (var item in root.Elements().Where(e => e.Name.LocalName == "ItemGroup").Elements())
        {
            var include = item.Attribute("Include")?.Value ?? item.Attribute("Update")?.Value;
            switch (item.Name.LocalName)
            {
                case "PackageReference" when include is not null:
                    descriptor.Packages.Add(new PackageReferenceInfo
                    {
                        OwningProject = descriptor.Name,
                        PackageId = include,
                        Version = item.Attribute("Version")?.Value
                                  ?? item.Elements().FirstOrDefault(e => e.Name.LocalName == "Version")?.Value,
                        Purpose = DescribePackage(include),
                    });
                    break;
                case "ProjectReference" when include is not null:
                    descriptor.ProjectReferences.Add(NormalizePath(include));
                    break;
                case "Compile" when include is not null:
                    descriptor.CompileIncludes.Add(NormalizePath(include));
                    break;
            }
        }

        if (!descriptor.IsTestProject)
        {
            descriptor.IsTestProject = descriptor.Packages.Any(p =>
                p.PackageId.Equals("Microsoft.NET.Test.Sdk", StringComparison.OrdinalIgnoreCase)
                || p.PackageId.StartsWith("xunit", StringComparison.OrdinalIgnoreCase)
                || p.PackageId.StartsWith("MSTest", StringComparison.OrdinalIgnoreCase)
                || p.PackageId.Equals("NUnit", StringComparison.OrdinalIgnoreCase));
        }

        return descriptor;
    }

    private static void ParseWithRegex(ProjectDescriptor descriptor, string content)
    {
        var framework = Regex.Match(content, @"<TargetFramework>([^<]+)</TargetFramework>");
        if (framework.Success)
        {
            descriptor.TargetFramework = framework.Groups[1].Value.Trim();
        }

        var outputType = Regex.Match(content, @"<OutputType>([^<]+)</OutputType>");
        if (outputType.Success)
        {
            descriptor.OutputType = outputType.Groups[1].Value.Trim();
        }

        descriptor.UseWindowsForms = Regex.IsMatch(content, @"<UseWindowsForms>\s*true\s*</UseWindowsForms>",
            RegexOptions.IgnoreCase);

        foreach (var match in Regex.Matches(content, @"<PackageReference\s+Include=""([^""]+)""(?:\s+Version=""([^""]*)"")?")
                     .Cast<Match>())
        {
            descriptor.Packages.Add(new PackageReferenceInfo
            {
                OwningProject = descriptor.Name,
                PackageId = match.Groups[1].Value,
                Version = match.Groups[2].Success ? match.Groups[2].Value : null,
                Purpose = DescribePackage(match.Groups[1].Value),
            });
        }

        foreach (var match in Regex.Matches(content, @"<ProjectReference\s+Include=""([^""]+)""").Cast<Match>())
        {
            descriptor.ProjectReferences.Add(NormalizePath(match.Groups[1].Value));
        }
    }

    public static SolutionDescriptor ParseSolution(string relativePath, string content)
    {
        var descriptor = new SolutionDescriptor
        {
            SolutionFilePath = relativePath,
            Name = Path.GetFileNameWithoutExtension(relativePath),
        };

        foreach (var match in Regex.Matches(content,
                     @"^Project\("".*?""\)\s*=\s*""(?<name>[^""]+)""\s*,\s*""(?<path>[^""]+)""",
                     RegexOptions.Multiline).Cast<Match>())
        {
            var path = match.Groups["path"].Value;
            if (path.EndsWith("proj", StringComparison.OrdinalIgnoreCase))
            {
                descriptor.ProjectPaths.Add(NormalizePath(path));
            }
        }

        return descriptor;
    }

    /// <summary>NuGet パッケージの用途説明。分からないものは定型文を返す。</summary>
    public static string DescribePackage(string packageId)
    {
        if (KnownPackagePurposes.TryGetValue(packageId, out var purpose))
        {
            return purpose;
        }

        if (packageId.StartsWith("Microsoft.Extensions.", StringComparison.OrdinalIgnoreCase))
        {
            return ".NET の共通基盤ライブラリ（Microsoft.Extensions 系）の一部。";
        }

        if (packageId.StartsWith("Microsoft.AspNetCore.", StringComparison.OrdinalIgnoreCase))
        {
            return "ASP.NET Core の追加部品。標準に入っていない機能を足すときに参照する。";
        }

        return "このプロジェクトが参照している外部ライブラリ。NuGet から取得する。";
    }

    /// <summary>区切りを \ にそろえる。先頭の .\ だけを外し、..\ は上の階層を指すので残す。</summary>
    internal static string NormalizePath(string path)
    {
        var text = path.Replace('/', '\\').Trim();
        while (text.StartsWith(".\\", StringComparison.Ordinal))
        {
            text = text[2..];
        }

        return text;
    }

    private static bool IsTrue(string value) =>
        string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
}
