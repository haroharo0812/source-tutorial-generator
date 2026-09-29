using System.Text;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// JavaScript / TypeScript / Vue / HTML / CSS の解説部分。
/// C# 側と同じ順番（役割 → 読み込み → 公開するもの → 中身 → 書き方）で書く。
/// </summary>
public sealed partial class CodeExplainer
{
    /// <summary>React のフックの説明。</summary>
    private static readonly Dictionary<string, string> HookPurposes = new(StringComparer.Ordinal)
    {
        ["useState"] = "画面の中で変わる値を持つ。値を変えると、その部品だけ描き直される。",
        ["useEffect"] = "表示された後・値が変わった後に実行する処理（データの取得、購読の後始末）。",
        ["useMemo"] = "計算結果を覚えておき、元の値が変わらない限り計算し直さない。",
        ["useCallback"] = "関数を覚えておき、毎回作り直さないようにする（子の部品の無駄な再描画を防ぐ）。",
        ["useRef"] = "描き直しても値を保ち続ける入れ物。DOM 要素そのものを掴むのにも使う。",
        ["useContext"] = "離れた親から配られている値（ログイン情報など）を受け取る。",
        ["useReducer"] = "複雑な状態の変化を 1 か所（reducer）にまとめる。",
        ["useNavigate"] = "コードから画面を移動する（React Router）。",
        ["useLocation"] = "いまの URL の情報を取る（React Router）。",
        ["useParams"] = "URL の中の可変部分（/users/:id の id）を取る（React Router）。",
        ["useSearchParams"] = "URL のクエリ文字列（?a=1）を読み書きする（React Router）。",
    };

    /// <summary>Vue の API の説明。</summary>
    private static readonly Dictionary<string, string> VueApiPurposes = new(StringComparer.Ordinal)
    {
        ["ref"] = "1 つの値を持つ箱。.value で読み書きし、変えると画面が更新される。",
        ["reactive"] = "オブジェクトをまるごと監視対象にする。",
        ["computed"] = "他の値から計算して求まる値。元が変わったときだけ計算し直す。",
        ["watch"] = "指定した値が変わったときに処理を動かす。",
        ["watchEffect"] = "中で使っている値が変わるたびに処理を動かす。",
        ["onMounted"] = "画面に出た直後に 1 回だけ動く処理。",
        ["defineProps"] = "親から受け取る値の宣言（script setup の中で使う）。",
        ["defineEmits"] = "親へ知らせるイベントの宣言（script setup の中で使う）。",
    };

    /// <summary>よく使う Node.js の組み込みモジュール。</summary>
    private static readonly Dictionary<string, string> NodeModulePurposes = new(StringComparer.Ordinal)
    {
        ["node:fs"] = "ファイルの読み書き",
        ["node:fs/promises"] = "ファイルの読み書き（await で書ける版）",
        ["node:path"] = "パスの組み立てと分解",
        ["node:http"] = "HTTP サーバー・クライアント",
        ["node:url"] = "URL の解析（import.meta.url から実パスを求めるのにも使う）",
        ["node:crypto"] = "ハッシュ計算・乱数",
        ["node:test"] = "Node.js 内蔵のテスト実行（describe / it）",
        ["node:assert"] = "テストでの検証（equal / deepEqual）",
        ["node:os"] = "OS の情報（ホスト名・CPU・一時フォルダー）",
        ["node:child_process"] = "別のコマンドを起動する",
        ["fs"] = "ファイルの読み書き",
        ["path"] = "パスの組み立てと分解",
        ["http"] = "HTTP サーバー・クライアント",
        ["crypto"] = "ハッシュ計算・乱数",
    };

