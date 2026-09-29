/* =====================================================================
   マスタ初期データ
   実行: sqlcmd -S .\SQLEXPRESS -E -f 65001 -i db\02_seed_master.sql
   何度実行しても同じ結果になるように MERGE / NOT EXISTS で入れる
   ===================================================================== */
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

USE SourceTutorDb;
GO

/* ------------------------------ m_setting ------------------------------ */
MERGE dbo.m_setting AS t
USING (VALUES
    (N'scan.include_extensions',
     N'.cs;.csproj;.sln;.sql;.json;.config;.xml;.resx;.settings;.md;.txt;.ps1;.bat;.cmd;.razor;.cshtml;.css;.js;.ts;.html;.jsx;.tsx;.vue;.mjs;.cjs;.scss',
     N'読み込み対象の拡張子（; 区切り）'),
    (N'scan.exclude_directories',
     N'bin;obj;.git;.vs;.vscode;node_modules;packages;TestResults;dist',
     N'走査から除外するフォルダ名'),
    (N'scan.max_file_kb', N'512', N'これより大きいファイルは本文を保存しない'),
    (N'tutorial.default_title_suffix', N' 作成手順書（ゼロから作る）', N'手順書の既定タイトル接尾辞'),
    (N'tutorial.include_ide_generated', N'1', N'IDE 生成ファイルも手順に含める（注記付き）'),
    (N'tutorial.include_glossary', N'1', N'用語集の章を付ける'),
    (N'tutorial.max_code_lines', N'400', N'1 手順に載せるコードの最大行数'),
    (N'export.default_folder', N'', N'エクスポート先の既定フォルダ（空なら デスクトップ）')
) AS s (setting_key, setting_value, description)
ON t.setting_key = s.setting_key
WHEN NOT MATCHED THEN
    INSERT (setting_key, setting_value, description) VALUES (s.setting_key, s.setting_value, s.description);
GO

/* --------------------------- m_item_template --------------------------- */
MERGE dbo.m_item_template AS t
USING (VALUES
    (N'filename', N'Program.cs',      N'CSharp',   N'クラス',                    N'[C#] > [コード] > [クラス]',                      10, N'最小構成のプロジェクトでは自動生成済みのことがある。既にある場合は中身を置き換える。'),
    (N'extension', N'.cs',            N'CSharp',   N'クラス',                    N'[C#] > [コード] > [クラス]',                      100, N'ファイル名を「クラス名.cs」にすると、クラス名が自動で入る。'),
    (N'role',      N'WinFormsForm',   N'CSharp',   N'フォーム (Windows フォーム)', N'[C#] > [Windows Forms] > [フォーム (Windows フォーム)]', 20, N'追加すると .cs / .Designer.cs / .resx の 3 ファイルが同時に作られる。'),
    (N'role',      N'UserControl',    N'CSharp',   N'ユーザー コントロール (Windows フォーム)', N'[C#] > [Windows Forms] > [ユーザー コントロール (Windows フォーム)]', 20, N'画面部品。こちらも 3 ファイルが同時に作られる。'),
    (N'role',      N'Interface',      N'CSharp',   N'インターフェイス',          N'[C#] > [コード] > [インターフェイス]',            30, N''),
    (N'extension', N'.json',          N'Json',     N'JSON ファイル',             N'[全般] > [JSON ファイル]',                        100, N'appsettings.json は「常にコピーする」設定が必要になることがある。'),
    (N'extension', N'.sql',           N'Sql',      N'テキスト ファイル',         N'[全般] > [テキスト ファイル]',                    100, N'拡張子を .sql にして保存する。SQL Server Object Explorer からも作成できる。'),
    (N'extension', N'.xml',           N'Xml',      N'XML ファイル',              N'[全般] > [XML ファイル]',                         100, N''),
    (N'extension', N'.md',            N'Markdown', N'テキスト ファイル',         N'[全般] > [テキスト ファイル]',                    100, N'拡張子 .md で保存する。'),
    (N'extension', N'.txt',           N'Text',     N'テキスト ファイル',         N'[全般] > [テキスト ファイル]',                    100, N''),
    (N'extension', N'.ps1',           N'PowerShell', N'テキスト ファイル',       N'[全般] > [テキスト ファイル]',                    100, N'拡張子 .ps1 で保存する。'),
    (N'extension', N'.config',        N'Xml',      N'アプリケーション構成ファイル', N'[C#] > [全般] > [アプリケーション構成ファイル]', 100, N''),
    (N'extension', N'.resx',          N'Resx',     N'リソース ファイル',         N'[C#] > [全般] > [リソース ファイル]',             100, N'フォームに付随する .resx は自動生成されるので手で追加しない。'),
    (N'extension', N'.css',           N'Css',      N'スタイルシート',            N'[Web] > [スタイル シート]',                       100, N''),
    (N'extension', N'.js',            N'JavaScript', N'JavaScript ファイル',     N'[Web] > [JavaScript ファイル]',                   100, N''),
    (N'extension', N'.html',          N'Html',     N'HTML ページ',               N'[Web] > [HTML ページ]',                           100, N''),
    /* ASP.NET Core（Razor Pages / MVC）*/
    (N'role',      N'RazorPage',      N'Razor',    N'Razor ページ - 空',         N'[C#] > [ASP.NET Core] > [Web] > [Razor ページ - 空]', 20, N'追加すると .cshtml と .cshtml.cs の 2 ファイルが同時に作られる。'),
    (N'role',      N'RazorPageModel', N'CSharp',   N'Razor ページ - 空',         N'[C#] > [ASP.NET Core] > [Web] > [Razor ページ - 空]', 20, N'.cshtml を追加したときに一緒に作られる「処理側」。単独では追加しない。'),
    (N'role',      N'RazorLayout',    N'Razor',    N'Razor レイアウト',          N'[C#] > [ASP.NET Core] > [Web] > [Razor レイアウト]', 20, N'_ViewStart は [Razor ビューの開始]、_ViewImports は [Razor ビューのインポート] を選ぶ。'),
    (N'role',      N'MvcController',  N'CSharp',   N'MVC コントローラー - 空',   N'[追加] > [コントローラー] > [MVC コントローラー - 空]', 20, N'API だけを返す場合は [API コントローラー - 空] を選ぶ。'),
    (N'role',      N'StaticWebAsset', N'Html',     N'（ファイルの種類に合わせる）', N'[Web] > [スタイル シート] / [JavaScript ファイル] など', 30, N'wwwroot に置いたファイルは、ビルドせずそのまま配られる。'),
    (N'extension', N'.cshtml',        N'Razor',    N'Razor ビュー - 空',         N'[C#] > [ASP.NET Core] > [Web] > [Razor ビュー - 空]', 100, N''),
    (N'extension', N'.razor',         N'Razor',    N'Razor コンポーネント',      N'[C#] > [ASP.NET Core] > [Web] > [Razor コンポーネント]', 100, N'')
) AS s (match_kind, match_value, language, template_name, dialog_path, priority, remarks)
ON t.match_kind = s.match_kind AND t.match_value = s.match_value
WHEN NOT MATCHED THEN
    INSERT (match_kind, match_value, language, template_name, dialog_path, priority, remarks)
    VALUES (s.match_kind, s.match_value, s.language, s.template_name, s.dialog_path, s.priority, s.remarks);
