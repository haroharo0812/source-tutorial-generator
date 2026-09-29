using System.Text;
using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// 解説のうち、ASP.NET Core（Razor）のファイルに関する部分。
/// Razor は「HTML の中に @ で C# を書く」形なので、
/// ふつうの HTML とも C# とも読み方が違う。そこを 1 ファイルにまとめている。
/// </summary>
public sealed partial class CodeExplainer
{
    /// <summary>Razor のディレクティブ（@ で始まる指示）の意味。</summary>
    private static readonly Dictionary<string, string> RazorDirectivePurposes = new(StringComparer.Ordinal)
    {
        ["page"] = "このファイルを「URL から開けるページ」にする。Razor Pages では必ず 1 行目に書く。",
        ["model"] = "このページが受け取るデータの型。ここで指定した型が、本文で Model として使える。",
        ["using"] = "このページの中で使う名前空間。C# の using と同じ。",
        ["inject"] = "登録済みのサービス（DI）を、このページで受け取る。",
        ["namespace"] = "生成されるクラスの名前空間。",
        ["inherits"] = "このページの基底クラス。共通の処理を持たせたいときに使う。",
        ["implements"] = "実装するインターフェイス（Blazor）。",
        ["layout"] = "共通の枠（レイアウト）の指定（Blazor）。",
        ["attribute"] = "生成されるクラスに付ける属性（[Authorize] など）。",
        ["section"] = "レイアウト側の @RenderSection に差し込むかたまり。",
        ["functions"] = "このページだけで使うメソッド・プロパティを書くところ。",
        ["code"] = "コンポーネントの処理を書くところ（Blazor）。",
        ["addTagHelper"] = "使えるようにするタグヘルパーの指定。ふつうは _ViewImports.cshtml に 1 回だけ書く。",
        ["removeTagHelper"] = "タグヘルパーを無効にする指定。",
        ["tagHelperPrefix"] = "タグヘルパーに付ける接頭辞の指定。",
        ["rendermode"] = "描画のしかた（サーバー / WebAssembly）の指定（Blazor）。",
        ["typeparam"] = "コンポーネントの型引数（Blazor）。",
        ["preservewhitespace"] = "空白をそのまま残すかの指定（Blazor）。",
    };

    /// <summary>よく使うタグヘルパー属性の意味。</summary>
    private static readonly (string Prefix, string Meaning)[] TagHelperPurposes =
    [
        ("asp-page-handler", "押したときに呼ばれるハンドラー名（OnPostXxx の Xxx）を指定する"),
        ("asp-page", "移動先の Razor ページを指定する。URL の組み立ては ASP.NET がやってくれる"),
        ("asp-route-", "リンクや送信先に付ける値（asp-route-id なら id）"),
        ("asp-controller", "移動先のコントローラー（MVC）"),
        ("asp-action", "移動先のアクション（MVC）"),
        ("asp-for", "モデルのどのプロパティと結び付けるか。入力欄の name / id と検証属性が自動で付く"),
        ("asp-items", "選択肢（&lt;select&gt;）に並べる一覧"),
        ("asp-validation-for", "そのプロパティの入力エラーを表示する場所"),
        ("asp-validation-summary", "入力エラーをまとめて表示する場所"),
        ("asp-append-version", "ファイルの内容が変わったときだけ、ブラウザーのキャッシュを更新させる"),
        ("asp-antiforgery", "偽造防止トークンを入れるかどうか"),
    ];