    /// <summary>ソースに実際に出てきたときだけ説明する「JavaScript の書き方」。</summary>
    private static readonly (string Token, string Name, string Description)[] JsSyntaxHints =
    [
        ("=>", "アロー関数", "function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。"),
        ("const ", "const", "後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。"),
        ("async ", "async / await", "時間のかかる処理を「終わるまで待つ」書き方。await は async を付けた関数の中でだけ使える。"),
        ("...", "スプレッド構文", "配列やオブジェクトを展開する。{ ...obj, a: 1 } で「元の内容＋書き換え」を作れる。"),
        ("?.", "オプショナルチェーン", "途中が null / undefined でもエラーにせず undefined を返す（a?.b?.c）。"),
        ("??", "null 合体演算子", "左が null / undefined のときだけ右を使う（a ?? 既定値）。"),
        ("`", "テンプレートリテラル", "バッククォートで囲んだ文字列。${ } の中に式を書ける。"),
        ("export ", "export / import", "ファイルの中身を他のファイルから使えるようにする（ES モジュール）。"),
        ("=> (", "JSX を返す", "括弧で囲んで JSX（HTML のような書き方）をそのまま返している。"),
        (".map(", "map", "配列の各要素から新しい配列を作る。一覧表示でよく使う。"),
        (".filter(", "filter", "条件に合う要素だけを残す。"),
        (".reduce(", "reduce", "配列を 1 つの値にまとめる（合計など）。"),
        ("JSON.stringify", "JSON.stringify", "オブジェクトを JSON の文字列にする。"),
        ("JSON.parse", "JSON.parse", "JSON の文字列をオブジェクトに戻す。"),
        ("localStorage", "localStorage", "ブラウザーに残る保存領域。文字列しか入らない。"),
        ("fetch(", "fetch", "サーバーへ HTTP 要求を送る。戻り値は Promise。"),
        ("try {", "try / catch", "失敗する可能性のある処理を囲み、失敗時の処理を書く。"),
    ];

    private void ExplainJavaScript(StringBuilder builder, SourceFileRecord file, AnalysisResult analysis)
    {
        analysis.JsSyntax.TryGetValue(file.RelativePath, out var syntax);

        builder.AppendLine("■ このファイルの役割");
        builder.AppendLine(DescribeJsPurpose(file, syntax));
        builder.AppendLine();

        if (syntax is null)
        {
            builder.AppendLine("（本文が保存されていないため、詳しい解説はありません）");
            return;
        }

        if (syntax.IsVueSfc && syntax.VueBlocks.Count > 0)
        {
            builder.AppendLine("■ .vue の構成");
            foreach (var block in syntax.VueBlocks)
            {
                builder.AppendLine($"・<{block}>　… {DescribeVueBlock(block)}");
            }

            builder.AppendLine();
        }

        if (syntax.Imports.Count > 0)
        {
            builder.AppendLine("■ 先頭の import（使う道具の読み込み）");
            foreach (var import in syntax.Imports.Take(20))
            {
                builder.AppendLine($"・{DescribeImportLine(import)}");
                var purpose = DescribeImportPurpose(import, analysis, file);
                if (purpose is not null)
                {
                    builder.AppendLine($"　　{purpose}");
                }
            }

            if (syntax.Imports.Count > 20)
            {
                builder.AppendLine($"・ほか {syntax.Imports.Count - 20} 件");
            }

            builder.AppendLine();
        }

        if (syntax.Exports.Count > 0)
        {
            builder.AppendLine("■ このファイルが公開するもの（export）");
            builder.AppendLine("　" + string.Join("、", syntax.Exports));
            builder.AppendLine("　他のファイルからは import { 名前 } または import 既定名 で読み込みます。");
            builder.AppendLine();
        }

        var elements = syntax.Elements.Where(e => e.Kind != CodeElementKind.VueBlock).ToList();
        if (elements.Count > 0)
        {
            builder.AppendLine("■ 定義している中身");
            foreach (var element in elements.Take(30))
            {
                builder.AppendLine($"・{SolutionAnalyzer.DescribeKind(element.Kind)} {element.Name}"
                                   + $"（{element.StartLine}〜{element.EndLine} 行）"
                                   + (string.IsNullOrWhiteSpace(element.Modifiers) ? string.Empty : $"　{element.Modifiers}"));
                var meaning = DescribeJsElement(element);
                if (meaning is not null)
                {
                    builder.AppendLine($"　　{meaning}");
                }

                foreach (var child in element.Children.Take(8))
                {
                    builder.AppendLine($"　　- {SolutionAnalyzer.DescribeKind(child.Kind)} {child.Name}");
                }
            }

            builder.AppendLine();
        }

        if (syntax.UsedHooks.Count > 0)
        {
            builder.AppendLine("■ 使っている React のフック");
            foreach (var hook in syntax.UsedHooks.Take(12))
            {
                builder.AppendLine(HookPurposes.TryGetValue(hook, out var purpose)
                    ? $"・{hook}　… {purpose}"
                    : $"・{hook}　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。");
            }

            builder.AppendLine();
        }

        var vueApis = VueApiPurposes.Keys
            .Where(api => syntax.ReferencedNames.Contains(api))
            .ToList();
        if (vueApis.Count > 0)
        {
            builder.AppendLine("■ 使っている Vue の API");
            foreach (var api in vueApis)
            {
                builder.AppendLine($"・{api}()　… {VueApiPurposes[api]}");
            }

            builder.AppendLine();
        }

        if (syntax.Routes.Count > 0)
        {
            builder.AppendLine("■ 受け付ける API のルート");
            foreach (var route in syntax.Routes.Take(25))
            {
                builder.AppendLine($"・{route.Method.ToUpperInvariant(),-6} {route.Path}（{route.Line} 行）");
            }

            if (syntax.Routes.Count > 25)
            {
                builder.AppendLine($"・ほか {syntax.Routes.Count - 25} 件");
            }

            builder.AppendLine();
        }

        var hints = JsSyntaxHints
            .Where(h => syntax.MaskedText.Contains(h.Token, StringComparison.Ordinal))
            // JSX は React の書き方。Vue の .vue には出てこないので混ぜない
            .Where(h => syntax.HasJsx || !h.Name.Contains("JSX", StringComparison.Ordinal))
            .Select(h => (h.Name, h.Description))
            .DistinctBy(h => h.Name)
            .Take(10)
            .ToList();
        if (hints.Count > 0)
        {
            builder.AppendLine("■ このファイルに出てくる書き方");
            foreach (var (name, description) in hints)
            {
                builder.AppendLine($"・{name}　… {description}");
            }
        }
    }

