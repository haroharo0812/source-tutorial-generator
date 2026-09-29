using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// JavaScript（Node.js / npm / Visual Studio Code）の操作を、初心者がそのまま追える文章にする。
/// C# 側の <see cref="VisualStudioGuide"/> と同じ役割で、
/// 「どこを開いて、何と入力して、何を押すか」まで書く。
///
/// ブラウザーアプリは Visual Studio のような「画面のデザイナー」を使わず、
/// ターミナルのコマンドとテキストエディターで作るので、操作の書き方もそれに合わせる。
/// </summary>
public static class NodeGuide
{
    public const string EditorName = "Visual Studio Code";

    /// <summary>Node.js のインストール。</summary>
    public static List<string> InstallNode(string? requiredVersion) =>
    [
        "ブラウザーで https://nodejs.org/ja を開く。",
        requiredVersion is null
            ? "[LTS]（長期サポート版）と書かれた方のボタンを押して、インストーラーをダウンロードする。"
            : $"このアプリは Node.js {requiredVersion} が必要。[LTS] が条件を満たしていればそれを、足りなければ [Current] を選ぶ。",
        "ダウンロードした .msi を実行し、既定のまま [Next] を押していく（「Add to PATH」のチェックは付けたままにする）。",
        "インストールが終わったら、いったんターミナル（コマンド プロンプト / PowerShell）を開き直す。",
        "node -v と入力して Enter。v22.x のようにバージョンが出れば成功。",
        "npm -v と入力して Enter。10.x のように出れば、パッケージ管理の npm も使える。",
    ];

    /// <summary>エディター（VS Code）の用意。</summary>
    public static List<string> InstallEditor(WebFramework framework) =>
    [
        $"ブラウザーで https://code.visualstudio.com/ を開き、[Download for Windows] を押す。",
        "ダウンロードしたインストーラーを実行する。「PATH への追加」にチェックが入っていることを確認して進める。",
        $"{EditorName} を起動し、左端の [拡張機能]（四角が 4 つのアイコン）を開く。",
        framework switch
        {
            WebFramework.React => "検索ボックスに「ES7+ React」と入力し、[ES7+ React/Redux/React-Native snippets] を入れると JSX の入力が楽になる（任意）。",
            WebFramework.Vue => "検索ボックスに「Vue」と入力し、[Vue - Official] を入れる（.vue ファイルの色分けと補完に必要）。",
            _ => "検索ボックスに「JavaScript」と入力し、必要な拡張機能を入れる（任意）。",
        },
        "[ファイル] > [フォルダーを開く] で、これから作る作業用フォルダーを開けるようにしておく。",
    ];

    /// <summary>作業フォルダーとターミナルの開き方。</summary>
    public static List<string> OpenTerminal(string folderName) =>
    [
        $"エクスプローラーで、作業用のフォルダー（例: C:\\work\\{folderName}）を作る。深い階層や日本語を含むパスは避ける。",
        $"{EditorName} で [ファイル] > [フォルダーを開く] を選び、作ったフォルダーを開く。",
        "[表示] > [ターミナル]（または Ctrl+@）でターミナルを開く。以降のコマンドはここに入力する。",
        "ターミナルの左側に、いま開いているフォルダーのパスが出ていることを確認する。",
    ];

