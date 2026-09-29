namespace SourceTutor.Core.Models;

/// <summary>一括登録の候補になったフォルダー 1 件。</summary>
public sealed class BulkCandidate
{
    /// <summary>フォルダーの絶対パス。</summary>
    public string FullPath { get; init; } = string.Empty;

    /// <summary>プロジェクト名に使うフォルダー名。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>探索したルートからの相対パス。</summary>
    public string RelativePath { get; init; } = string.Empty;

    /// <summary>候補と判断した根拠（.sln / .csproj / ソースのみ）。</summary>
    public string Marker { get; init; } = string.Empty;

    /// <summary>読み込み対象になるファイルの数（概算）。</summary>
    public int FileCount { get; init; }

    /// <summary>同じルートパスで既に登録済みか。</summary>
    public bool AlreadyRegistered { get; set; }

    public override string ToString() => $"{Name}（{FileCount} ファイル / {Marker}）";
}

/// <summary>一括登録の進み具合。</summary>
public sealed class BulkProgress
{
    /// <summary>いま何件目か（1 始まり）。</summary>
    public int Index { get; init; }

    /// <summary>全体の件数。</summary>
    public int Total { get; init; }

    /// <summary>処理中のフォルダー名。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>「読み込み中」「解析中」「登録中」などの状態。</summary>
    public string Phase { get; init; } = string.Empty;

    /// <summary>1 件終わったときだけ入る結果。</summary>
    public BulkRegistrationResult? Completed { get; init; }

    public int PercentComplete => Total <= 0 ? 0 : (int)Math.Round(100.0 * (Index - 1) / Total);

    public override string ToString() => $"[{Index}/{Total}] {Name} … {Phase}";
}

/// <summary>一括登録の結果 1 件。</summary>
public sealed class BulkRegistrationResult
{
    public string Name { get; init; } = string.Empty;
    public string FullPath { get; init; } = string.Empty;
    public bool Succeeded { get; init; }
    public int ProjectId { get; init; }
    public int FileCount { get; init; }
    public int LineCount { get; init; }
    public string? DetectedKind { get; init; }
    public string? Error { get; init; }
    public TimeSpan Elapsed { get; init; }

    /// <summary>登録せずに飛ばした場合の理由（重複など）。</summary>
    public string? SkippedReason { get; init; }

    public bool Skipped => SkippedReason is not null;

    public string StatusText => Skipped ? "スキップ" : Succeeded ? "成功" : "失敗";

    public override string ToString() => $"{Name}: {StatusText}";
}