    private static string DescribeJsPurpose(SourceFileRecord file, JsSyntaxSummary? syntax)
    {
        if (syntax?.Routes.Count > 0)
        {
            return $"ブラウザーからの要求を受け取る API を {syntax.Routes.Count} 件定義しているファイルです。"
                   + "ルートごとに、受け取る値・行う処理・返す値が決まっています。";
        }

        return file.Role switch
        {
            FileRole.EntryPoint when syntax?.HasJsx == true =>
                "アプリの入口です。React の描画をここから始め、いちばん外側の部品を HTML の中へ差し込みます。",
            FileRole.EntryPoint =>
                "アプリの入口です。ここから実行が始まります。",
            FileRole.WebView =>
                "1 つの画面（ページ）を表すファイルです。画面部品を組み合わせて、その画面の見た目と操作を決めます。",
            FileRole.Component =>
                "画面部品（コンポーネント）のファイルです。ほかの画面から呼び出して使い回します。",
            FileRole.ServerRoute =>
                "サーバー側のルート（API）を定義するファイルです。",
            FileRole.Test =>
                "テストのファイルです。期待する結果を書いておき、変更で壊れていないかを確認します。",
            FileRole.BuildConfig =>
                "ビルドと開発サーバーの設定ファイルです。",
            _ when syntax?.Components.Count > 0 =>
                "画面部品を定義しているファイルです。",
            _ when syntax?.Elements.Any(e => e.Kind == CodeElementKind.Hook) == true =>
                "画面から使い回す処理（カスタムフック）をまとめたファイルです。",
            _ =>
                "処理をまとめたモジュールです。export した関数を、ほかのファイルから import して使います。",
        };
    }