    /// <summary>launchSettings.json（F5 のときの動かし方）の読み方。</summary>
    private static void AppendLaunchSettingsExplanation(StringBuilder builder, SourceFileRecord file)
    {
        builder.AppendLine("F5（デバッグ実行）で、どの URL で待ち受け、どの環境変数を付け、ブラウザーを開くかを書いたファイルです。");
        builder.AppendLine("プロジェクトを作ったときに Visual Studio が作ります。"
                           + "[プロジェクトのプロパティ] > [デバッグ] からも編集できます。");
        builder.AppendLine("自分の開発機のための設定なので、発行（publish）したものには含まれません。");

        var profiles = LaunchSettingsParser.Parse(file.Content);
        if (profiles.Count == 0)
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine("■ このファイルに書かれている起動のしかた");
        foreach (var profile in profiles)
        {
            builder.AppendLine($"・{profile.Name}");
            if (profile.ApplicationUrl is not null)
            {
                builder.AppendLine($"　　待ち受ける URL: {profile.ApplicationUrl}"
                                   + "（この番号が使われていると起動に失敗するので、ふさがっていたら別の番号に変える）");
            }

            if (profile.Environment is not null)
            {
                builder.AppendLine($"　　ASPNETCORE_ENVIRONMENT: {profile.Environment}"
                                   + "（Development のときだけ、例外の詳細が画面に出る）");
            }

            builder.AppendLine($"　　ブラウザーを自動で開く: {(profile.LaunchBrowser ? "はい" : "いいえ")}");
        }
    }

    /// <summary>PageModel / コントローラーの C# に、ASP.NET 特有の読み方を足す。</summary>
    private static void AppendAspNetNotes(StringBuilder builder, SourceFileRecord file)
    {
        switch (file.Role)
        {
            case FileRole.RazorPageModel:
                builder.AppendLine("■ ページの処理（PageModel）の読み方");
                builder.AppendLine("・メソッドの名前で、いつ呼ばれるかが決まります。OnGet は画面を開いたとき、OnPost はフォームを送ったときです。");
                builder.AppendLine("・OnPostSave のように名前を足すと、画面側で asp-page-handler=\"Save\" と書いたボタンから呼べます。");
                builder.AppendLine("・public なプロパティは、画面（.cshtml）から Model.名前 で参照できます。");
                builder.AppendLine("・[BindProperty] を付けたプロパティには、送信された入力値が自動で入ります。");
                builder.AppendLine("・戻り値の Page() は「同じ画面をもう一度表示」、RedirectToPage(...) は「別のページへ移動」です。");
                builder.AppendLine();
                break;

            case FileRole.MvcController:
                builder.AppendLine("■ コントローラーの読み方");
                builder.AppendLine("・public なメソッド 1 つが「アクション」で、URL の 1 か所に対応します。");
                builder.AppendLine("・View(...) は画面（.cshtml）を返し、Json(...) / Ok(...) はデータをそのまま返します。");
                builder.AppendLine("・引数には、URL やフォームから来た値が自動で入ります（モデル バインド）。");
                builder.AppendLine();
                break;
        }
    }