GO

/* ------------------------------ m_glossary ------------------------------ */
MERGE dbo.m_glossary AS t
USING (VALUES
    (N'ソリューション', N'そりゅーしょん', N'VS操作',
     N'複数のプロジェクトをまとめる入れ物。拡張子は .sln で、Visual Studio はこのファイルを開いて作業する。プログラム本体は入っておらず「どのプロジェクトを含むか」だけを持つ。', NULL),
    (N'プロジェクト', N'ぷろじぇくと', N'VS操作',
     N'1 つの成果物（exe や dll）を作る単位。拡張子は .csproj で、対象の .NET バージョンや使う外部部品（NuGet）が書かれている。', NULL),
    (N'ビルド', N'びるど', N'VS操作',
     N'書いたソースコードをコンピューターが実行できる形（.dll / .exe）に変換すること。Visual Studio では Ctrl+Shift+B。', NULL),
    (N'NuGet', N'にゅーげっと', N'VS操作',
     N'他の人が作った部品（ライブラリ）を取り込む仕組み。Visual Studio の「NuGet パッケージの管理」から検索して追加する。', NULL),
    (N'名前空間', N'なまえくうかん', N'言語文法',
     N'クラスをしまうフォルダのようなもの。同じ名前のクラスがぶつからないように区切る。namespace で宣言する。', N'namespace'),
    (N'クラス', N'くらす', N'言語文法',
     N'データ（フィールド・プロパティ）と処理（メソッド）をひとまとめにした設計図。class で宣言し、new で実体（インスタンス）を作る。', N'class '),
    (N'インターフェイス', N'いんたーふぇいす', N'言語文法',
     N'「このメソッドを必ず持つ」という約束だけを決めた型。中身は書かない。実装クラスを差し替えられるようにするために使う。', N'interface '),
    (N'レコード型', N'れこーどがた', N'言語文法',
     N'record で宣言する、値を持ち運ぶことに特化した型。等価比較やコピー（with 式）が自動で用意される。', N'record '),
    (N'列挙型', N'れっきょがた', N'言語文法',
     N'決まった選択肢に名前を付けた型。enum で宣言する。数値の代わりに意味のある名前で書けるので読み間違いが減る。', N'enum '),
    (N'プロパティ', N'ぷろぱてぃ', N'言語文法',
     N'値の出し入れに使う窓口。{ get; set; } と書くと読み書きでき、{ get; } や { get; init; } にすると後から変更できない。', N'{ get;'),
    (N'メソッド', N'めそっど', N'言語文法',
     N'処理のまとまり。戻り値の型 メソッド名(引数) の形で宣言し、呼び出すと中の処理が動く。', NULL),
    (N'コンストラクター', N'こんすとらくたー', N'言語文法',
     N'クラス名と同じ名前のメソッド。new したときに 1 回だけ呼ばれ、必要な値を受け取って初期状態を作る。', NULL),
    (N'静的メンバー', N'せいてきめんばー', N'言語文法',
     N'static を付けたメンバー。インスタンスを作らずに「クラス名.メンバー名」で使える。共通の計算や定数置き場に使う。', N'static '),
    (N'読み取り専用', N'よみとりせんよう', N'言語文法',
     N'readonly を付けたフィールドはコンストラクターまででしか代入できない。後から書き換わらないので事故が減る。', N'readonly '),
    (N'null 許容参照型', N'ぬるきょようさんしょうがた', N'言語文法',
     N'string? のように ? を付けると「null が入るかもしれない」という意味になる。付けない型に null を入れるとコンパイラが警告する。', N'?'),
    (N'null 合体演算子', N'ぬるがったいえんざんし', N'言語文法',
     N'a ?? b と書くと「a が null なら b を使う」という意味になる。??= は「null のときだけ代入」。', N'??'),
    (N'null 条件演算子', N'ぬるじょうけんえんざんし', N'言語文法',
     N'a?.B と書くと「a が null でなければ B を取る、null ならそのまま null」という意味になる。', N'?.'),
    (N'文字列補間', N'もじれつほかん', N'言語文法',
     N'$"{値} 件" のように $ を先頭に付けた文字列。{ } の中に変数や式を直接書ける。', N'$"'),
    (N'逐語的文字列', N'ちくごてきもじれつ', N'言語文法',
     N'@"C:\temp" のように @ を付けた文字列。\ をエスケープせずそのまま書けるのでパスや SQL に向く。', N'@"'),
    (N'LINQ', N'りんく', N'.NET',
     N'一覧データを絞り込む・並べ替える・集計する書き方。Where / Select / OrderBy / GroupBy などをつないで使う。', N'.Where('),
    (N'ラムダ式', N'らむだしき', N'言語文法',
     N'x => x.Name のような short な関数の書き方。=> の左が引数、右が処理。LINQ やイベント登録でよく使う。', N'=>'),
    (N'非同期処理', N'ひどうきしょり', N'言語文法',
     N'async / await を使って「待っている間に画面を固まらせない」書き方。await を書く場所で処理を中断・再開できる。', N'await '),
    (N'Task', N'たすく', N'.NET',
     N'「あとで終わる処理」を表す型。Task<T> は結果が T 型になる。await すると終わるまで待つ。', N'Task'),
    (N'using ディレクティブ', N'ゆーじんぐでぃれくてぃぶ', N'言語文法',
     N'ファイル先頭の using System; などのこと。名前空間を省略して書けるようにする宣言。', N'using '),
    (N'using 宣言', N'ゆーじんぐせんげん', N'言語文法',
     N'using var x = ...; と書くと、スコープを抜けるときに自動で Dispose される。接続やファイルの閉じ忘れを防ぐ。', N'using var'),
    (N'IDisposable', N'あいでぃすぽーざぶる', N'.NET',
     N'後片付けが必要な型が実装するインターフェイス。Dispose() で解放する。using と組み合わせて使う。', N'IDisposable'),
    (N'例外処理', N'れいがいしょり', N'言語文法',
     N'try / catch / finally。異常が起きたときに catch で受け止め、finally で必ず後片付けをする。', N'catch ('),
    (N'コレクション', N'これくしょん', N'.NET',
     N'複数の値をまとめて持つ型。List<T> は順番付きの一覧、Dictionary<K,V> はキーで引く辞書。', N'List<'),
    (N'ジェネリック', N'じぇねりっく', N'言語文法',
     N'List<T> のように「型を後から決める」仕組み。1 つの実装をいろいろな型に使い回せる。', N'<T>'),
    (N'パターンマッチング', N'ぱたーんまっちんぐ', N'言語文法',
     N'is や switch 式で「型や値の形」を判定する書き方。switch { A => 1, _ => 0 } のように短く書ける。', N' switch'),
    (N'partial クラス', N'ぱーしゃるくらす', N'言語文法',
     N'1 つのクラスを複数ファイルに分けて書く仕組み。Windows フォームは手書き部分と自動生成部分を partial で分けている。', N'partial '),
    (N'イベント', N'いべんと', N'.NET',
     N'ボタンが押されたなどの「出来事」を通知する仕組み。+= でメソッドを登録すると、出来事が起きたときに呼ばれる。', N'+='),
    (N'デリゲート', N'でりげーと', N'.NET',
     N'メソッドそのものを変数のように渡す型。Action は戻り値なし、Func<T> は戻り値あり。', N'Func<'),
    (N'拡張メソッド', N'かくちょうめそっど', N'言語文法',
     N'第 1 引数に this を付けた static メソッド。既存の型にメソッドを足したように書ける。', N'(this '),
    (N'Windows フォーム', N'うぃんどうずふぉーむ', N'.NET',
     N'画面（ウィンドウ）を作るための昔からある仕組み。Form クラスを継承して 1 画面を表す。', N'Form'),
    (N'コントロール', N'こんとろーる', N'.NET',
     N'ボタンやテキストボックスなど画面部品のこと。フォームの Controls に追加すると表示される。', N'Controls.Add'),
    (N'InitializeComponent', N'いにしゃらいずこんぽーねんと', N'VS操作',
     N'フォームデザイナーが自動生成するメソッド。置いた部品の位置や文字を設定するコードが入っている。手で書き換えるとデザイナーの操作で消えることがある。', N'InitializeComponent'),
    (N'ADO.NET', N'えーでぃーおーどっとねっと', N'.NET',
     N'データベースへ SQL を送って結果を受け取る標準の仕組み。SqlConnection / SqlCommand / SqlDataReader を使う。', N'SqlCommand'),
    (N'パラメータクエリ', N'ぱらめーたくえり', N'SQL',
     N'SQL に値を直接埋め込まず @名前 で渡す書き方。SQL インジェクションを防ぐ基本。', N'@'),
    (N'トランザクション', N'とらんざくしょん', N'SQL',
     N'複数の更新を「全部成功か全部取り消し」にまとめる仕組み。BeginTransaction / Commit / Rollback。', N'BeginTransaction'),
    (N'主キー', N'しゅきー', N'SQL',
     N'行を 1 つに特定するための列。PRIMARY KEY で指定し、重複と NULL を許さない。', N'PRIMARY KEY'),
    (N'外部キー', N'がいぶきー', N'SQL',
     N'別の表の主キーを指す列。FOREIGN KEY で指定すると、存在しない値が入らなくなる。', N'FOREIGN KEY'),
    (N'IDENTITY', N'あいでんてぃてぃ', N'SQL',
     N'行を追加するたびに自動で連番を振る指定。SQL Server では IDENTITY(1,1) と書く。', N'IDENTITY'),
    (N'単体テスト', N'たんたいてすと', N'.NET',
     N'メソッド単位で期待どおり動くかを自動確認するコード。xUnit では [Fact] を付けたメソッドが 1 件のテストになる。', N'[Fact]'),
    (N'依存関係の注入', N'いぞんかんけいのちゅうにゅう', N'設計',
     N'必要な相手をコンストラクターで受け取る作り方。テスト時に差し替えられるようになる。', NULL),
    (N'リポジトリ', N'りぽじとり', N'設計',
     N'データベースの読み書きだけを担当するクラス。画面から SQL を追い出して見通しを良くする。', N'Repository'),
    (N'サービス', N'さーびす', N'設計',
     N'業務的な処理の流れをまとめたクラス。画面とリポジトリの間に置く。', N'Service')
) AS s (term, reading, category, description, detect_token)
ON t.term = s.term
WHEN NOT MATCHED THEN
    INSERT (term, reading, category, description, detect_token)
    VALUES (s.term, s.reading, s.category, s.description, s.detect_token);