    private static string DescribeImportLine(JsImportInfo import)
    {
        var names = new List<string>();
        if (!string.IsNullOrWhiteSpace(import.DefaultName))
        {
            names.Add(import.DefaultName!);
        }

        if (import.Names.Count > 0)
        {
            names.Add("{ " + string.Join(", ", import.Names) + " }");
        }

        var clause = names.Count == 0 ? string.Empty : string.Join(", ", names) + " from ";
        return import.IsRequire
            ? $"require('{import.Specifier}')"
            : $"import {clause}'{import.Specifier}'";
    }

    private static string? DescribeImportPurpose(JsImportInfo import, AnalysisResult analysis, SourceFileRecord file)
    {
        if (import.IsRelative)
        {
            var byPath = analysis.Files.ToDictionary(f => f.RelativePath, StringComparer.OrdinalIgnoreCase);
            var target = DependencyAnalyzer.ResolveImport(byPath, file.DirectoryPath, import.Specifier);
            return target is null
                ? "同じプロジェクトの別ファイル。"
                : $"同じプロジェクトの {target.RelativePath}（{FileClassifier.DescribeRole(target.Role)}）。";
        }

        var package = import.PackageName;
        if (package is null)
        {
            return null;
        }

        if (NodeModulePurposes.TryGetValue(import.Specifier, out var nodeModule))
        {
            return $"Node.js に最初から入っているモジュール。{nodeModule}。";
        }

        if (package.StartsWith("node:", StringComparison.Ordinal))
        {
            return "Node.js に最初から入っているモジュール（npm install は不要）。";
        }

        var purpose = PackageJsonParser.DescribePurpose(package, isDev: false);
        return $"npm で入れたパッケージ。{purpose}";
    }

    private static string? DescribeJsElement(CodeElementNode element) => element.Kind switch
    {
        CodeElementKind.UiComponent =>
            "画面部品。props（引数）を受け取り、表示する内容（JSX）を返します。名前は大文字で始めます。",
        CodeElementKind.Hook =>
            "カスタムフック。複数の部品で使い回す処理をまとめたもの。名前は use で始めます。",
        CodeElementKind.Class when !string.IsNullOrWhiteSpace(element.BaseTypes) =>
            $"{element.BaseTypes} を継承したクラス。",
        _ => null,
    };

    private static string DescribeVueBlock(string block)
    {
        if (block.StartsWith("template", StringComparison.Ordinal))
        {
            return "画面に出す HTML。v-if / v-for などの指示をここに書く。";
        }

        if (block.StartsWith("script", StringComparison.Ordinal))
        {
            return block.Contains("setup", StringComparison.Ordinal)
                ? "処理の部分。script setup の中で書いた変数と関数は、そのまま template から使える。"
                : "処理の部分。data / methods などを持つオブジェクトを export する。";
        }

        return block.Contains("scoped", StringComparison.Ordinal)
            ? "この部品だけに効くスタイル（scoped）。ほかの画面には影響しない。"
            : "スタイル。";
    }