    /// <summary>プロジェクトを作る（Vite の雛形 / 素の npm）。</summary>
    public static List<string> CreateProject(ProjectDescriptor project, string folderName)
    {
        var name = string.IsNullOrWhiteSpace(project.Name) ? folderName : project.Name;

        if (project.IsWorkspaceRoot)
        {
            var lines = new List<string>
            {
                "いちばん上のフォルダー（作業フォルダー直下）で npm init -y と入力して Enter。package.json ができる。",
                "できた package.json を開き、\"scripts\" に次の行を書く（npm install は要らない）。",
            };

            lines.AddRange(project.Scripts.Select(s => $"　\"{s.Key}\": \"{s.Value}\""));
            lines.Add("依存パッケージ（dependencies）はここには書かない。中のフォルダーの package.json に書く。");
            return lines;
        }

        if (project.BuildTool == "vite")
        {
            var template = project.Framework == WebFramework.Vue ? "vue" : "react";
            return
            [
                $"ターミナルで次を実行する: npm create vite@latest {name} -- --template {template}",
                "「Ok to proceed? (y)」と聞かれたら y を入力して Enter。",
                $"作られた {name} フォルダーへ移動する: cd {name}",
                "npm install と入力して Enter。package.json に書かれたパッケージが node_modules に入る（数十秒かかる）。",
                "npm run dev と入力して Enter。http://localhost:5173/ が出たらブラウザーで開き、雛形の画面が出ることを確認する。",
                "確認できたらターミナルで Ctrl+C を押して、いったん開発サーバーを止める。",
                $"{EditorName} で、この後の手順に合わせて src の中身を作り替えていく。",
            ];
        }

        return
        [
            $"ターミナルで作業フォルダーに移動し、npm init -y と入力して Enter。package.json が作られる。",
            project.ModuleType == "module"
                ? "package.json を開き、\"type\": \"module\" の行を足す（import / export を使うため）。"
                : "package.json はそのまま（require / module.exports を使う書き方になる）。",
            "この後の手順で、必要なパッケージを npm install で足していく。",
        ];
    }

    /// <summary>package.json の中身を確認する手順。</summary>
    public static List<string> ReviewPackageJson(ProjectDescriptor project)
    {
        var lines = new List<string>
        {
            $"{EditorName} の左のエクスプローラーで package.json を開く。",
            "name（プロジェクト名）と version を確認する。",
        };

        if (project.ModuleType is not null)
        {
            lines.Add($"\"type\": \"{project.ModuleType}\" があることを確認する。"
                      + (project.ModuleType == "module"
                          ? "import / export（ES モジュール）で書く設定。"
                          : "require / module.exports（CommonJS）で書く設定。"));
        }

        if (project.NodeEngine is not null)
        {
            lines.Add($"\"engines\": {{ \"node\": \"{project.NodeEngine}\" }} を書いておくと、"
                      + "必要な Node.js のバージョンが他の人にも伝わる。");
        }

        foreach (var (key, command) in project.Scripts)
        {
            lines.Add($"\"scripts\" の \"{key}\": \"{command}\" … npm run {key} で実行できる"
                      + (key is "start" or "test" ? $"（npm {key} でも可）。" : "。"));
        }

        return lines;
    }

    /// <summary>パッケージを入れる。</summary>
    public static List<string> AddPackages(IEnumerable<PackageReferenceInfo> packages, bool isDev)
    {
        var list = packages.ToList();
        if (list.Count == 0)
        {
            return [];
        }

        var names = string.Join(' ', list.Select(p => p.PackageId));
        var command = isDev ? $"npm install --save-dev {names}" : $"npm install {names}";

        return
        [
            $"ターミナルで次を実行する: {command}",
            "終わると package.json の "
            + (isDev ? "\"devDependencies\"" : "\"dependencies\"")
            + " に追加され、node_modules の中に本体が入る。",
            "package-lock.json も自動で更新される（実際に入れた版の記録。手では書き換えない）。",
        ];
    }

    /// <summary>フォルダーを作る。</summary>
    public static List<string> CreateFolder(string folderPath) =>
    [
        $"{EditorName} の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。",
        $"フォルダー名に {folderPath.Split('\\').Last()} と入力して Enter。",
        $"（ターミナル派なら mkdir {folderPath.Replace('\\', '/')} でも同じ）",
    ];