    private void ExplainRazor(StringBuilder builder, SourceFileRecord file, AnalysisResult analysis)
    {
        analysis.RazorSyntax.TryGetValue(file.RelativePath, out var syntax);

        builder.AppendLine("■ このファイルの役割");
        builder.AppendLine(DescribeRazorPurpose(file, syntax, analysis));
        builder.AppendLine();

        if (syntax is null)
        {
            builder.AppendLine("Razor（.cshtml）は「HTML の中に @ で C# を書く」ファイルです。内容をそのまま貼り付けてください。");
            return;
        }

        if (syntax.Directives.Count > 0)
        {
            builder.AppendLine("■ 先頭の指示（ディレクティブ）");
            foreach (var directive in syntax.Directives.GroupBy(d => d.Name).Select(g => g.First()))
            {
                var meaning = RazorDirectivePurposes.TryGetValue(directive.Name, out var text)
                    ? text
                    : "Razor の指示。";
                builder.AppendLine($"・@{directive.Name}{(directive.Value.Length > 0 ? " " + directive.Value : string.Empty)}");
                builder.AppendLine($"　　{meaning}");
            }

            builder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(syntax.ModelType))
        {
            builder.AppendLine("■ 画面が受け取るデータ");
            builder.AppendLine($"このページは {syntax.ModelType} を受け取り、本文では Model という名前で使います。");
            var model = analysis.Dependencies
                .Where(d => string.Equals(d.FromPath, file.RelativePath, StringComparison.OrdinalIgnoreCase))
                .Select(d => d.ToPath)
                .FirstOrDefault(p => p is not null && p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
            if (model is not null)
            {
                builder.AppendLine($"中身は {model} に書きます（先に作っていなければ、次の手順で作ります）。");
            }

            builder.AppendLine();
        }

        if (syntax.Injects.Count > 0)
        {
            builder.AppendLine("■ 受け取っているサービス（@inject）");
            foreach (var inject in syntax.Injects)
            {
                builder.AppendLine($"・{inject}");
            }

            builder.AppendLine("　　Program.cs で登録しておいたものが、ここへ渡されます（登録漏れがあると実行時に例外になります）。");
            builder.AppendLine();
        }

        if (syntax.Sections.Count > 0)
        {
            builder.AppendLine("■ セクション");
            foreach (var section in syntax.Sections)
            {
                builder.AppendLine($"・@section {section}　… レイアウト側の @RenderSection(\"{section}\", …) の位置に差し込まれます。");
            }

            builder.AppendLine();
        }

        var tagHelpers = syntax.TagHelpers.ToList();
        if (tagHelpers.Count > 0)
        {
            builder.AppendLine("■ 使っているタグヘルパー");
            builder.AppendLine("タグヘルパーは「HTML のタグに属性を足すと、ASP.NET が中身を組み立ててくれる」仕組みです。");
            foreach (var helper in tagHelpers.Take(12))
            {
                builder.AppendLine($"・{helper}　… {DescribeTagHelper(helper)}");
            }

            if (tagHelpers.Count > 12)
            {
                builder.AppendLine($"　… ほか {tagHelpers.Count - 12} 種");
            }

            builder.AppendLine();
        }

        if (syntax.HasCodeBlock)
        {
            builder.AppendLine("■ 埋め込みの C#");
            builder.AppendLine("@{ … } の中は C# として実行されます。表示の直前に値を整えるときに使います。");
            builder.AppendLine("処理が長くなるときは .cshtml.cs 側（PageModel）へ移すと読みやすくなります。");
            builder.AppendLine();
        }

        builder.AppendLine("■ 書き方のポイント");
        foreach (var pitfall in AspNetGuide.RazorPitfalls())
        {
            builder.AppendLine($"・{pitfall}");
        }
    }

    private static string DescribeRazorPurpose(SourceFileRecord file, RazorSyntaxSummary? syntax,
        AnalysisResult analysis)
    {
        if (file.Role == FileRole.RazorLayout)
        {
            return file.FileName switch
            {
                "_Layout.cshtml" =>
                    "全ページ共通の枠です。ヘッダー・メニュー・読み込む CSS / JavaScript をここに書き、"
                    + "各ページの中身は @RenderBody() の位置に差し込まれます。",
                "_ViewStart.cshtml" =>
                    "すべてのページの実行前に読まれるファイルです。ふつうは Layout = \"_Layout\"; の 1 行だけを書き、"
                    + "全ページのレイアウトをまとめて指定します。",
                "_ViewImports.cshtml" =>
                    "すべてのページに共通で適用する @using とタグヘルパーの登録を書くファイルです。"
                    + "ここに書いておくと、各ページで毎回書かなくて済みます。",
                _ => "直接 URL では開かない、画面の土台になる Razor ファイルです（ファイル名が _ で始まるものは、それ自体をページとして開けません）。",
            };
        }

        if (syntax?.IsPage == true)
        {
            var url = TutorialBuilder.DescribePageUrl(analysis, file, null);
            return $"ブラウザーで開く画面です。URL は {url} になります（1 行目の @page があることで、URL から開けるページになります）。";
        }

        return "画面の一部として、ほかのページから呼び出される Razor ファイルです（部分ビュー・コンポーネント）。";
    }

    private static string DescribeTagHelper(string helper)
    {
        foreach (var (prefix, meaning) in TagHelperPurposes)
        {
            if (helper.StartsWith(prefix, StringComparison.Ordinal))
            {
                return meaning;
            }
        }

        return helper switch
        {
            "<partial>" => "別の .cshtml をこの場所に差し込む",
            "<environment>" => "開発中と本番で、読み込むファイルを切り替える",
            "<cache>" => "中身を一定時間だけ覚えておいて、再利用する",
            "<component>" => "Blazor のコンポーネントを埋め込む",
            _ => "ASP.NET Core が用意しているタグヘルパー",
        };
    }
}