    private void ExplainPackageJson(StringBuilder builder, SourceFileRecord file, AnalysisResult analysis)
    {
        if (file.Role == FileRole.LockFile)
        {
            builder.AppendLine("■ このファイルの役割");
            builder.AppendLine("npm install を実行したときに、実際に入れたパッケージの版を記録したファイルです。");
            builder.AppendLine("手で書き換えず、npm のコマンドで更新します。ソース管理には入れます"
                               + "（同じ版を再現できるようにするため）。");
            return;
        }

        var project = analysis.JsProjects.FirstOrDefault(p =>
            string.Equals(p.ProjectFilePath, file.RelativePath, StringComparison.OrdinalIgnoreCase));

        builder.AppendLine("■ このファイルの役割");
        builder.AppendLine("npm のプロジェクト定義です。名前・依存パッケージ・実行コマンドを書きます。");
        builder.AppendLine();

        if (project is null)
        {
            return;
        }

        builder.AppendLine("■ 主な項目");
        builder.AppendLine($"・name　… {project.Name}");
        if (project.ModuleType is not null)
        {
            builder.AppendLine($"・type　… {project.ModuleType}"
                               + (project.ModuleType == "module"
                                   ? "（import / export で書く。Node.js では拡張子まで書く必要がある）"
                                   : "（require / module.exports で書く）"));
        }

        if (project.NodeEngine is not null)
        {
            builder.AppendLine($"・engines.node　… {project.NodeEngine}（必要な Node.js の版）");
        }

        if (project.Scripts.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("■ scripts（npm run で呼ぶコマンド）");
            foreach (var (key, command) in project.Scripts)
            {
                builder.AppendLine($"・{key}　… {command}");
                var meaning = DescribeScript(key, command);
                if (meaning is not null)
                {
                    builder.AppendLine($"　　{meaning}");
                }
            }
        }

        if (project.Packages.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("■ 依存パッケージ");
            foreach (var package in project.Packages)
            {
                var kind = project.DevPackages.Contains(package.PackageId) ? "開発用" : "実行に必要";
                builder.AppendLine($"・{package.PackageId} {package.Version}（{kind}）");
                builder.AppendLine($"　　{package.Purpose}");
            }
        }
    }

    private static string? DescribeScript(string key, string command)
    {
        if (command.Contains("vite build", StringComparison.OrdinalIgnoreCase))
        {
            return "本番用のファイルを dist に作る。";
        }

        if (command.Trim() == "vite" || command.Contains("vite ", StringComparison.OrdinalIgnoreCase))
        {
            return "開発サーバーを起動する（保存すると自動で反映される）。";
        }

        if (command.Contains("--test", StringComparison.OrdinalIgnoreCase))
        {
            return "Node.js 内蔵のテスト実行機能でテストを動かす。";
        }

        if (command.StartsWith("node ", StringComparison.OrdinalIgnoreCase))
        {
            return "Node.js でそのファイルを実行する（サーバーの起動など）。";
        }

        return key switch
        {
            "start" => "npm start だけで実行できる（run を省略できるのは start と test）。",
            "test" => "npm test だけで実行できる。",
            _ => null,
        };
    }

    private void ExplainHtml(StringBuilder builder, SourceFileRecord file, AnalysisResult analysis)
    {
        builder.AppendLine("■ このファイルの役割");
        if (file.Role == FileRole.WebPage)
        {
            builder.AppendLine("ブラウザーが最初に読む HTML です。中身はほとんど空で、");
            builder.AppendLine("<div id=\"root\"></div> のような差し込み先と、JavaScript の読み込みだけを書きます。");
            builder.AppendLine("画面の中身は JavaScript 側（React / Vue）がここへ描きます。");
            builder.AppendLine();
            builder.AppendLine("■ 読むときの要点");
            builder.AppendLine("・<div id=\"…\"> … JavaScript がこの中へ画面を描く。id を変えたら JavaScript 側も直す。");
            builder.AppendLine("・<script type=\"module\" src=\"/src/main.jsx\"> … 入口のファイル。type=\"module\" は import が使える印。");
            builder.AppendLine("・<title> … ブラウザーのタブに出る文字。");
            return;
        }

        builder.AppendLine("画面に表示する HTML です。");
    }

    private void ExplainCss(StringBuilder builder, SourceFileRecord file)
    {
        builder.AppendLine("■ このファイルの役割");
        builder.AppendLine("見た目（色・余白・文字の大きさ・並べ方）を決めるファイルです。");
        builder.AppendLine("JavaScript 側で import './styles.css' のように読み込むと、ページ全体に適用されます。");
        builder.AppendLine();
        builder.AppendLine("■ 読むときの要点");
        builder.AppendLine("・「セレクター { プロパティ: 値; }」の並びでできている。");
        builder.AppendLine("・.クラス名 は class=\"…\" を付けた要素に効く。React では className=\"…\" と書く。");
        builder.AppendLine("・同じ要素に複数の指定が当たるときは、後に書いた方・より具体的な方が勝つ。");
    }
}
