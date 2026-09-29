using System.Text;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// 解析結果をもとに、1 ファイル分の日本語解説を組み立てる。
/// 「このファイルは何のためにあるか → 先頭の using → 宣言している型 → メンバー → 使われている文法」
/// という決まった順番で書くので、どのファイルでも同じ読み方ができる。
/// </summary>
public sealed partial class CodeExplainer
{
    /// <summary>using に出てくる名前空間が何を提供するか。</summary>
    private static readonly Dictionary<string, string> NamespacePurposes = new(StringComparer.Ordinal)
    {
        ["System"] = "文字列・数値・例外など、C# の基本の型",
        ["System.IO"] = "ファイルとフォルダーの読み書き",
        ["System.Text"] = "文字コードと StringBuilder（文字列の組み立て）",
        ["System.Text.Json"] = "JSON の読み書き",
        ["System.Text.RegularExpressions"] = "正規表現（文字列のパターン検索）",
        ["System.Linq"] = "一覧の絞り込み・並べ替え・集計（LINQ）",
        ["System.Collections.Generic"] = "List や Dictionary などの入れ物",
        ["System.Threading"] = "並行処理とキャンセル（CancellationToken）",
        ["System.Threading.Tasks"] = "非同期処理（Task / async・await）",
        ["System.Data"] = "データベース共通の型（DataTable、IsolationLevel など）",
        ["System.Diagnostics"] = "プロセス起動・ストップウォッチなどの診断機能",
        ["System.Globalization"] = "書式や文化圏（日付・数値の表記）",
        ["System.Security.Cryptography"] = "ハッシュ計算や暗号化",
        ["System.Xml.Linq"] = "XML を木構造として読み書きする（XDocument）",
        ["System.Windows.Forms"] = "Windows フォームの画面部品（Form、Button、DataGridView など）",
        ["System.Drawing"] = "色・フォント・座標・サイズなどの描画に関する型",
        ["System.ComponentModel"] = "コンポーネントの共通機構（デザイナーが使う）",
        ["Microsoft.Data.SqlClient"] = "SQL Server への接続と SQL 実行（SqlConnection / SqlCommand）",
        ["Xunit"] = "単体テストの記述（Fact / Assert）",
    };

    /// <summary>メソッド名の先頭から分かる役割。</summary>
    private static readonly (string Prefix, string Meaning)[] NamePatterns =
    [
        ("InitializeComponent", "フォームデザイナーが生成する画面部品の初期化"),
        ("Main", "プログラムの入口。ここから実行が始まる"),
        ("Dispose", "使い終わった資源（接続・ファイルなど）の後片付け"),
        ("OnLoad", "画面が表示される直前に呼ばれる処理"),
        // ASP.NET Core（Razor Pages）のハンドラー。名前で呼ばれ方が決まる
        ("OnGet", "この画面を開いたとき（GET）に呼ばれる処理。表示するデータをここで用意する"),
        ("OnPost", "フォームを送信したとき（POST）に呼ばれる処理。入力を受け取って保存・遷移する"),
        ("OnPut", "PUT で呼ばれる処理"),
        ("OnDelete", "DELETE で呼ばれる処理"),
        ("On", "何かが起きたときに呼ばれる処理（イベントの受け口）"),
        ("Try", "失敗しても例外を投げず、成功したかどうかを bool で返す形"),
        ("Get", "値を取り出す処理"),
        ("Load", "読み込む処理"),
        ("Read", "読み取る処理"),
        ("Fetch", "取ってくる処理"),
        ("Find", "条件に合うものを探す処理"),
        ("Query", "データベースへ問い合わせる処理"),
        ("Save", "保存する処理"),
        ("Insert", "新しい行を追加する処理"),
        ("Update", "既存の値を書き換える処理"),
        ("Delete", "削除する処理"),
        ("Remove", "取り除く処理"),
        ("Add", "追加する処理"),
        ("Build", "組み立てて作る処理"),
        ("Create", "新しく作る処理"),
        ("Make", "作る処理"),
        ("Parse", "文字列を解析して構造にする処理"),
        ("Analyze", "解析する処理"),
        ("Detect", "判定する処理"),
        ("Classify", "種類を判定する処理"),
        ("Resolve", "対応するものを決める処理"),
        ("Export", "外部ファイルへ書き出す処理"),
        ("Render", "表示用に組み立てる処理"),
        ("Format", "表示用の文字列に整える処理"),
        ("Describe", "説明用の文字列を返す処理"),
        ("Validate", "入力が正しいかを確かめる処理"),
        ("Ensure", "その状態になっていることを保証する処理"),
        ("Check", "確認する処理"),
        ("Scan", "順にたどって集める処理"),
        ("Walk", "階層をたどる処理"),
        ("Assign", "値を割り当てる処理"),
        ("Refresh", "表示や状態を作り直す処理"),
        ("Apply", "設定を反映する処理"),
        ("Show", "画面に表示する処理"),
        ("Open", "開く処理"),
        ("Close", "閉じる処理"),
        ("Run", "実行する処理"),
        ("Execute", "実行する処理"),
        ("Start", "開始する処理"),
        ("Stop", "停止する処理"),
        ("To", "別の形へ変換する処理"),
        ("From", "別の形から作る処理"),
        ("Is", "条件に当てはまるかを true / false で返す処理"),
        ("Has", "持っているかどうかを true / false で返す処理"),
        ("Can", "できるかどうかを true / false で返す処理"),
    ];