    /// <summary>ファイルを 1 つ追加する。</summary>
    public static List<string> AddFile(SourceFileRecord file, string? note = null)
    {
        var directory = file.DirectoryPath;
        var lines = new List<string>
        {
            directory.Length == 0
                ? $"{EditorName} の左のエクスプローラーで、いちばん上のフォルダー名の右にある [新しいファイル] のアイコンを押す。"
                : $"{EditorName} の左のエクスプローラーで {directory} フォルダーを右クリックし、[新しいファイル] を選ぶ。",
            $"ファイル名に {file.FileName} と入力して Enter。",
        };

        lines.Add(DescribeExtension(file));

        if (note is not null)
        {
            lines.Add(note);
        }

        lines.Add("下のコードをそのまま貼り付けて、Ctrl+S で保存する。");
        return lines;
    }

    /// <summary>拡張子の意味を 1 行で説明する。</summary>
    private static string DescribeExtension(SourceFileRecord file) => file.Language switch
    {
        LanguageKind.Jsx => ".jsx は「JavaScript の中に HTML のようなタグ（JSX）を書けるファイル」。React の画面部品に使う。",
        LanguageKind.Tsx => ".tsx は JSX に型（TypeScript）を足したファイル。",
        LanguageKind.Vue => ".vue は「1 つのファイルに template / script / style をまとめて書く」Vue の書き方。",
        LanguageKind.TypeScript => ".ts は型を書ける JavaScript。ビルド時に型の誤りを見つけられる。",
        LanguageKind.Css => ".css は見た目（色・余白・並べ方）を決めるファイル。",
        LanguageKind.Html => ".html はブラウザーが最初に読むファイル。ここから JavaScript が読み込まれる。",
        LanguageKind.Json => ".json は設定やデータを書く形式。コメントは書けない。",
        _ => ".js はそのままブラウザーや Node.js が読める JavaScript のファイル。",
    };

    /// <summary>ビルド（本番用のファイルを作る）。</summary>
    public static List<string> Build(ProjectDescriptor? project)
    {
        var script = project is null ? null : PackageJsonParser.FindScript(project, "build");
        if (script is null)
        {
            return
            [
                "このプロジェクトにはビルドの手順がない（そのまま node で実行できる）。",
                "文法の誤りは、実行したときにエラーとして出る。",
            ];
        }

        return
        [
            $"ターミナルで npm run {script} と入力して Enter。",
            "dist フォルダーに、本番用にまとめられたファイルが作られる。",
            "「built in ○○ms」のように表示されれば成功。赤いエラーが出たら、ファイル名と行番号が出ているので、そこを直してもう一度実行する。",
            "dist の中身は毎回作り直されるので、手で編集しない。",
        ];
    }

    /// <summary>開発サーバーで動かす。</summary>
    public static List<string> Run(ProjectDescriptor? project, bool hasServer)
    {
        var lines = new List<string>();
        var devScript = project is null ? null : PackageJsonParser.FindScript(project, "dev", "start", "serve");

        if (devScript is null)
        {
            lines.Add("ターミナルで node （起動ファイル名） と入力して Enter。");
        }
        else
        {
            lines.Add($"ターミナルで npm run {devScript} と入力して Enter。");
            lines.Add("「Local: http://localhost:5173/」のような行が出る。Ctrl を押しながらそのリンクを押すとブラウザーで開く。");
            lines.Add("ソースを保存すると、ブラウザーが自動で更新される（ホットリロード）。");
        }

        if (hasServer)
        {
            lines.Add("API サーバーが別にある場合は、もう 1 つターミナルを開いて（[ターミナル] > [新しいターミナル]）、そちらで npm start を実行する。");
            lines.Add("画面とサーバーの 2 つが同時に動いている状態が正しい。片方だけだと、画面は出るがデータが出ない。");
        }

        lines.Add("止めるときは、そのターミナルで Ctrl+C を押す。");
        return lines;
    }

