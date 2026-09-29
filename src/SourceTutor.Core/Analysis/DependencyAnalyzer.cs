using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>
/// 「このファイルは、どのファイルの型を使っているか」を求め、
/// その結果から「どの順番に作れば、書いた時点で相手が既にある状態になるか」を決める。
/// 初心者向けの手順書では、この順番が一番大事なので独立したクラスにしている。
/// </summary>
public static class DependencyAnalyzer
{
    /// <summary>型名からファイルを引ける表を作る。partial は最初に見つかった手書き側を採用する。</summary>
    public static Dictionary<string, SourceFileRecord> BuildTypeIndex(IEnumerable<SourceFileRecord> files)
    {
        var index = new Dictionary<string, SourceFileRecord>(StringComparer.Ordinal);
        foreach (var file in files.OrderBy(f => f.Role == FileRole.Designer ? 1 : 0)
                     .ThenBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var element in file.TypeDeclarations)
            {
                index.TryAdd(element.Name, file);
            }
        }

        return index;
    }

    /// <summary>コード内の型参照から依存関係を作る。</summary>
    public static void AddTypeReferences(AnalysisResult analysis,
        IReadOnlyDictionary<string, CSharpSyntaxSummary> syntaxByPath)
    {
        var index = BuildTypeIndex(analysis.Files);

        foreach (var file in analysis.Files)
        {
            if (!syntaxByPath.TryGetValue(file.RelativePath, out var syntax))
            {
                continue;
            }

            var ownTypeNames = file.TypeDeclarations.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var name in syntax.ReferencedNames)
            {
                if (ownTypeNames.Contains(name) || !index.TryGetValue(name, out var target))
                {
                    continue;
                }

                if (ReferenceEquals(target, file) || !added.Add(target.RelativePath))
                {
                    continue;
                }

                analysis.Dependencies.Add(new FileDependency
                {
                    Kind = DependencyKind.TypeReference,
                    FromPath = file.RelativePath,
                    ToPath = target.RelativePath,
                    Detail = name,
                });
            }
        }
    }

    /// <summary>
    /// JavaScript の import / require から依存関係を作る。
    /// 相対パス（'./lib/format.js'）は実ファイルに結び付け、
    /// パッケージ名（'react'）はパッケージ参照として残す。
    /// </summary>
    public static void AddImportReferences(AnalysisResult analysis,
        IReadOnlyDictionary<string, JsSyntaxSummary> syntaxByPath)
    {
        if (syntaxByPath.Count == 0)
        {
            return;
        }

        var byPath = analysis.Files.ToDictionary(f => f.RelativePath, StringComparer.OrdinalIgnoreCase);

        foreach (var file in analysis.Files)
        {
            if (!syntaxByPath.TryGetValue(file.RelativePath, out var syntax))
            {
                continue;
            }

            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var import in syntax.Imports)
            {
                if (import.IsRelative)
                {
                    var target = ResolveImport(byPath, file.DirectoryPath, import.Specifier);
                    if (target is null || ReferenceEquals(target, file) || !added.Add(target.RelativePath))
                    {
                        continue;
                    }

                    analysis.Dependencies.Add(new FileDependency
                    {
                        Kind = DependencyKind.TypeReference,
                        FromPath = file.RelativePath,
                        ToPath = target.RelativePath,
                        Detail = DescribeImport(import),
                    });
                    continue;
                }

                var package = import.PackageName;
                if (package is null || !added.Add("pkg:" + package))
                {
                    continue;
                }

                analysis.Dependencies.Add(new FileDependency
                {
                    Kind = DependencyKind.PackageReference,
                    FromPath = file.RelativePath,
                    ToPath = null,
                    Detail = package,
                });
            }
        }
    }

    /// <summary>
    /// Razor（.cshtml / .razor）から依存関係を作る。
    /// 画面が受け取る型（@model）、差し込んでもらうサービス（@inject）、
    /// そして「同じ名前の .cshtml.cs（処理を書く相方）」を結び付ける。
    /// </summary>
    public static void AddRazorReferences(AnalysisResult analysis,
        IReadOnlyDictionary<string, RazorSyntaxSummary> syntaxByPath)
    {
        if (syntaxByPath.Count == 0)
        {
            return;
        }

        var index = BuildTypeIndex(analysis.Files);
        var byPath = analysis.Files.ToDictionary(f => f.RelativePath, StringComparer.OrdinalIgnoreCase);

        foreach (var file in analysis.Files)
        {
            if (!syntaxByPath.TryGetValue(file.RelativePath, out var syntax))
            {
                continue;
            }

            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 相方の .cshtml.cs（PageModel）
            if (byPath.TryGetValue(file.RelativePath + ".cs", out var pageModel) && added.Add(pageModel.RelativePath))
            {
                analysis.Dependencies.Add(new FileDependency
                {
                    Kind = DependencyKind.TypeReference,
                    FromPath = file.RelativePath,
                    ToPath = pageModel.RelativePath,
                    Detail = "この画面の処理（PageModel）",
                });
            }

            var names = new List<string>();
            if (!string.IsNullOrWhiteSpace(syntax.ModelType))
            {
                names.Add(StripNamespace(syntax.ModelType!));
            }

            names.AddRange(syntax.InjectedTypes.Select(StripNamespace));

            foreach (var name in names.Where(n => n.Length > 0))
            {
                if (!index.TryGetValue(CSharpParser.StripGenerics(name), out var target)
                    || ReferenceEquals(target, file)
                    || !added.Add(target.RelativePath))
                {
                    continue;
                }

                analysis.Dependencies.Add(new FileDependency
                {
                    Kind = DependencyKind.TypeReference,
                    FromPath = file.RelativePath,
                    ToPath = target.RelativePath,
                    Detail = name,
                });
            }
        }
    }

    /// <summary>"ExpenseAccounting.Web.Pages.IndexModel" → "IndexModel"。</summary>
    private static string StripNamespace(string typeName)
    {
        var text = typeName.Trim();
        var index = text.LastIndexOf('.');
        return index < 0 ? text : text[(index + 1)..];
    }

    private static string DescribeImport(JsImportInfo import)
    {
        var names = new List<string>();
        if (!string.IsNullOrWhiteSpace(import.DefaultName))
        {
            names.Add(import.DefaultName!);
        }

        names.AddRange(import.Names);
        return names.Count == 0 ? import.Specifier : string.Join("、", names.Take(4));
    }

    /// <summary>
    /// './x' 形式の読み込み先を実ファイルに結び付ける。
    /// 拡張子の省略（'./x' → x.js / x.jsx / x.ts / x.tsx / x/index.js）にも対応する。
    /// </summary>
    internal static SourceFileRecord? ResolveImport(
        IReadOnlyDictionary<string, SourceFileRecord> byPath, string fromDirectory, string specifier)
    {
        var normalized = specifier.Replace('/', '\\');
        var combined = fromDirectory.Length == 0 ? normalized : fromDirectory + "\\" + normalized;
        var full = NormalizePath(combined);

        if (byPath.TryGetValue(full, out var direct))
        {
            return direct;
        }

        string[] extensions = [".js", ".jsx", ".ts", ".tsx", ".mjs", ".cjs", ".vue", ".json"];
        foreach (var extension in extensions)
        {
            if (byPath.TryGetValue(full + extension, out var withExtension))
            {
                return withExtension;
            }
        }

        foreach (var extension in extensions)
        {
            if (byPath.TryGetValue(full + "\\index" + extension, out var indexFile))
            {
                return indexFile;
            }
        }

        // '.js' と書いてあるが実体は .ts / .jsx という書き方（ESM の作法）にも合わせる
        var withoutExtension = Path.ChangeExtension(full, null);
        foreach (var extension in extensions)
        {
            if (byPath.TryGetValue(withoutExtension + extension, out var swapped))
            {
                return swapped;
            }
        }

        return null;
    }

    /// <summary>「a\b\..\c」のような相対表記を畳む。</summary>
    internal static string NormalizePath(string path)
    {
        var parts = new List<string>();
        foreach (var segment in path.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (parts.Count > 0)
                {
                    parts.RemoveAt(parts.Count - 1);
                }

                continue;
            }

            parts.Add(segment);
        }

        return string.Join('\\', parts);
    }

    /// <summary>.csproj の参照関係を依存として足す。</summary>
    public static void AddProjectReferences(AnalysisResult analysis)
    {
        foreach (var project in analysis.Projects)
        {
            foreach (var reference in project.ProjectReferences)
            {
                var target = ResolveRelative(project.ProjectFilePath, reference);
                var targetFile = analysis.Files.FirstOrDefault(f =>
                    f.RelativePath.Equals(target, StringComparison.OrdinalIgnoreCase)
                    || f.FileName.Equals(Path.GetFileName(reference), StringComparison.OrdinalIgnoreCase));

                analysis.Dependencies.Add(new FileDependency
                {
                    Kind = DependencyKind.ProjectReference,
                    FromPath = project.ProjectFilePath,
                    ToPath = targetFile?.RelativePath,
                    Detail = Path.GetFileNameWithoutExtension(reference),
                });
            }

            foreach (var package in project.Packages)
            {
                analysis.Dependencies.Add(new FileDependency
                {
                    Kind = DependencyKind.PackageReference,
                    FromPath = project.ProjectFilePath,
                    ToPath = null,
                    Detail = package.Version is null ? package.PackageId : $"{package.PackageId} {package.Version}",
                });
            }

            foreach (var include in project.CompileIncludes)
            {
                analysis.Dependencies.Add(new FileDependency
                {
                    Kind = DependencyKind.CompileInclude,
                    FromPath = project.ProjectFilePath,
                    ToPath = ResolveRelative(project.ProjectFilePath, include),
                    Detail = include,
                });
            }
        }
    }

    /// <summary>
    /// 教える順番を決めて TeachOrder に入れる。
    /// 1) 層（ソリューション → 設定 → モデル → … → 画面 → 起動 → テスト）
    /// 2) 同じ層の中は依存の少ない順（トポロジカルソート）
    /// 3) それでも同じならパス順
    /// </summary>
    public static void AssignTeachOrder(AnalysisResult analysis)
    {
        var dependencyMap = analysis.Dependencies
            .Where(d => d.Kind is DependencyKind.TypeReference or DependencyKind.ProjectReference)
            .Where(d => d.ToPath is not null)
            .GroupBy(d => d.FromPath, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(d => d.ToPath!).ToList(), StringComparer.OrdinalIgnoreCase);

        var order = 0;
        foreach (var layerGroup in analysis.Files.GroupBy(f => f.Layer).OrderBy(g => (int)g.Key))
        {
            var members = layerGroup
                .OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var memberPaths = members.Select(m => m.RelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var sorted = TopologicalSort(
                members,
                file => dependencyMap.TryGetValue(file.RelativePath, out var targets)
                    ? targets.Where(memberPaths.Contains)
                    : Enumerable.Empty<string>(),
                file => file.RelativePath,
                out var cyclePaths);

            if (cyclePaths.Count > 0)
            {
                analysis.Log("INFO", "依存関係",
                    $"{FileClassifier.DescribeLayer(layerGroup.Key)} に相互参照があります（{string.Join(", ", cyclePaths.Take(5))}）。パス順で並べました。");
            }

            foreach (var file in sorted)
            {
                file.TeachOrder = ++order;
            }
        }
    }

    /// <summary>
    /// 依存先が先に来るように並べ替える。循環していた分は cycleKeys に入れて、元の順序のまま後ろに置く。
    /// </summary>
    public static List<T> TopologicalSort<T>(IReadOnlyList<T> items, Func<T, IEnumerable<string>> getDependencies,
        Func<T, string> getKey, out List<string> cycleKeys)
    {
        var byKey = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            byKey[getKey(item)] = item;
        }

        var result = new List<T>(items.Count);
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // 0=未訪問 1=訪問中 2=完了
        var cycles = new List<string>();

        void Visit(T item)
        {
            var key = getKey(item);
            if (state.TryGetValue(key, out var current))
            {
                if (current == 1)
                {
                    cycles.Add(key);
                }

                return;
            }

            state[key] = 1;
            foreach (var dependency in getDependencies(item))
            {
                if (byKey.TryGetValue(dependency, out var next) && !ReferenceEquals(next, item))
                {
                    Visit(next);
                }
            }

            state[key] = 2;
            result.Add(item);
        }

        foreach (var item in items)
        {
            Visit(item);
        }

        cycleKeys = cycles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return result;
    }

    /// <summary>「A から見た相対パス B」を、ルートからの相対パスに直す。</summary>
    internal static string ResolveRelative(string fromFileRelativePath, string reference)
    {
        var baseDirectory = Path.GetDirectoryName(fromFileRelativePath) ?? string.Empty;
        var combined = Path.Combine(baseDirectory, reference.Replace('/', '\\'));
        var segments = new List<string>();
        foreach (var segment in combined.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == ".." && segments.Count > 0)
            {
                segments.RemoveAt(segments.Count - 1);
                continue;
            }

            segments.Add(segment);
        }

        return string.Join('\\', segments);
    }
}