    private readonly IReadOnlyList<GlossaryEntry> _glossary;

    public CodeExplainer(IReadOnlyList<GlossaryEntry>? glossary = null)
    {
        _glossary = glossary ?? Array.Empty<GlossaryEntry>();
    }

    /// <summary>1 ファイル分の解説本文を作る。</summary>
    public string Explain(SourceFileRecord file, AnalysisResult analysis, TutorialOptions options)
    {
        var builder = new StringBuilder();

        switch (file.Language)
        {
            case LanguageKind.CSharp:
                ExplainCSharp(builder, file, analysis, options);
                break;
            case LanguageKind.Sql:
                ExplainSql(builder, file);
                break;
            case LanguageKind.MsBuild:
                ExplainProjectFile(builder, file, analysis);
                break;
            case LanguageKind.Json:
                if (file.Role is FileRole.PackageManifest or FileRole.LockFile)
                {
                    ExplainPackageJson(builder, file, analysis);
                }
                else
                {
                    ExplainJson(builder, file);
                }

                break;
            case LanguageKind.Solution:
                ExplainSolutionFile(builder, analysis);
                break;
            case LanguageKind.JavaScript:
            case LanguageKind.TypeScript:
            case LanguageKind.Jsx:
            case LanguageKind.Tsx:
            case LanguageKind.Vue:
                ExplainJavaScript(builder, file, analysis);
                break;
            case LanguageKind.Razor:
                ExplainRazor(builder, file, analysis);
                break;
            case LanguageKind.Html:
                ExplainHtml(builder, file, analysis);
                break;
            case LanguageKind.Css:
                ExplainCss(builder, file);
                break;
            default:
                builder.AppendLine($"このファイルは {FileClassifier.DescribeRole(file.Role)} です。内容をそのまま保存してください。");
                break;
        }

        return builder.ToString().TrimEnd();
    }