    /// <summary>画面を持たないサーバーを起動する。</summary>
    public static List<string> RunServer(ProjectDescriptor? project)
    {
        var script = project is null ? null : PackageJsonParser.FindScript(project, "start", "dev", "serve");
        var lines = new List<string>();

        if (script is null)
        {
            lines.Add("ターミナルで node src/index.js と入力して Enter（起動ファイルの名前は作ったものに合わせる）。");
        }
        else
        {
            var command = project!.Scripts[script];
            lines.Add(script == "start"
                ? $"ターミナルで npm start と入力して Enter（中身は {command} が動く）。"
                : $"ターミナルで npm run {script} と入力して Enter（中身は {command} が動く）。");
        }

        lines.Add("ターミナルに「待ち受けポート」のログが出たら起動できている。この画面はそのままにしておく。");
        lines.Add("別のターミナル（[ターミナル] > [新しいターミナル]）やブラウザーから API を呼んで確かめる。");
        lines.Add("止めるときは、起動したターミナルで Ctrl+C を押す。");
        return lines;
    }

    /// <summary>画面を持たないサーバーの確認手順。</summary>
    public static List<string> VerifyServer(int routeCount)
    {
        var lines = new List<string>
        {
            "起動したターミナルをそのまま見える場所に置く（要求のたびにログが出る）。",
            "ブラウザーで http://localhost:3000/api/… を開き、JSON が返ることを確認する（ポートは起動ログに合わせる）。",
            "ブラウザーで F12 を押し、[ネットワーク] タブで状態コード（200 / 401 / 404 / 500）を確認する。",
        };

        if (routeCount > 0)
        {
            lines.Add($"このサーバーには {routeCount} 件のルートがある。手順書の「API のルート」の一覧から URL を選んで試す。");
        }

        lines.Add("POST などブラウザーの URL 欄で試せないものは、画面側を作ってから確かめる。");
        return lines;
    }

    /// <summary>テストを動かす。</summary>
    public static List<string> RunTests(ProjectDescriptor? project)
    {
        var script = project is null ? null : PackageJsonParser.FindScript(project, "test");
        if (script is null)
        {
            return
            [
                "ターミナルで node --test と入力して Enter（Node.js に内蔵のテスト実行）。",
                "tests フォルダーの *.test.js が実行され、pass / fail の数が出る。",
            ];
        }

        var command = project!.Scripts[script];
        return
        [
            $"ターミナルで npm test と入力して Enter（中身は {command} が動く）。",
            "すべて pass と出れば成功。fail が出たら、その下に「期待した値」と「実際の値」が出ている。",
            "テストだけを直すのではなく、まず本体のどこが違うかを確認する。",
        ];
    }

    /// <summary>よくあるエラーと対処。</summary>
    public static List<(string Message, string Cause, string Fix)> CommonErrors() =>
    [
        ("Cannot find module './xxx.js'", "import のパスが違う／拡張子が抜けている",
            "相対パスを確認する。ES モジュール（\"type\": \"module\"）では、自分で書いたファイルの拡張子（.js）まで書く必要がある。"),
        ("Cannot find package 'react'", "npm install をしていない",
            "そのフォルダーで npm install を実行する。node_modules が無い状態ではどのパッケージも読めない。"),
        ("Error [ERR_REQUIRE_ESM]", "ESM のパッケージを require で読んでいる",
            "package.json に \"type\": \"module\" を足して import で書くか、動的 import を使う。"),
        ("SyntaxError: Unexpected token '<'", "JSX を扱えない設定のまま .js に JSX を書いた",
            "ファイル名を .jsx にするか、Vite の React プラグインが入っているかを確認する。"),
        ("EADDRINUSE: address already in use", "同じポートで別のサーバーが動いている",
            "前に起動したターミナルで Ctrl+C を押して止める。止まらないときはポート番号を変える。"),
        ("CORS policy でブロックされた", "画面（5173 番）と API（3000 番など）でポートが違う",
            "サーバー側で cors を有効にするか、Vite の proxy 設定で同じポートから配るようにする。"),
        ("npm ERR! code ENOENT", "package.json の無いフォルダーで npm コマンドを実行した",
            "cd で正しいフォルダーへ移動してから実行する。ターミナルの現在位置を確認する。"),
    ];

