using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// Visual Studio Community の画面操作を、初心者がそのまま追える文章にする。
/// 「どこを右クリックして、どのメニューを選び、何を入力して、どのボタンを押すか」まで書く。
/// 画面名・メニュー名は Visual Studio 2022（日本語 UI）の表記に合わせている。
/// </summary>
public static class VisualStudioGuide
{
    public const string ProductName = "Visual Studio Community 2022";

    /// <summary>開発環境の用意。</summary>
    public static List<string> InstallVisualStudio(bool needsSqlServer, bool needsWindowsForms,
        bool needsAspNet = false)
    {
        var steps = new List<string>
        {
            "ブラウザーで https://visualstudio.microsoft.com/ja/vs/community/ を開き、[Community 2022 のダウンロード] を押す。",
            "ダウンロードした VisualStudioSetup.exe を実行する。ユーザーアカウント制御の確認が出たら [はい] を押す。",
            "[ワークロード] タブが表示されたら、次のワークロードにチェックを入れる。",
        };

        if (needsAspNet)
        {
            steps.Add($"　・{AspNetGuide.WorkloadName}　（Web アプリのテンプレートと Razor エディターが入る。今回いちばん重要）");
        }

        steps.Add(needsWindowsForms
            ? "　・.NET デスクトップ開発　（Windows フォームの画面デザイナーが入る。今回いちばん重要）"
            : "　・.NET デスクトップ開発");
        steps.Add(needsSqlServer
            ? "　・データの保存と処理　（SQL Server 関連のツールが入る）"
            : "　（そのほかのワークロードは今回は不要）");
        steps.Add("右下の [インストール] を押す。回線によって 20〜60 分ほどかかる。");
        steps.Add("完了したらいったん Windows を再起動する。");
        steps.Add("スタートメニューから Visual Studio 2022 を起動し、Microsoft アカウントでサインインする（無償の Community 版はサインインが必要）。");
        return steps;
    }

    public static List<string> InstallDotNetSdk(string? targetFramework)
    {
        var version = ExtractDotNetVersion(targetFramework);
        return
        [
            $"Visual Studio のインストーラーで [.NET デスクトップ開発] を入れると、対応する .NET SDK も一緒に入る。",
            $"この手順書のソースは {targetFramework ?? "net8.0"} 向けなので、.NET {version} の SDK が必要。",
            "スタートメニューから [ターミナル]（または コマンド プロンプト）を開き、dotnet --list-sdks と入力して Enter。",
            $"一覧に {version}. で始まる行があれば準備完了。無ければ https://dotnet.microsoft.com/ja-jp/download から .NET {version} SDK を入れる。",
        ];
    }

    public static List<string> InstallSqlServer() =>
    [
        "ブラウザーで https://www.microsoft.com/ja-jp/sql-server/sql-server-downloads を開き、[Express] の [今すぐダウンロード] を押す。",
        "ダウンロードした SQL2022-SSEI-Expr.exe を実行し、インストールの種類で [基本] を選ぶ。",
        "ライセンス条項に同意して進めると、既定のインスタンス名 SQLEXPRESS でインストールされる。",
        "完了画面に出る「インスタンス名」と「接続文字列」をメモしておく（後で接続文字列に使う）。",
        "続けて [SSMS のインストール] を押し、SQL Server Management Studio（SSMS）も入れる。データベースの中身を目で確認するために使う。",
        "スタートメニューから SSMS を起動し、サーバー名に .\\SQLEXPRESS、認証に [Windows 認証] を選んで [接続] を押す。左側にツリーが出れば成功。",
    ];

    /// <summary>ソリューションを新規作成する。</summary>
    public static List<string> CreateSolution(string solutionName, string? location) =>
    [
        $"{ProductName} を起動する。",
        "スタート画面の右側で [新しいプロジェクトの作成] を押す。",
        "検索ボックスに「ソリューション」と入力し、一覧から [空のソリューション] を選んで [次へ] を押す。",
        $"[ソリューション名] に {solutionName} と入力する。",
        location is null
            ? "[場所] は分かりやすいフォルダー（例: C:\\work）にする。深い階層や日本語を含むパスは避けると安全。"
            : $"[場所] に {location} を指定する。",
        "[作成] を押す。右側の [ソリューション エクスプローラー] に、プロジェクトがまだ 1 つも無いソリューションが表示される。",
    ];

