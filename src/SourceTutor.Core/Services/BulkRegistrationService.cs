using System.Diagnostics;
using SourceTutor.Core.Models;
using SourceTutor.Core.Repositories;

namespace SourceTutor.Core.Services;

/// <summary>
/// 親フォルダーの下にある複数のプロジェクトを探して、まとめて登録する。
/// 1 件ごとに独立したトランザクションで登録するので、途中で失敗しても
/// それまでに成功した分は残り、残りの処理も続く。
/// </summary>
public sealed class BulkRegistrationService
{
    private readonly RegistrationService _registration;
    private readonly ProjectRepository _projects;

    public BulkRegistrationService(RegistrationService registration, ProjectRepository projects)
    {
        _registration = registration;
        _projects = projects;
    }

    /// <summary>
    /// 親フォルダーの下から、プロジェクトらしいフォルダーを探す。
    ///
    /// 判定の順番は次のとおり。
    ///   1. そのフォルダーの直下に .sln か .csproj があれば、そこが 1 プロジェクト（下は掘らない）。
    ///   2. 無ければ、指定の深さまで子フォルダーを先に調べる。子が候補になったら、親は候補にしない。
    ///   3. 子から何も見つからなければ、配下に対象ファイルがあるかを見て、あればそのフォルダーを候補にする。
    ///
    /// この順番にすると、「複数プロジェクトをまとめただけのフォルダー」を
    /// 1 プロジェクトとして登録してしまう事故を避けられる。
    /// </summary>
    /// <param name="maxDepth">親フォルダーから何階層下まで見るか（1 なら直下だけ）。</param>
    public List<BulkCandidate> FindCandidates(string rootPath, int maxDepth = 2, ScanOptions? options = null,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("親フォルダーを指定してください。", nameof(rootPath));
        }