    /// <summary>実行時によくある症状。</summary>
    public static List<(string Symptom, string Cause, string Fix)> CommonRuntimeIssues(bool usesServer,
        bool serverOnly = false)
    {
        if (serverOnly)
        {
            return
            [
                ("起動してすぐ落ちる", "構文の誤り、または読み込めないモジュールがある",
                    "ターミナルの 1 行目のエラーを読む。ファイル名と行番号が出ている。"),
                ("EADDRINUSE で起動できない", "同じポートで前のサーバーがまだ動いている",
                    "前のターミナルで Ctrl+C を押す。見当たらなければポート番号を変えて起動する。"),
                ("404 が返る", "ルートの綴りが違う／ルーターを app に登録していない",
                    "URL とコードのパスを見比べる。app.use('/api/…', router) の行があるか確認する。"),
                ("401 が返る", "サインインしていない／セッションが切れている",
                    "画面側から呼ぶか、サインインの API を先に呼ぶ。未サインインで 401 が返るのは正しい動き。"),
                ("500 が返る", "処理の中で例外が起きている",
                    "サーバーのターミナルに出ているスタックトレースを読む。多くはデータベース接続か、null の読み取り。"),
                ("データベースに繋がらない", "接続文字列・サービス停止・認証",
                    "設定ファイルの接続先を確認し、SQL Server のサービスが動いているかを見る。"),
            ];
        }

        return usesServer
            ?
            [
                ("画面は出るがデータが表示されない", "API サーバーが起動していない",
                    "もう 1 つのターミナルでサーバーを起動する。ブラウザーの [F12] > [ネットワーク] で、赤い行（失敗した通信）を確認する。"),
                ("401 や 403 が返る", "サインインしていない／セッションが切れている",
                    "いったんサインインし直す。API 側のセッションの扱いを確認する。"),
                ("画面が真っ白", "JavaScript の実行時エラー",
                    "ブラウザーで F12 を押し、[コンソール] の赤い文字を読む。だいたいは undefined のプロパティを読んでいる。"),
            ]
            :
            [
                ("画面が真っ白", "JavaScript の実行時エラー",
                    "ブラウザーで F12 を押し、[コンソール] の赤い文字を読む。ファイル名と行番号が出る。"),
                ("変更が反映されない", "ブラウザーのキャッシュ",
                    "Ctrl+F5 で再読み込みする。開発サーバーが動いているかも確認する。"),
            ];
    }

    /// <summary>ブラウザーの開発者ツールでの確認手順。</summary>
    public static List<string> VerifyInBrowser(bool usesServer)
    {
        var lines = new List<string>
        {
            "ブラウザーで F12 を押して開発者ツールを開く。",
            "[コンソール] タブに赤いエラーが出ていないことを確認する。",
        };

        if (usesServer)
        {
            lines.Add("[ネットワーク] タブを開いて画面を操作し、/api/… の通信が 200 で返っていることを確認する。");
            lines.Add("401・404・500 が出ていたら、サーバー側のターミナルに出ているログも合わせて見る。");
        }

        lines.Add("[要素] タブで、画面に出ている文字が HTML のどこに対応するかを確認できる。");
        return lines;
    }

    /// <summary>ショートカット一覧。</summary>
    public static List<(string Key, string Meaning)> Shortcuts() =>
    [
        ("Ctrl+@", "ターミナルの表示／非表示"),
        ("Ctrl+S", "保存（開発サーバーが動いていれば、保存と同時にブラウザーが更新される）"),
        ("Ctrl+P", "ファイル名で検索して開く"),
        ("Ctrl+Shift+F", "フォルダー全体から文字列を検索"),
        ("F12", "定義へジャンプ（ブラウザーでは開発者ツール）"),
        ("Alt+Shift+F", "コードの整形"),
        ("Ctrl+C", "ターミナルで実行中のコマンドを止める"),
    ];
}