    /// <summary>プロジェクトを追加する。</summary>
    public static List<string> CreateProject(ProjectDescriptor project, string solutionName)
    {
        var steps = new List<string>
        {
            "[ソリューション エクスプローラー] でソリューション名を右クリックし、[追加] > [新しいプロジェクト] を選ぶ。",
            $"検索ボックスに「{project.TemplateName}」と入力し、言語が [C#] になっている項目を選んで [次へ] を押す。",
            $"[プロジェクト名] に {project.Name} と入力する。",
            "[場所] は既定（ソリューションのフォルダー）のままにする。",
        };

        if (project.TargetFramework is not null)
        {
            steps.Add($"[フレームワーク] で {project.TargetFramework} を選ぶ。一覧に無い場合は、その .NET SDK が入っていない。");
        }

        if (project.IsTestProject)
        {
            steps.Add("[テスト フレームワーク] は xUnit のままにする。");
        }

        steps.Add("[作成] を押す。");

        if (project.IsWebProject)
        {
            steps.AddRange(AspNetGuide.CreateWebProject(project));
        }

        if (project.UseWindowsForms)
        {
            steps.Add("作成直後は Form1.cs が開いた状態になる。この手順書では自分で画面を追加するので、Form1.cs / Form1.Designer.cs / Form1.resx は右クリック > [削除] で消しておく。");
        }

        if (project.IsTestProject)
        {
            steps.Add("作成直後にできる UnitTest1.cs は使わないので、右クリック > [削除] で消しておく。");
        }

        steps.Add($"[ソリューション エクスプローラー] に {solutionName} の下に {project.Name} が並んだことを確認する。");
        return steps;
    }

    /// <summary>NuGet パッケージを入れる。</summary>
    public static List<string> AddPackage(string projectName, PackageReferenceInfo package) =>
    [
        $"[ソリューション エクスプローラー] で {projectName} を右クリックし、[NuGet パッケージの管理] を選ぶ。",
        "[参照] タブを開き、検索ボックスに " + package.PackageId + " と入力する。",
        $"作成者が Microsoft などの正しいパッケージを選び、右側の [バージョン] で {package.Version ?? "最新の安定版"} を選ぶ。",
        "[インストール] を押す。ライセンスの同意画面が出たら [同意する] を押す。",
        "[出力] ウィンドウに「正常にインストールされました」と出れば完了。",
        $"（コマンドで入れる場合）ターミナルでプロジェクトのフォルダーへ移動し、dotnet add package {package.PackageId}"
            + (package.Version is null ? string.Empty : $" --version {package.Version}") + " を実行する。",
    ];

    /// <summary>プロジェクト参照を追加する。</summary>
    public static List<string> AddProjectReference(string fromProject, string toProject) =>
    [
        $"[ソリューション エクスプローラー] で {fromProject} の下にある [依存関係] を右クリックし、[プロジェクト参照の追加] を選ぶ。",
        $"[プロジェクト] の一覧で {toProject} にチェックを入れて [OK] を押す。",
        $"これで {fromProject} から {toProject} の public な型が使えるようになる。",
        "※ 逆向きにも参照を付けると「循環参照」でビルドできなくなるので、向きを間違えないこと。",
    ];

    /// <summary>フォルダーを作る。</summary>
    public static List<string> CreateFolder(string projectName, string folderPath)
    {
        var segments = folderPath.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        var steps = new List<string>();
        if (segments.Length <= 1)
        {
            steps.Add($"[ソリューション エクスプローラー] で {projectName} を右クリックし、[追加] > [新しいフォルダー] を選ぶ。");
            steps.Add($"名前を {folderPath} に変えて Enter を押す。");
            return steps;
        }

        steps.Add($"[ソリューション エクスプローラー] で {projectName} を右クリックし、[追加] > [新しいフォルダー] を選んで {segments[0]} を作る。");
        for (var i = 1; i < segments.Length; i++)
        {
            steps.Add($"作った {segments[i - 1]} フォルダーを右クリックし、[追加] > [新しいフォルダー] を選んで {segments[i]} を作る。");
        }

        return steps;
    }