GO

/* ---------------------------------------------------------------------------
   JavaScript（ブラウザーアプリ）の用語
   ---------------------------------------------------------------------------
   detect_token は「ソースに出てきたら用語集に載せる目印」。
   NULL の用語（npm・ビルドの仕組みなど）は、JavaScript のプロジェクトなら常に載せる。
   --------------------------------------------------------------------------- */
MERGE dbo.m_glossary AS t
USING (VALUES
    (N'npm', N'えぬぴーえむ', N'JS操作',
     N'JavaScript の部品（パッケージ）を入れる・管理する仕組み。Node.js を入れると一緒に入る。npm install で package.json に書いた部品を node_modules に取り込む。', N'npm'),
    (N'package.json', N'ぱっけーじじぇいそん', N'JS操作',
     N'npm のプロジェクト定義ファイル。名前・依存パッケージ・実行コマンド（scripts）を書く。C# の .csproj にあたる。', N'package.json'),
    (N'node_modules', N'のーどもじゅーるず', N'JS操作',
     N'npm install で作られる、依存パッケージの実体が入ったフォルダー。自分では編集せず、ソース管理にも入れない。', N'node_modules'),
    (N'開発サーバー', N'かいはつさーばー', N'JS操作',
     N'npm run dev で起動する、開発中だけ使うサーバー。ソースを保存するとブラウザーへ即反映する（ホットリロード）。', NULL),
    (N'Vite', N'う゛ぃーと', N'JS操作',
     N'開発サーバーとビルドを行う道具。ソースを必要な分だけ変換して配るので、起動と反映が速い。', N'vite'),
    (N'ES モジュール', N'いーえすもじゅーる', N'言語文法',
     N'import / export でファイル同士をつなぐ、JavaScript の標準のモジュール方式。package.json に "type": "module" と書くと有効になる。', N'import '),
    (N'CommonJS', N'こもんじぇいえす', N'言語文法',
     N'require と module.exports を使う、Node.js の従来のモジュール方式。ES モジュールとは混ぜて使えない場面がある。', N'require('),
    (N'アロー関数', N'あろーかんすう', N'言語文法',
     N'(a) => a + 1 のように書く短い関数。function と違って this を自分で持たないので、コールバックに向く。', N'=>'),
    (N'非同期処理（async / await）', N'ひどうきしょり', N'言語文法',
     N'時間のかかる処理（通信・ファイル）を待つ書き方。async を付けた関数の中でだけ await が使える。await を忘れると、結果が入る前に次へ進んでしまう。', N'await '),
    (N'Promise', N'ぷろみす', N'言語文法',
     N'「あとで結果が入る箱」。fetch などが返す。await で中身を取り出すか、.then( ) でつなぐ。', N'Promise'),
    (N'分割代入', N'ぶんかつだいにゅう', N'言語文法',
     N'const { a, b } = obj のように、まとめて取り出す書き方。React の props でよく使う。', N'} = '),
    (N'スプレッド構文', N'すぷれっどこうぶん', N'言語文法',
     N'{ ...obj, a: 1 } や [...list, x] のように、中身を展開して新しい値を作る書き方。元の値は変えない。', N'...'),
    (N'テンプレートリテラル', N'てんぷれーとりてらる', N'言語文法',
     N'バッククォートで囲む文字列。${ } の中に式を書ける。改行もそのまま書ける。', N'${'),
    (N'JSX', N'じぇいえすえっくす', N'言語文法',
     N'JavaScript の中に HTML のようなタグを書ける記法。React で画面を書くのに使う。class ではなく className と書く点に注意。', N'</'),
    (N'DOM', N'どむ', N'ブラウザー',
     N'ブラウザーが読み込んだ HTML を、操作できる形（木構造）にしたもの。React や Vue は、この書き換えを肩代わりしてくれる。', N'document.'),
    (N'fetch', N'ふぇっち', N'ブラウザー',
     N'ブラウザーからサーバーへ要求を送る関数。戻り値は Promise なので await で受ける。', N'fetch('),
    (N'localStorage', N'ろーかるすとれーじ', N'ブラウザー',
     N'ブラウザーに残る保存領域。文字列しか入らないので、オブジェクトは JSON.stringify で文字列にして入れる。', N'localStorage'),
    (N'開発者ツール', N'かいはつしゃつーる', N'ブラウザー',
     N'ブラウザーで F12 を押すと出る調査用の画面。[コンソール] でエラー、[ネットワーク] で通信、[要素] で HTML を確認できる。', NULL),
    (N'コンポーネント', N'こんぽーねんと', N'React/Vue',
     N'画面を組み立てる部品。名前は大文字で始める。入力（props）を受け取り、表示する内容を返す関数として書く。', N'export default function'),
    (N'props', N'ぷろっぷす', N'React/Vue',
     N'親の部品から子の部品へ渡す値。子の側では書き換えない（書き換えたいときは親に知らせる）。', N'props'),
    (N'state（状態）', N'すてーと', N'React/Vue',
     N'画面の中で変わる値。React では useState で持ち、set… の関数で入れ替える。直接書き換えると画面が更新されない。', N'useState'),
    (N'フック', N'ふっく', N'React/Vue',
     N'use で始まる React の関数。部品の中の決まった場所（先頭）でだけ呼べる。自分で作るものはカスタムフックと呼ぶ。', N'use'),
    (N'副作用（useEffect）', N'ふくさよう', N'React/Vue',
     N'表示した後に行う処理（通信・購読）。第 2 引数の配列に「何が変わったら実行し直すか」を書く。空配列なら最初の 1 回だけ。', N'useEffect'),
    (N'ルーティング', N'るーてぃんぐ', N'React/Vue',
     N'URL に応じて表示する画面を切り替える仕組み。ページ全体を読み込み直さずに切り替わる。', N'Route'),
    (N'単一ファイルコンポーネント', N'たんいつふぁいるこんぽーねんと', N'React/Vue',
     N'Vue の .vue ファイル。template（見た目）・script（処理）・style（スタイル）を 1 つのファイルにまとめて書く。', N'<template>'),
    (N'CORS', N'こるず', N'ブラウザー',
     N'別のポート・別のドメインへの通信をブラウザーが制限する仕組み。画面（5173）から API（3000）を呼ぶときに引っかかる。サーバー側で許可するか、開発サーバーの proxy を使う。', N'cors'),

    /* ASP.NET Core（C# で作る Web アプリ）の用語。Web アプリのときだけ用語集に載る */
    (N'ASP.NET Core', N'えーえすぴーどっとねっとこあ', N'ASP.NET',
     N'C# で Web アプリ・Web API を作るための仕組み。作ったアプリ自体が小さな Web サーバー（Kestrel）として動く。', NULL),
    (N'Razor', N'れいざー', N'ASP.NET',
     N'HTML の中に @ で C# を書ける書き方。拡張子は .cshtml で、ビルド時に C# のクラスへ変換される。', N'@page'),
    (N'Razor Pages', N'れいざーぺーじず', N'ASP.NET',
     N'1 ページを .cshtml（見た目）と .cshtml.cs（処理）の 2 枚 1 組で作る方式。URL は Pages フォルダーからの相対パスで決まる。', N'@page'),
    (N'PageModel', N'ぺーじもでる', N'ASP.NET',
     N'.cshtml.cs に書くクラス。OnGet は画面を開いたとき、OnPost はフォームを送ったときに呼ばれる。public なプロパティが画面から Model として見える。', N'PageModel'),
    (N'ハンドラー', N'はんどらー', N'ASP.NET',
     N'OnGet / OnPost のように、呼ばれ方が名前で決まるメソッド。OnPostSave のように名前を足すと asp-page-handler="Save" から呼べる。', N'OnPost'),
    (N'モデル バインド', N'もでるばいんど', N'ASP.NET',
     N'送信されたフォームの値や URL の値を、プロパティ・引数へ自動で入れる仕組み。[BindProperty] を付けると対象になる。', N'BindProperty'),
    (N'タグヘルパー', N'たぐへるぱー', N'ASP.NET',
     N'HTML のタグに asp- で始まる属性を付けると、リンク先や入力欄を ASP.NET が組み立ててくれる仕組み。', N'asp-'),
    (N'レイアウト', N'れいあうと', N'ASP.NET',
     N'全ページ共通の枠（_Layout.cshtml）。各ページの中身は @RenderBody() の位置に差し込まれる。', N'RenderBody'),
    (N'ミドルウェア', N'みどるうぇあ', N'ASP.NET',
     N'要求（リクエスト）が順番に通る処理の列。Program.cs に app.UseXxx() を並べた順で実行される。', N'app.Use'),
    (N'依存関係の注入（DI）', N'でぃーあい', N'ASP.NET',
     N'使う部品を自分で new せず、登録済みのものを受け取る仕組み。Program.cs の builder.Services.AddXxx() で登録する。', N'builder.Services'),
    (N'wwwroot', N'だぶりゅーだぶりゅーだぶりゅーるーと', N'ASP.NET',
     N'そのままブラウザーへ配られるファイルを置くフォルダー。CSS・JavaScript・画像を入れる。', N'wwwroot'),
    (N'appsettings.json', N'あっぷせってぃんぐずじぇいそん', N'ASP.NET',
     N'接続文字列などの設定を書くファイル。開発中は appsettings.Development.json の値が優先される。', N'appsettings'),
    (N'launchSettings.json', N'ろんちせってぃんぐずじぇいそん', N'ASP.NET',
     N'F5 で実行したときの待ち受け URL・環境変数・ブラウザーを開くかどうかを書いたファイル。開発機だけの設定で、発行物には含まれない。', N'launchSettings'),
    (N'Kestrel', N'けすとれる', N'ASP.NET',
     N'ASP.NET Core に内蔵された Web サーバー。dotnet run や F5 で起動すると、これが待ち受ける。', NULL),
    (N'偽造防止トークン', N'ぎぞうぼうしとーくん', N'ASP.NET',
     N'他のサイトから勝手にフォームを送られないようにする仕組み（antiforgery）。タグヘルパーで作ったフォームには自動で入る。', N'Antiforgery')
) AS s (term, reading, category, description, detect_token)
ON t.term = s.term
WHEN NOT MATCHED THEN
    INSERT (term, reading, category, description, detect_token)
    VALUES (s.term, s.reading, s.category, s.description, s.detect_token);
