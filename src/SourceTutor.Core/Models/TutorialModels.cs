namespace SourceTutor.Core.Models;

/// <summary>手順書 1 冊。</summary>
public sealed class TutorialDocument
{
    public int TutorialId { get; set; }
    public int ProjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string? OptionsJson { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.Now;

    public List<TutorialStep> Steps { get; } = new();
    public List<GlossaryEntry> Terms { get; } = new();

    public int StepCount => Steps.Count;
    public int ChapterCount => Steps.Select(s => s.ChapterNo).Distinct().Count();

    /// <summary>章番号・章タイトルの一覧（並び順のまま）。</summary>
    public IEnumerable<(int ChapterNo, string Title, int StepCount)> Chapters =>
        Steps.GroupBy(s => (s.ChapterNo, s.ChapterTitle))
             .OrderBy(g => g.Key.ChapterNo)
             .Select(g => (g.Key.ChapterNo, g.Key.ChapterTitle, g.Count()));

    public override string ToString() => $"{Title}（{StepCount} 手順 / {ChapterCount} 章）";
}

/// <summary>手順 1 件。画面表示・Markdown・HTML はすべてこの内容から作る。</summary>
public sealed class TutorialStep
{
    public int TutorialStepId { get; set; }
    public int TutorialId { get; set; }
    public int ChapterNo { get; set; }
    public string ChapterTitle { get; set; } = string.Empty;
    public int StepNo { get; set; }
    /// <summary>「手順 12」のような表示用ラベル。</summary>
    public string StepLabel { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public StepKind Kind { get; set; } = StepKind.Overview;
    /// <summary>この手順で作る/触るファイルの相対パス。</summary>
    public string? TargetPath { get; set; }
    public int? SourceFileId { get; set; }
    /// <summary>IDE が自動生成するファイルについての手順か。</summary>
    public bool IsIdeGenerated { get; set; }
    /// <summary>この手順のねらい（1〜2 文）。</summary>
    public string? Goal { get; set; }
    /// <summary>Visual Studio 上の操作（1 行 1 操作）。</summary>
    public List<string> IdeOperations { get; } = new();

    /// <summary>
    /// 操作欄の見出し。
    /// C# は Visual Studio の画面操作、JavaScript はターミナルとエディターの操作なので、手順ごとに切り替える。
    /// </summary>
    public string OperationsTitle { get; set; } = TutorialStep.DefaultOperationsTitle;

    public const string DefaultOperationsTitle = "Visual Studio での操作";

    /// <summary>JavaScript（npm / エディター）の手順で使う見出し。</summary>
    public const string TerminalOperationsTitle = "ターミナル / エディターでの操作";
    /// <summary>説明本文（複数段落）。</summary>
    public string? Body { get; set; }
    /// <summary>入力するコード。</summary>
    public string? CodeBlock { get; set; }
    /// <summary>コードの言語（markdown のフェンス名）。</summary>
    public string? CodeLanguage { get; set; }
    /// <summary>コードの逐条解説。</summary>
    public string? Explanation { get; set; }
    /// <summary>ここまでで確認できること。</summary>
    public List<string> CheckPoints { get; } = new();
    /// <summary>つまずきやすい点。</summary>
    public List<string> Pitfalls { get; } = new();

    public string DisplayTitle => $"{StepLabel}　{Title}";

    public override string ToString() => DisplayTitle;
}

/// <summary>手順書を作るときの指定。</summary>
public sealed class TutorialOptions
{
    /// <summary>手順書のタイトル。空なら自動生成。</summary>
    public string? Title { get; set; }
    /// <summary>学習者の想定レベル。解説の細かさが変わる。</summary>
    public TeachingDepth Depth { get; set; } = TeachingDepth.Beginner;
    /// <summary>環境準備の章を付ける。</summary>
    public bool IncludeEnvironmentChapter { get; set; } = true;
    /// <summary>IDE が自動生成するファイルの章を付ける。</summary>
    public bool IncludeIdeGeneratedChapter { get; set; } = true;
    /// <summary>データベース構築の章を付ける（.sql がある場合）。</summary>
    public bool IncludeDatabaseChapter { get; set; } = true;
    /// <summary>テストプロジェクトの手順を付ける。</summary>
    public bool IncludeTests { get; set; } = true;
    /// <summary>用語集を付ける。</summary>
    public bool IncludeGlossary { get; set; } = true;
    /// <summary>コード 1 手順あたりの最大行数。超えたら分割せず注記する。</summary>
    public int MaxCodeLines { get; set; } = 600;
    /// <summary>コードの逐条解説を付ける。</summary>
    public bool IncludeLineExplanations { get; set; } = true;
    /// <summary>ドキュメント（.md/.txt）も手順に含める。</summary>
    public bool IncludeDocuments { get; set; }

    public static TutorialOptions Default => new();
}

/// <summary>解説の細かさ。</summary>
public enum TeachingDepth
{
    /// <summary>ゼロベースの初心者。用語も操作も全部書く。</summary>
    Beginner = 0,
    /// <summary>一度は作ったことがある人。操作は要点のみ。</summary>
    Standard = 1,
    /// <summary>手順の骨格だけ。</summary>
    Outline = 2,
}