    /// <summary>ファイルを追加する。</summary>
    /// <param name="designerFilesExpected">
    /// 元のソースに同名の .Designer.cs があるか。無い場合は「画面をコードだけで組んでいる」ので、
    /// フォームテンプレートで追加したあとに付随ファイルを消す案内に切り替える。
    /// </param>
    public static List<string> AddFile(SourceFileRecord file, ItemTemplateRule template, string projectName,
        bool designerFilesExpected = true)
    {
        var folder = file.DirectoryPath;
        var projectRelativeFolder = StripProjectPrefix(folder, projectName);
        var target = string.IsNullOrEmpty(projectRelativeFolder)
            ? $"{projectName}（プロジェクト名）"
            : $"{projectName} の {projectRelativeFolder} フォルダー";

        var steps = new List<string>
        {
            $"[ソリューション エクスプローラー] で {target} を右クリックし、[追加] > [新しい項目] を選ぶ（ショートカットは Ctrl+Shift+A）。",
            $"左の一覧から {template.DialogPath} を選ぶ。",
            $"[名前] に {file.FileName} と入力して [追加] を押す。",
        };

        if (file.Role is FileRole.WinFormsForm or FileRole.UserControl)
        {
            steps.Add("追加すると、同じ名前の .Designer.cs と .resx も一緒に作られる。これは Visual Studio が自動で作るファイルなので、自分で追加しなくてよい。");
            steps.Add("デザイナー画面（灰色の四角）が開くので、いったん閉じる。ソリューション エクスプローラーで " + file.FileName + " を右クリックし、[コードの表示]（F7）でコードを開く。");
            if (!designerFilesExpected)
            {
                steps.Add("※ このプロジェクトは画面をデザイナーではなくコードだけで組んでいる（元のソースに .Designer.cs が無い）。"
                          + $"そのため、一緒に作られた {Path.GetFileNameWithoutExtension(file.FileName)}.Designer.cs と "
                          + $"{Path.GetFileNameWithoutExtension(file.FileName)}.resx は右クリック > [削除] で消し、"
                          + "[C#] > [コード] > [クラス] で追加したのと同じ状態にしてよい。");
            }
        }

        if (file.Language == LanguageKind.CSharp)
        {
            steps.Add("自動で入っているひな形（namespace や class の枠）をすべて選択（Ctrl+A）して削除し、下のコードを貼り付ける。");
        }
        else
        {
            steps.Add("開いたファイルの中身をすべて選択（Ctrl+A）して削除し、下の内容を貼り付ける。");
        }

        steps.Add("Ctrl+S で保存する。");
        return steps;
    }

    /// <summary>ビルドする。</summary>
    public static List<string> Build() =>
    [
        "メニューの [ビルド] > [ソリューションのビルド] を選ぶ（Ctrl+Shift+B）。",
        "下部の [出力] ウィンドウに「ビルド: 成功 n、失敗 0」と出れば成功。",
        "失敗した場合は [表示] > [エラー一覧] を開き、いちばん上のエラーをダブルクリックすると該当行へ飛べる。",
        "エラーは上から 1 件ずつ直す。1 つの打ち間違いが複数のエラーになって見えることが多い。",
    ];

    /// <summary>実行する。</summary>
    public static List<string> Run(string startupProjectName) =>
    [
        $"[ソリューション エクスプローラー] で {startupProjectName} を右クリックし、[スタートアップ プロジェクトに設定] を選ぶ（プロジェクトが太字になる）。",
        "F5 を押す（デバッグ付き実行）。ビルドが走ってからアプリが起動する。",
        "画面が出たら、想定どおりに表示されているかを確認する。",
        "止めるときはアプリを閉じるか、Visual Studio の赤い ■ [デバッグの停止]（Shift+F5）を押す。",
        "※ 例外で止まったときは、Visual Studio が該当行を黄色で示す。[ローカル] ウィンドウで変数の中身を確認できる。",
    ];