GO

/* ---------------------------------------------------------------------------
   既に作ってある環境への追加
   ---------------------------------------------------------------------------
   上の MERGE は「無ければ入れる」だけなので、既存の設定は変わらない。
   JavaScript のブラウザーアプリを読めるように、足りない拡張子だけを後ろに足す。
   何度実行しても重複しない。
   --------------------------------------------------------------------------- */
DECLARE @extensions TABLE (ext nvarchar(20));
INSERT INTO @extensions (ext) VALUES (N'.jsx'), (N'.tsx'), (N'.vue'), (N'.mjs'), (N'.cjs'), (N'.scss');

DECLARE @current nvarchar(1000) =
    (SELECT setting_value FROM dbo.m_setting WHERE setting_key = N'scan.include_extensions');

IF @current IS NOT NULL
BEGIN
    DECLARE @missing nvarchar(1000) =
        (SELECT STRING_AGG(ext, N';') WITHIN GROUP (ORDER BY ext)
         FROM @extensions
         WHERE N';' + @current + N';' NOT LIKE N'%;' + ext + N';%');

    IF @missing IS NOT NULL AND LEN(@missing) > 0
    BEGIN
        UPDATE dbo.m_setting
        SET setting_value = @current + N';' + @missing
        WHERE setting_key = N'scan.include_extensions';

        PRINT '読み込み対象の拡張子に ' + @missing + ' を追加しました。';
    END