        var root = Path.GetFullPath(rootPath);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"フォルダーが見つかりません: {root}");
        }

        var scanOptions = options ?? new ScanOptions();
        var candidates = new List<BulkCandidate>();

        foreach (var child in EnumerateChildren(root, scanOptions))
        {
            Evaluate(root, child, 1, Math.Max(1, maxDepth), scanOptions, candidates, progress, cancellationToken);
        }

        // すでに同じフォルダーを登録していないかを調べる
        var registered = SafeListRegisteredPaths();
        foreach (var candidate in candidates)
        {
            candidate.AlreadyRegistered = registered.Contains(candidate.FullPath);
        }

        candidates.Sort((a, b) => string.Compare(a.RelativePath, b.RelativePath, StringComparison.OrdinalIgnoreCase));
        return candidates;
    }

    /// <summary>1 フォルダーを判定する。自分か子孫が候補になったら true。</summary>
    private bool Evaluate(string root, string directory, int depth, int maxDepth, ScanOptions options,
        List<BulkCandidate> candidates, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(Path.GetRelativePath(root, directory));

        // 1) 直下に .sln / .csproj があれば、ここが 1 プロジェクト
        var direct = DetectDirectMarker(directory, options);
        if (direct is not null)
        {
            candidates.Add(CreateCandidate(root, directory, direct, options, cancellationToken));
            return true;
        }

        // 2) 子フォルダーを先に調べる
        var foundInChildren = false;
        if (depth < maxDepth)
        {
            foreach (var child in EnumerateChildren(directory, options))
            {
                foundInChildren |= Evaluate(root, child, depth + 1, maxDepth, options, candidates, progress,
                    cancellationToken);
            }
        }

        if (foundInChildren)
        {
            return true;
        }

        // 3) 子から見つからなければ、このフォルダー自体に中身があるかを見る
        var deep = DetectDeepMarker(directory, options, cancellationToken);
        if (deep is null)
        {
            return false;
        }

        candidates.Add(CreateCandidate(root, directory, deep, options, cancellationToken));
        return true;
    }

    private static BulkCandidate CreateCandidate(string root, string directory, string marker, ScanOptions options,
        CancellationToken cancellationToken)
    {
        var relative = Path.GetRelativePath(root, directory).Replace('/', '\\');
        return new BulkCandidate
        {
            FullPath = directory,

            // 親フォルダーの直下ならフォルダー名そのもの、下の階層なら「親\子」になる。
            // 名前だけにすると src や docs のようなプロジェクトが並んで区別できなくなる
            Name = relative,
            RelativePath = relative,
            Marker = marker,
            FileCount = CountTargetFiles(directory, options, cancellationToken),
        };
    }

    private static IEnumerable<string> EnumerateChildren(string directory, ScanOptions options)
    {
        string[] children;
        try
        {
            children = Directory.GetDirectories(directory);
        }
        catch (Exception)
        {
            // 権限の無いフォルダーは黙って飛ばす
            yield break;
        }

        foreach (var child in children)
        {
            var name = Path.GetFileName(child);
            if (options.IsExcludedDirectory(name) || name.StartsWith('.'))
            {
                continue;
            }

            yield return child;
        }
    }

    /// <summary>フォルダーの直下だけを見て、.sln / .csproj があるかを調べる。</summary>
    internal static string? DetectDirectMarker(string directory, ScanOptions options)
    {
        string[] files;
        try
        {
            files = Directory.GetFiles(directory);
        }
        catch (Exception)
        {
            return null;
        }

        if (files.Any(f => Path.GetExtension(f).Equals(".sln", StringComparison.OrdinalIgnoreCase)))
        {
            return ".sln";
        }

        return files.Any(f => Path.GetExtension(f).Equals(".csproj", StringComparison.OrdinalIgnoreCase))
            ? ".csproj"
            : null;
    }

    /// <summary>配下をたどって、登録する価値があるかを調べる。無ければ null。</summary>
    internal static string? DetectDeepMarker(string directory, ScanOptions options,
        CancellationToken cancellationToken)
    {
        var hasProject = false;
        var hasSource = false;

        void Walk(string current, int depth)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (hasProject || depth > 4)
            {
                return;
            }

            string[] files;
            string[] directories;
            try
            {
                files = Directory.GetFiles(current);
                directories = Directory.GetDirectories(current);
            }
            catch (Exception)
            {
                return;
            }

            foreach (var file in files)
            {
                var extension = Path.GetExtension(file);
                if (extension.Equals(".sln", StringComparison.OrdinalIgnoreCase)
                    || extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase))
                {
                    hasProject = true;
                    return;
                }

                if (!hasSource && options.IsIncludedExtension(extension))
                {
                    hasSource = true;
                }
            }

            foreach (var child in directories)
            {
                if (options.IsExcludedDirectory(Path.GetFileName(child)))
                {
                    continue;
                }

                Walk(child, depth + 1);
                if (hasProject)
                {
                    return;
                }
            }
        }

        Walk(directory, 0);

        if (hasProject)
        {
            return ".csproj";
        }

        return hasSource ? "ソースのみ" : null;
    }

    /// <summary>読み込み対象になるファイルの数を数える。</summary>
    internal static int CountTargetFiles(string directory, ScanOptions options, CancellationToken cancellationToken)
    {
        var count = 0;

        void Walk(string current)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string[] files;
            string[] directories;
            try
            {
                files = Directory.GetFiles(current);
                directories = Directory.GetDirectories(current);
            }
            catch (Exception)
            {
                return;
            }

            foreach (var file in files)
            {
                if (options.IsIncludedExtension(Path.GetExtension(file)))
                {
                    count++;
                }
            }

            foreach (var child in directories)
            {
                if (!options.IsExcludedDirectory(Path.GetFileName(child)))
                {
                    Walk(child);
                }
            }
        }

        Walk(directory);
        return count;
    }

    /// <summary>
    /// 候補をまとめて登録する。1 件ずつ「読み込み → 解析 → 登録」を行い、
    /// 成功・失敗にかかわらず次へ進む。
    /// </summary>
    public List<BulkRegistrationResult> RegisterAll(IReadOnlyList<BulkCandidate> candidates,
        ScanOptions? options = null, bool skipAlreadyRegistered = true, string? note = null,
        IProgress<BulkProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var results = new List<BulkRegistrationResult>(candidates.Count);
        var total = candidates.Count;

        for (var i = 0; i < total; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var candidate = candidates[i];
            var index = i + 1;
            var stopwatch = Stopwatch.StartNew();

            if (skipAlreadyRegistered && candidate.AlreadyRegistered)
            {
                var skipped = new BulkRegistrationResult
                {
                    Name = candidate.Name,
                    FullPath = candidate.FullPath,
                    Succeeded = false,
                    SkippedReason = "同じフォルダーが登録済みのため飛ばしました。",
                    Elapsed = stopwatch.Elapsed,
                };
                results.Add(skipped);
                progress?.Report(new BulkProgress
                {
                    Index = index, Total = total, Name = candidate.Name, Phase = "スキップ", Completed = skipped,
                });
                continue;
            }

            progress?.Report(new BulkProgress
            {
                Index = index, Total = total, Name = candidate.Name, Phase = "読み込み・解析中",
            });

            try
            {
                var analysis = _registration.ScanAndAnalyze(candidate.FullPath, options, candidate.Name,
                    cancellationToken: cancellationToken);

                progress?.Report(new BulkProgress
                {
                    Index = index, Total = total, Name = candidate.Name,
                    Phase = $"登録中（{analysis.Files.Count} ファイル）",
                });

                var projectId = _projects.Save(analysis, candidate.Name, note);

                var result = new BulkRegistrationResult
                {
                    Name = candidate.Name,
                    FullPath = candidate.FullPath,
                    Succeeded = true,
                    ProjectId = projectId,
                    FileCount = analysis.Files.Count,
                    LineCount = analysis.Files.Sum(f => f.LineCount),
                    DetectedKind = analysis.DetectedKind,
                    Elapsed = stopwatch.Elapsed,
                };
                results.Add(result);
                progress?.Report(new BulkProgress
                {
                    Index = index, Total = total, Name = candidate.Name, Phase = "完了", Completed = result,
                });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // 1 件の失敗で全体を止めない。理由を残して次へ進む
                var failed = new BulkRegistrationResult
                {
                    Name = candidate.Name,
                    FullPath = candidate.FullPath,
                    Succeeded = false,
                    Error = ex.Message,
                    Elapsed = stopwatch.Elapsed,
                };
                results.Add(failed);
                progress?.Report(new BulkProgress
                {
                    Index = index, Total = total, Name = candidate.Name, Phase = "失敗", Completed = failed,
                });
            }
        }

        return results;
    }

    private HashSet<string> SafeListRegisteredPaths()
    {
        try
        {
            return _projects.ListProjects()
                .Select(p => p.RootPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