    /// <summary>テストを動かす。</summary>
    public static List<string> RunTests(string testProjectName) =>
    [
        "メニューの [テスト] > [テスト エクスプローラー] を開く。",
        $"{testProjectName} のテストが一覧に出るまで待つ（初回はビルドが走る）。",
        "上部の [すべて実行]（Ctrl+R, A）を押す。",
        "緑のチェックが付けば成功、赤い × は失敗。失敗したテストを選ぶと、下に「期待した値」と「実際の値」が出る。",
        "（コマンドで動かす場合）ターミナルでソリューションのフォルダーへ移動し、dotnet test を実行する。",
    ];

    /// <summary>SQL スクリプトを実行する。</summary>
    public static List<string> RunSqlScript(string fileName, string? databaseName) =>
    [
        "SSMS（SQL Server Management Studio）を起動し、サーバー名 .\\SQLEXPRESS に Windows 認証で接続する。",
        $"メニューの [ファイル] > [開く] > [ファイル] から {fileName} を選ぶ。",
        databaseName is null
            ? "ツールバーのデータベース選択で master を選ぶ（スクリプトの中で USE 文が切り替える）。"
            : $"ツールバーのデータベース選択で {databaseName} を選ぶ。スクリプトが CREATE DATABASE から始まる場合は master のままでよい。",
        "F5（[実行]）を押す。下部の [メッセージ] に「コマンドは正常に完了しました」と出れば成功。",
        $"（コマンドで実行する場合）ターミナルで sqlcmd -S .\\SQLEXPRESS -E -f 65001 -i {fileName} を実行する。"
            + " -f 65001 は「ファイルが BOM 無し UTF-8 である」ことを伝える指定で、これが無いと日本語のコメントが化けて構文エラーになる。",
    ];

    /// <summary>接続文字列の確認。</summary>
    public static List<string> CheckConnectionString(string? database) =>
    [
        "appsettings.json の接続文字列を確認する。",
        $"Server=.\\SQLEXPRESS は「このパソコンの SQLEXPRESS という名前付きインスタンス」を指す。JSON では \\ を 2 つ重ねて \\\\ と書く。",
        database is null
            ? "Database= には接続先のデータベース名を書く。"
            : $"Database={database} が、前の章で作ったデータベース名と一致しているかを確認する。",
        "Trusted_Connection=True は「今 Windows にログインしているユーザーで接続する」という指定（パスワード不要）。",
        "TrustServerCertificate=True / Encrypt=False は、ローカルの開発機で証明書の警告を避けるための指定。",
    ];

    /// <summary>ビルドエラーの読み方（よくあるもの）。</summary>
    public static List<(string Message, string Cause, string Fix)> CommonBuildErrors() =>
    [
        ("CS0246: 型または名前空間の名前 'Xxx' が見つかりませんでした",
            "その型をまだ作っていない、using が足りない、またはプロジェクト参照が無い。",
            "手順の順番どおりに作れているかを確認する。別プロジェクトの型なら [依存関係] > [プロジェクト参照の追加] を確認する。"),
        ("CS0103: 現在のコンテキストに 'xxx' という名前は存在しません",
            "変数名・メソッド名の打ち間違い、または宣言した場所の外から使っている。",
            "赤波線にマウスを当てると候補が出る。Ctrl+. でクイック アクションから修正できる。"),
        ("CS1002: ; が必要です",
            "行末のセミコロンが抜けている。",
            "エラー行のすぐ上の行末を確認する。"),
        ("CS0116: 名前空間はフィールドやメソッドなどのメンバーを直接含むことはできません",
            "class の外にメソッドを書いてしまっている（閉じ括弧の数が合っていない）。",
            "[編集] > [詳細] > [ドキュメントのフォーマット]（Ctrl+K, Ctrl+D）でインデントを整えると、括弧のずれを見つけやすい。"),
        ("CS0234: 型または名前空間の名前 'Xxx' が名前空間 'Yyy' に存在しません",
            "NuGet パッケージが入っていない。",
            "[NuGet パッケージの管理] で該当パッケージが [インストール済み] にあるかを確認する。"),
        ("CS8618: null 非許容のフィールドには、コンストラクターの終了時に null 以外の値が入っていなければなりません",
            "Nullable を enable にしているため、初期値の無い参照型が警告される。",
            "= string.Empty のように初期値を入れる、または型に ? を付ける。"),
        ("MSB3027 / MSB3021: ファイルをコピーできませんでした",
            "前回起動したアプリがまだ終了していない。",
            "実行中のアプリを閉じてからビルドし直す。タスク マネージャーで残っていないかも確認する。"),
    ];