END
GO

/* --------------------------- m_definition_source ---------------------------
   C# の言語定義の取得元。いずれも Microsoft 公式のドキュメント原典。
   learn.microsoft.com の記事は dotnet/docs リポジトリの Markdown から生成されており、
   HTML よりも解析しやすいので raw の Markdown を取得する。
   --------------------------------------------------------------------------- */
MERGE dbo.m_definition_source AS t
USING (VALUES
    (N'csharp-keywords',
     N'C# のキーワード（予約語・文脈キーワード）',
     N'https://raw.githubusercontent.com/dotnet/docs/main/docs/csharp/language-reference/keywords/index.md',
     N'Keywords',
     N'Microsoft 公式ドキュメント（dotnet/docs）の原典。learn.microsoft.com の「C# のキーワード」と同じ内容。'),
    (N'csharp-operators',
     N'C# の演算子（優先順位表）',
     N'https://raw.githubusercontent.com/dotnet/docs/main/docs/csharp/language-reference/operators/index.md',
     N'Operators',
     N'Microsoft 公式ドキュメント（dotnet/docs）の原典。演算子と、その優先順位の分類。'),
    (N'csharp-versions',
     N'C# の言語バージョンごとの追加機能',
     N'https://raw.githubusercontent.com/dotnet/csharplang/main/Language-Version-History.md',
     N'VersionHistory',
     N'C# 言語設計の公式リポジトリ（dotnet/csharplang）。どの機能がどの版で入ったかの一次情報。')
) AS s (source_key, title, url, source_kind, remarks)
ON t.source_key = s.source_key
WHEN NOT MATCHED THEN
    INSERT (source_key, title, url, source_kind, remarks)
    VALUES (s.source_key, s.title, s.url, s.source_kind, s.remarks);