    private void ExplainCSharp(StringBuilder builder, SourceFileRecord file, AnalysisResult analysis,
        TutorialOptions options)
    {
        analysis.CSharpSyntax.TryGetValue(file.RelativePath, out var syntax);

        builder.AppendLine("■ このファイルの役割");
        builder.AppendLine(DescribeFilePurpose(file, syntax));
        builder.AppendLine();

        AppendAspNetNotes(builder, file);

        if (syntax is not null && syntax.Usings.Count > 0)
        {
            builder.AppendLine("■ 先頭の using（使う道具の宣言）");
            builder.AppendLine("ファイルの先頭に書く using は「この名前空間の型を、前置きなしで書けるようにする」という宣言です。");
            foreach (var name in syntax.Usings.Distinct())
            {
                builder.AppendLine($"・using {name};　… {DescribeNamespace(name)}");
            }

            builder.AppendLine();
        }

        if (syntax is not null && !string.IsNullOrWhiteSpace(syntax.NamespaceName))
        {
            builder.AppendLine("■ 名前空間");
            var style = syntax.IsFileScopedNamespace
                ? "末尾が ; の「ファイルスコープ名前空間」という新しい書き方です（{ } でくるむ必要がありません）"
                : "{ } でくるむ従来の書き方です";
            builder.AppendLine($"namespace {syntax.NamespaceName} … このファイルの型は、すべてこの名前空間の中に置かれます。{style}。");
            builder.AppendLine();
        }

        var types = syntax?.TypeDeclarations.ToList() ?? file.TypeDeclarations.ToList();
        if (types.Count > 0)
        {
            builder.AppendLine("■ 宣言している型");
            foreach (var type in types)
            {
                AppendTypeExplanation(builder, type, options);
            }
        }

        if (options.IncludeLineExplanations && types.Count > 0)
        {
            builder.AppendLine("■ 行ごとの読み進め方");
            foreach (var line in BuildWalkthrough(file, syntax))
            {
                builder.AppendLine(line);
            }

            builder.AppendLine();
        }

        var features = DetectFeatures(syntax?.MaskedText ?? file.Content);
        if (features.Count > 0)
        {
            builder.AppendLine("■ このファイルに出てくる C# の書き方");
            foreach (var feature in features)
            {
                builder.AppendLine($"・{feature.Term}　… {feature.Description}");
            }

            builder.AppendLine();
        }

        var dependencies = analysis.Dependencies
            .Where(d => d.Kind == DependencyKind.TypeReference
                        && string.Equals(d.FromPath, file.RelativePath, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (dependencies.Count > 0)
        {
            builder.AppendLine("■ このファイルが使っている、自分で作った型");
            foreach (var dependency in dependencies.OrderBy(d => d.ToPath, StringComparer.OrdinalIgnoreCase))
            {
                builder.AppendLine($"・{dependency.Detail}（{dependency.ToPath}）");
            }

            builder.AppendLine("これらは、この手順より前に作成済みです。まだ作っていない型を使うと、ビルド時に「型または名前空間の名前が見つかりません」と出ます。");
            builder.AppendLine();
        }
    }

    private void AppendTypeExplanation(StringBuilder builder, CodeElementNode type, TutorialOptions options)
    {
        var kindName = SolutionAnalyzer.DescribeKind(type.Kind);
        builder.AppendLine($"● {kindName} {type.Name}");
        if (!string.IsNullOrWhiteSpace(type.DocComment))
        {
            builder.AppendLine($"　目的: {type.DocComment}");
        }

        if (!string.IsNullOrWhiteSpace(type.Modifiers))
        {
            builder.AppendLine($"　修飾子: {type.Modifiers}　… {DescribeModifiers(type.Modifiers)}");
        }

        var bases = type.BaseTypeList.ToList();
        if (bases.Count > 0)
        {
            builder.AppendLine($"　継承・実装: {string.Join(", ", bases)}　… {DescribeBaseTypes(bases)}");
        }

        builder.AppendLine($"　場所: {type.StartLine} 行目 〜 {type.EndLine} 行目");

        var members = type.Children;
        if (members.Count == 0)
        {
            builder.AppendLine();
            return;
        }

        if (type.Kind == CodeElementKind.Enum)
        {
            builder.AppendLine($"　選択肢（{members.Count} 件）: {string.Join("、", members.Select(m => m.Name))}");
            builder.AppendLine("　enum は「決まった選択肢に名前を付けた型」です。数値の代わりに名前で書けるので、取り違えを防げます。");
            builder.AppendLine();
            return;
        }

        var groups = members.GroupBy(m => m.Kind).OrderBy(g => (int)g.Key);
        builder.AppendLine($"　メンバー: {string.Join("、", groups.Select(g => $"{SolutionAnalyzer.DescribeKind(g.Key)} {g.Count()} 件"))}");

        if (options.Depth == TeachingDepth.Outline)
        {
            builder.AppendLine();
            return;
        }

        foreach (var member in members)
        {
            var description = !string.IsNullOrWhiteSpace(member.DocComment)
                ? member.DocComment!
                : DescribeByName(member);
            builder.AppendLine($"　　- {SolutionAnalyzer.DescribeKind(member.Kind)} {member.Name}（{member.StartLine} 行目）… {description}");
        }

        builder.AppendLine();
    }

    /// <summary>行番号つきの読み進め方（逐条解説の骨格）。</summary>
    internal static List<string> BuildWalkthrough(SourceFileRecord file, CSharpSyntaxSummary? syntax)
    {
        var lines = new List<string>();
        if (syntax is null)
        {
            return lines;
        }

        if (syntax.Usings.Count > 0)
        {
            lines.Add($"・1 〜 {syntax.Usings.Count} 行目あたり: using の並び。使う道具を宣言している部分です。");
        }

        foreach (var element in syntax.Flatten()
                     .Where(e => e.Kind != CodeElementKind.Namespace && e.Kind != CodeElementKind.EnumMember)
                     .OrderBy(e => e.StartLine))
        {
            var range = element.StartLine == element.EndLine
                ? $"{element.StartLine} 行目"
                : $"{element.StartLine} 〜 {element.EndLine} 行目";
            var description = !string.IsNullOrWhiteSpace(element.DocComment)
                ? element.DocComment!
                : DescribeByName(element);
            lines.Add($"・{range}: {SolutionAnalyzer.DescribeKind(element.Kind)} {element.Name} … {description}");
        }

        return lines;
    }

    /// <summary>ファイルの役割を 1〜3 文で述べる。</summary>
    internal static string DescribeFilePurpose(SourceFileRecord file, CSharpSyntaxSummary? syntax)
    {
        var layer = FileClassifier.DescribeLayer(file.Layer);
        var role = FileClassifier.DescribeRole(file.Role);
        var head = $"{file.RelativePath} は「{layer}」にあたる{role}です。";

        var types = syntax?.TypeDeclarations.ToList() ?? new List<CodeElementNode>();
        if (types.Count == 1)
        {
            var type = types[0];
            var doc = string.IsNullOrWhiteSpace(type.DocComment) ? string.Empty : $" 役割は「{type.DocComment}」です。";
            return head + $" {SolutionAnalyzer.DescribeKind(type.Kind)} {type.Name} を 1 つ宣言しています。{doc}";
        }

        if (types.Count > 1)
        {
            return head + $" 関連する型を {types.Count} 件（{string.Join("、", types.Select(t => t.Name))}）まとめて宣言しています。"
                        + "関係の近い型を 1 ファイルにまとめると、後から探しやすくなります。";
        }

        return file.Role switch
        {
            FileRole.EntryPoint => head + " アプリを起動したときに最初に動くコードが書かれています。",
            FileRole.Designer => head + " Visual Studio のフォームデザイナーが自動で書き換えるファイルです。",
            _ => head,
        };
    }

    /// <summary>
    /// 名前が「その語」で始まっているか。語の切れ目（次が大文字か終端）まで見て、
    /// TotalLines を To + talLines と読んでしまうような誤判定を防ぐ。
    /// </summary>
    internal static bool StartsWithWord(string name, string prefix)
    {
        if (!name.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        return name.Length == prefix.Length
               || char.IsUpper(name[prefix.Length])
               || name[prefix.Length] is '_' or '[';
    }

    internal static string DescribeNamespace(string name)
    {
        if (NamespacePurposes.TryGetValue(name, out var purpose))
        {
            return purpose;
        }

        // 自作の名前空間（プロジェクト名で始まるもの）はそのまま案内する
        var parts = name.Split('.');
        if (parts.Length >= 2)
        {
            return $"このソリューションの中の {parts[^1]} 関連の型";
        }

        return "この名前空間の型";
    }

    internal static string DescribeModifiers(string modifiers)
    {
        var notes = new List<string>();
        foreach (var modifier in modifiers.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            notes.Add(modifier switch
            {
                "public" => "どこからでも使える",
                "internal" => "同じプロジェクトの中だけで使える",
                "private" => "そのクラスの中だけで使える",
                "protected" => "自分と継承先だけで使える",
                "file" => "同じファイルの中だけで使える",
                "static" => "インスタンスを作らずに使う",
                "sealed" => "これ以上継承させない",
                "abstract" => "そのままでは使えず、継承して完成させる",
                "partial" => "同じ型を複数ファイルに分けて書いている",
                "readonly" => "作った後は書き換えられない",
                "const" => "コンパイル時に決まる定数",
                "async" => "非同期（await を使える）",
                "override" => "継承元の処理を上書きしている",
                "virtual" => "継承先で上書きできる",
                "required" => "初期化時に必ず値を入れる",
                _ => modifier,
            });
        }

        return string.Join("／", notes);
    }

    internal static string DescribeBaseTypes(IReadOnlyList<string> bases)
    {
        var notes = new List<string>();
        foreach (var name in bases)
        {
            var simple = CSharpParser.StripGenerics(name);
            notes.Add(simple switch
            {
                "Form" => "Form を継承しているので、これ 1 つが 1 つのウィンドウになる",
                "UserControl" => "UserControl を継承しているので、フォームに貼り付けて使う部品になる",
                "IDisposable" => "IDisposable を実装しているので、使い終わりに Dispose で後片付けが必要",
                "IEquatable" => "値が等しいかを自分で判定できるようにしている",
                "EventArgs" => "イベントで渡すデータを表す",
                "Exception" => "独自の例外を定義している",
                _ when simple.StartsWith('I') && simple.Length > 1 && char.IsUpper(simple[1]) =>
                    $"{simple} で決められたメンバーを必ず持つ",
                _ => $"{simple} の機能を受け継ぐ",
            });
        }

        return string.Join("／", notes);
    }

    /// <summary>メソッド名などから役割を推測した説明。</summary>
    internal static string DescribeByName(CodeElementNode element)
    {
        var name = element.Name;

        // プロパティやフィールドに動詞の推測を当てると外れる（TotalLines を「To…」と読むなど）。
        // true / false を表す Is・Has・Can だけは、そのまま説明に使える
        if (element.Kind is CodeElementKind.Property or CodeElementKind.Field)
        {
            foreach (var prefix in new[] { "Is", "Has", "Can" })
            {
                if (StartsWithWord(name, prefix))
                {
                    return "その状態に当てはまるかどうかを true / false で表す値";
                }
            }

            return element.Kind == CodeElementKind.Property
                ? "この型が持つ値の出し入れ口"
                : "この型が内部で持つ値";
        }

        foreach (var (prefix, meaning) in NamePatterns)
        {
            if (StartsWithWord(name, prefix))
            {
                return meaning;
            }
        }

        if (name.EndsWith("_Click", StringComparison.Ordinal))
        {
            return "ボタンが押されたときに呼ばれる処理";
        }

        if (name.EndsWith("Changed", StringComparison.Ordinal))
        {
            return "値が変わったときに呼ばれる処理";
        }

        return element.Kind switch
        {
            CodeElementKind.Constructor => "この型を new したときに 1 回だけ動く初期化処理",
            CodeElementKind.Property => "この型が持つ値の出し入れ口",
            CodeElementKind.Field => "この型が内部で持つ値",
            CodeElementKind.Event => "外部に通知するための出来事",
            CodeElementKind.Method => "この型が提供する処理",
            _ => SolutionAnalyzer.DescribeKind(element.Kind),
        };
    }

    /// <summary>ソース内に出てくる文法・用語を、用語集から選び出す。</summary>
    public List<GlossaryEntry> DetectFeatures(string maskedText)
    {
        var result = new List<GlossaryEntry>();
        if (string.IsNullOrEmpty(maskedText))
        {
            return result;
        }

        foreach (var term in _glossary)
        {
            if (string.IsNullOrWhiteSpace(term.DetectToken) || term.Category is "VS操作" or "設計")
            {
                continue;
            }

            if (maskedText.Contains(term.DetectToken, StringComparison.Ordinal))
            {
                result.Add(term);
            }
        }

        return result;
    }

    private static void ExplainSql(StringBuilder builder, SourceFileRecord file)
    {
        var summary = SqlScriptParser.Parse(file.Content);
        builder.AppendLine("■ このスクリプトがすること");

        if (summary.Databases.Count > 0)
        {
            builder.AppendLine($"・データベースを作る: {string.Join("、", summary.Databases)}");
        }

        if (summary.Tables.Count > 0)
        {
            builder.AppendLine($"・テーブルを {summary.Tables.Count} 件作る");
        }

        foreach (var (kind, name) in summary.Modules)
        {
            builder.AppendLine($"・{kind} を作る: {name}");
        }

        if (summary.HasInsert || summary.HasMerge)
        {
            builder.AppendLine("・初期データを入れる（MERGE を使っているので、何度実行しても同じ結果になります）");
        }

        if (summary.BatchCount > 0)
        {
            builder.AppendLine($"・GO が {summary.BatchCount} 個あります。GO は「ここまでを 1 まとめとして送る」という区切りで、SQL の命令ではありません。");
        }

        builder.AppendLine();

        if (summary.Tables.Count > 0)
        {
            builder.AppendLine("■ テーブルの内容");
            foreach (var table in summary.Tables)
            {
                builder.AppendLine($"● {table.Name}（{table.Columns.Count} 列、{table.StartLine} 行目）");
                foreach (var column in table.Columns.Take(40))
                {
                    builder.AppendLine($"　　- {column}");
                }

                if (table.Columns.Count > 40)
                {
                    builder.AppendLine($"　　… ほか {table.Columns.Count - 40} 列");
                }

                var notes = new List<string>();
                if (table.HasIdentity)
                {
                    notes.Add("IDENTITY で連番を自動採番します");
                }

                if (table.HasPrimaryKey)
                {
                    notes.Add("PRIMARY KEY で 1 行を特定できるようにしています");
                }

                if (table.HasForeignKey)
                {
                    notes.Add("FOREIGN KEY で親の表に無い値が入らないようにしています");
                }

                if (notes.Count > 0)
                {
                    builder.AppendLine($"　　（{string.Join("／", notes)}）");
                }

                builder.AppendLine();
            }
        }
    }

    private static void ExplainProjectFile(StringBuilder builder, SourceFileRecord file, AnalysisResult analysis)
    {
        var descriptor = analysis.Projects.FirstOrDefault(p =>
            string.Equals(p.ProjectFilePath, file.RelativePath, StringComparison.OrdinalIgnoreCase));
        builder.AppendLine("■ プロジェクトファイル（.csproj）とは");
        builder.AppendLine("「何を、どの .NET 向けに、どんな設定でビルドするか」を書いた設計指示書です。");
        builder.AppendLine("Visual Studio でプロジェクトを作ると自動で作られ、NuGet の追加や参照の追加でも自動で書き換わります。");
        builder.AppendLine("ここでは、手順どおりに作ったあと、この内容と同じになっているかを確認してください。");
        builder.AppendLine();

        if (descriptor is null)
        {
            return;
        }

        builder.AppendLine("■ 設定の意味");
        foreach (var (key, value) in descriptor.Properties)
        {
            builder.AppendLine($"・{key} = {value}　… {DescribeMsBuildProperty(key, value)}");
        }

        builder.AppendLine();

        if (descriptor.Packages.Count > 0)
        {
            builder.AppendLine("■ 参照している NuGet パッケージ");
            foreach (var package in descriptor.Packages)
            {
                builder.AppendLine($"・{package.PackageId} {package.Version}　… {package.Purpose}");
            }

            builder.AppendLine();
        }

        if (descriptor.ProjectReferences.Count > 0)
        {
            builder.AppendLine("■ 参照している他プロジェクト");
            foreach (var reference in descriptor.ProjectReferences)
            {
                builder.AppendLine($"・{reference}");
            }

            builder.AppendLine("参照を付けると、相手のプロジェクトで public にした型を使えるようになります。");
            builder.AppendLine();
        }
    }

    internal static string DescribeMsBuildProperty(string key, string value) => key switch
    {
        "TargetFramework" => $"どの .NET 向けにビルドするか。{value} は{(value.Contains("windows") ? " Windows 専用（画面がある、または Windows の API を使う）" : " OS を問わない")}指定です。",
        "TargetFrameworks" => "複数の .NET 向けに同時にビルドする指定です。",
        "OutputType" => value switch
        {
            "WinExe" => "画面のある実行ファイル（コンソールウィンドウを出さない .exe）を作ります。",
            "Exe" => "コンソールから実行する .exe を作ります。",
            _ => "他のプロジェクトから参照される .dll を作ります。",
        },
        "UseWindowsForms" => "Windows フォームの機能を使う指定。true にすると Form などが使えるようになります。",
        "UseWPF" => "WPF の機能を使う指定です。",
        "ImplicitUsings" => "enable にすると System や System.Linq の using を書かなくても使えるようになります。",
        "Nullable" => "enable にすると「null が入るかもしれない場所」をコンパイラが警告してくれます。",
        "LangVersion" => "使う C# の文法バージョン。latest は最新を使う指定です。",
        "RootNamespace" => "新しいファイルを追加したときに既定で付く名前空間です。",
        "AssemblyName" => "出力される .dll / .exe のファイル名です。",
        "IsPackable" => "NuGet パッケージとして配布するかどうか。テストプロジェクトでは false にします。",
        "InvariantGlobalization" => "false にすると日本語の並び順や書式を正しく扱えます。",
        "ApplicationHighDpiMode" => "高解像度ディスプレイでの表示方法。PerMonitorV2 にすると画面ごとの拡大率に追従します。",
        "ApplicationDefaultFont" => "画面全体の既定フォントです。",
        "SatelliteResourceLanguages" => "取り込む多言語リソースを絞る指定です（出力を小さくできます）。",
        "InternalsVisibleTo" => "internal のメンバーを指定したプロジェクト（ふつうはテスト）から見えるようにします。",
        _ => "プロジェクトの設定値です。",
    };

    private static void ExplainJson(StringBuilder builder, SourceFileRecord file)
    {
        builder.AppendLine("■ この設定ファイルの役割");
        if (file.FileName.Equals("appsettings.json", StringComparison.OrdinalIgnoreCase))
        {
            builder.AppendLine("接続文字列などの「環境によって変わる値」を、コードから切り離して置くためのファイルです。");
            builder.AppendLine("値を変えるだけで接続先を差し替えられるので、コードを直してビルドし直す必要がありません。");
            builder.AppendLine("プロジェクトのプロパティで「出力ディレクトリにコピー」を設定しないと、実行時に見つからない点に注意してください。");
            builder.AppendLine("ASP.NET Core では、実行時にこのファイルが自動で読み込まれます"
                               + "（開発中は appsettings.Development.json の値が優先されます）。");
        }
        else if (LaunchSettingsParser.IsLaunchSettings(file.RelativePath))
        {
            AppendLaunchSettingsExplanation(builder, file);
        }
        else
        {
            builder.AppendLine("JSON 形式の設定・データファイルです。{ } が 1 つのまとまり、\"名前\": 値 が 1 項目です。");
        }

        builder.AppendLine();
        builder.AppendLine("■ 書き方の注意");
        builder.AppendLine("・末尾のカンマは書けません（書くと読み込み時にエラーになります）。");
        builder.AppendLine("・\\ は \\\\ と 2 つ重ねて書きます（\\SQLEXPRESS は \\\\SQLEXPRESS）。");
    }

    private static void ExplainSolutionFile(StringBuilder builder, AnalysisResult analysis)
    {
        builder.AppendLine("■ ソリューションファイル（.sln）とは");
        builder.AppendLine("複数のプロジェクトをまとめる「目次」です。プログラムそのものは入っていません。");
        builder.AppendLine("Visual Studio でソリューションを作り、プロジェクトを追加していくと自動で書き換わります。");
        builder.AppendLine("手で書くファイルではないので、中身の確認だけで構いません。");
        builder.AppendLine();
        if (analysis.Solution is not null && analysis.Solution.ProjectPaths.Count > 0)
        {
            builder.AppendLine("■ このソリューションに含まれるプロジェクト");
            foreach (var path in analysis.Solution.ProjectPaths)
            {
                builder.AppendLine($"・{path}");
            }
        }
    }
}