    /// <summary>実行時によくあるつまずき。</summary>
    public static List<(string Symptom, string Cause, string Fix)> CommonRuntimeIssues(bool usesSqlServer)
    {
        var list = new List<(string, string, string)>
        {
            ("起動直後に何も起きずに終わる",
                "スタートアップ プロジェクトがライブラリになっている。",
                "実行したいプロジェクトを右クリックし [スタートアップ プロジェクトに設定] を選ぶ。"),
            ("画面が真っ白／部品が出ない",
                "デザイナーで部品を置いていない、またはコードで Controls.Add していない。",
                "該当フォームのコードで部品の追加処理が実行されているかを確認する。"),
            ("日本語が「?」や文字化けで表示される",
                "ファイルの文字コードが合っていない。",
                "[ファイル] > [名前を付けて保存] > [エンコード付きで保存] で「UTF-8（シグネチャ付き）」を選ぶ。"),
        };

        if (usesSqlServer)
        {
            list.Add(("SqlException: サーバーが見つかりませんでした（error: 26 / 40）",
                "インスタンス名の間違い、または SQL Server サービスが停止している。",
                "サービス（services.msc）で SQL Server (SQLEXPRESS) が [実行中] かを確認する。接続文字列の Server=.\\SQLEXPRESS を見直す。"));
            list.Add(("SqlException: データベース \"xxx\" を開けません",
                "データベースをまだ作っていない、または名前が違う。",
                "SSMS でデータベースの一覧を確認し、前の章のスクリプトを実行し直す。"));
            list.Add(("SqlException: ログインに失敗しました",
                "Windows 認証のユーザーに権限が無い。",
                "SSMS で [セキュリティ] > [ログイン] に自分の Windows ユーザーがあるか、db_owner になっているかを確認する。"));
        }

        return list;
    }

    /// <summary>覚えておくと早いショートカット。</summary>
    public static List<(string Key, string Meaning)> Shortcuts() =>
    [
        ("Ctrl+S", "保存"),
        ("Ctrl+Shift+B", "ソリューションのビルド"),
        ("F5", "デバッグ付き実行"),
        ("Ctrl+F5", "デバッグなし実行（速い）"),
        ("Shift+F5", "デバッグの停止"),
        ("F9", "ブレークポイントの設定／解除"),
        ("F10 / F11", "1 行ずつ実行（F11 はメソッドの中に入る）"),
        ("Ctrl+Shift+A", "新しい項目の追加"),
        ("F7 / Shift+F7", "コードの表示 / デザイナーの表示"),
        ("F12", "定義へ移動"),
        ("Ctrl+.", "クイック アクション（using の追加、名前の修正など）"),
        ("Ctrl+K, Ctrl+D", "ドキュメントのフォーマット（インデントを整える）"),
        ("Ctrl+R, A", "すべてのテストを実行"),
        ("Ctrl+,", "すべてを検索（ファイル・型・メンバー）"),
    ];

    internal static string StripProjectPrefix(string folder, string projectName)
    {
        if (string.IsNullOrEmpty(folder))
        {
            return string.Empty;
        }

        var segments = folder.Split('\\', StringSplitOptions.RemoveEmptyEntries).ToList();
        var index = segments.FindIndex(s => string.Equals(s, projectName, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
        {
            segments = segments.Skip(index + 1).ToList();
        }

        return string.Join('\\', segments);
    }

    internal static string ExtractDotNetVersion(string? targetFramework)
    {
        if (string.IsNullOrWhiteSpace(targetFramework))
        {
            return "8";
        }

        var text = targetFramework.Split(';')[0].Trim();
        if (text.StartsWith("net", StringComparison.OrdinalIgnoreCase))
        {
            var rest = text[3..];
            var version = new string(rest.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()).TrimEnd('.');
            if (version.Length > 0)
            {
                // net10.0 は「.NET 10」と呼ぶので、末尾の .0 は落とす
                var parts = version.Split('.');
                return parts.Length > 1 && parts[1] == "0" ? parts[0] : version;
            }
        }

        return text;
    }
}