GO

/* ---------------------------------------------------------------------------
   JavaScript 側の取得元
   ---------------------------------------------------------------------------
   C# は Microsoft 1 社が仕様も文書も持っているが、JavaScript は
   「言語仕様（TC39）」「言語の説明（MDN）」「実行環境（Node.js）」
   「フレームワーク（React / Vue）」で、一次情報の場所が分かれている。
   それぞれの公式リポジトリの原典（Markdown / JSON）を取得する。
   --------------------------------------------------------------------------- */
MERGE dbo.m_definition_source AS t
USING (VALUES
    (N'js-keywords', N'JavaScript',
     N'JavaScript のキーワード（予約語・文脈キーワード）',
     N'https://raw.githubusercontent.com/mdn/content/main/files/en-us/web/javascript/reference/lexical_grammar/index.md',
     N'Keywords',
     N'MDN（mdn/content）の原典。developer.mozilla.org の「Lexical grammar」と同じ内容。'),
    (N'js-operators', N'JavaScript',
     N'JavaScript の演算子・式',
     N'https://raw.githubusercontent.com/mdn/content/main/files/en-us/web/javascript/reference/operators/index.md',
     N'Operators',
     N'MDN（mdn/content）の原典。式と演算子の分類つき一覧。'),
    (N'js-versions', N'JavaScript',
     N'ECMAScript の版ごとの追加機能（TC39）',
     N'https://raw.githubusercontent.com/tc39/proposals/main/finished-proposals.md',
     N'VersionHistory',
     N'言語仕様を決める TC39 の公式リポジトリ。stage 4（仕様入り）になった提案と、その公開年。'),
    (N'node-modules', N'Node',
     N'Node.js の組み込みモジュール一覧',
     N'https://raw.githubusercontent.com/nodejs/node/main/doc/api/index.md',
     N'ApiReference',
     N'Node.js 本体（nodejs/node）の API ドキュメント目次。npm install せずに使えるモジュール。'),
    (N'node-releases', N'Node',
     N'Node.js の版とサポート期限',
     N'https://raw.githubusercontent.com/nodejs/Release/main/README.md',
     N'VersionHistory',
     N'Node.js のリリース管理リポジトリ。LTS の開始・終了時期の一次情報。'),
    (N'react-api', N'React',
     N'React の API（フック・コンポーネント）',
     N'https://raw.githubusercontent.com/reactjs/react.dev/main/src/sidebarReference.json',
     N'ApiReference',
     N'React 公式サイト（react.dev）のリファレンス目次。フック・組み込みコンポーネント・API の一覧。'),
    (N'vue-reactivity', N'Vue',
     N'Vue のリアクティビティ API',
     N'https://raw.githubusercontent.com/vuejs/docs/main/src/api/reactivity-core.md',
     N'ApiReference',
     N'Vue 公式ドキュメント（vuejs/docs）。ref / computed / watch など、値の変化を扱う API。'),
    (N'vue-lifecycle', N'Vue',
     N'Vue のライフサイクル API',
     N'https://raw.githubusercontent.com/vuejs/docs/main/src/api/composition-api-lifecycle.md',
     N'ApiReference',
     N'Vue 公式ドキュメント。onMounted など、表示・更新・破棄のタイミングで動く API。'),
    (N'vue-directives', N'Vue',
     N'Vue の組み込みディレクティブ',
     N'https://raw.githubusercontent.com/vuejs/docs/main/src/api/built-in-directives.md',
     N'ApiReference',
     N'Vue 公式ドキュメント。v-if / v-for / v-model など、テンプレートに書く指示。'),
    (N'vue-components', N'Vue',
     N'Vue の組み込みコンポーネント',
     N'https://raw.githubusercontent.com/vuejs/docs/main/src/api/built-in-components.md',
     N'ApiReference',
     N'Vue 公式ドキュメント。<Transition> / <Teleport> など、最初から使えるコンポーネント。')
) AS s (source_key, tech, title, url, source_kind, remarks)
ON t.source_key = s.source_key
WHEN NOT MATCHED THEN
    INSERT (source_key, tech, title, url, source_kind, remarks)
    VALUES (s.source_key, s.tech, s.title, s.url, s.source_kind, s.remarks);
GO

/* ---------------------------------------------------------------------------
   ASP.NET Core（Web アプリ）の取得元
   ---------------------------------------------------------------------------
   C# の言語仕様と同じ Microsoft の一次情報だが、置き場所が別のリポジトリになる。
   ・Razor の書き方とタグヘルパー … dotnet/AspNetCore.Docs（learn.microsoft.com の元原稿）
   ・版とサポート期限             … dotnet/core の releases-index.json
     （ASP.NET Core の版番号は .NET 本体と同じ番号で進むので、ここ 1 か所で分かる）
   --------------------------------------------------------------------------- */
MERGE dbo.m_definition_source AS t
USING (VALUES
    (N'aspnet-razor', N'AspNet',
     N'Razor の書き方（ディレクティブ）',
     N'https://raw.githubusercontent.com/dotnet/AspNetCore.Docs/main/aspnetcore/mvc/views/razor.md',
     N'Keywords',
     N'ASP.NET Core 公式ドキュメント（dotnet/AspNetCore.Docs）の原典。@page / @model など、.cshtml の先頭に書く指示。'),
    (N'aspnet-taghelpers', N'AspNet',
     N'組み込みタグヘルパー',
     N'https://raw.githubusercontent.com/dotnet/AspNetCore.Docs/main/aspnetcore/includes/built-in-TH.md',
     N'ApiReference',
     N'ASP.NET Core 公式ドキュメント。一覧ページ（built-in Tag Helpers）が読み込んでいる実体の一覧。'),
    (N'aspnet-middleware', N'AspNet',
     N'組み込みミドルウェア（要求の通り道）',
     N'https://raw.githubusercontent.com/dotnet/AspNetCore.Docs/main/aspnetcore/fundamentals/middleware/index.md',
     N'ApiReference',
     N'ASP.NET Core 公式ドキュメントの「Built-in middleware」表。Program.cs に並べる順番の指針も載っている。'),
    (N'aspnet-releases', N'AspNet',
     N'ASP.NET Core の版とサポート期限',
     N'https://raw.githubusercontent.com/dotnet/core/main/release-notes/releases-index.json',
     N'VersionHistory',
     N'.NET の公式リポジトリ（dotnet/core）。LTS / STS の区別とサポート終了日の一次情報。')
) AS s (source_key, tech, title, url, source_kind, remarks)
ON t.source_key = s.source_key
WHEN NOT MATCHED THEN
    INSERT (source_key, tech, title, url, source_kind, remarks)
    VALUES (s.source_key, s.tech, s.title, s.url, s.source_kind, s.remarks);
GO

/* 言語定義の取得に関する設定 */
MERGE dbo.m_setting AS t
USING (VALUES
    (N'definition.timeout_seconds', N'60', N'公式ドキュメント取得のタイムアウト（秒）'),
    (N'definition.user_agent', N'SourceTutor/1.0 (+definition-updater)', N'取得時に名乗る User-Agent')
) AS s (setting_key, setting_value, description)
ON t.setting_key = s.setting_key
WHEN NOT MATCHED THEN
    INSERT (setting_key, setting_value, description) VALUES (s.setting_key, s.setting_value, s.description);
GO

PRINT 'Master data seeded.';
GO
