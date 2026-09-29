namespace SourceTutor.Core.Models;

/// <summary>ファイルの記述言語。</summary>
public enum LanguageKind
{
    Unknown = 0,
    CSharp,
    Sql,
    Json,
    Xml,
    MsBuild,
    Solution,
    Resx,
    Markdown,
    Text,
    PowerShell,
    Batch,
    Html,
    Css,
    JavaScript,
    TypeScript,
    /// <summary>React の JSX（.jsx）。</summary>
    Jsx,
    /// <summary>TypeScript の JSX（.tsx）。</summary>
    Tsx,
    /// <summary>Vue の単一ファイルコンポーネント（.vue）。</summary>
    Vue,
    /// <summary>Razor（.cshtml / .razor）。HTML の中に C# を書く書き方。</summary>
    Razor,
}

/// <summary>
/// ASP.NET Core の作り方（画面の組み立て方）。
/// 同じ .NET でも、WinForms とは「プロジェクトの作り方・実行のしかた・画面の作り方」が変わるので、
/// ここで見分けて手順書の章を切り替える。
/// </summary>
public enum AspNetStyle
{
    /// <summary>ASP.NET Core ではない。</summary>
    None = 0,
    /// <summary>Razor Pages（Pages フォルダーに .cshtml と .cshtml.cs を置く）。</summary>
    RazorPages = 1,
    /// <summary>MVC（Controllers と Views に分ける）。</summary>
    Mvc = 2,
    /// <summary>Blazor（.razor のコンポーネント）。</summary>
    Blazor = 3,
    /// <summary>画面を持たない Web API（コントローラー、または最小 API）。</summary>
    WebApi = 4,
    /// <summary>Program.cs に直接ルートを書く最小 API。</summary>
    MinimalApi = 5,
}

/// <summary>
/// ソースツリー全体の技術スタック。
/// 手順書の書き方（Visual Studio の操作か、ターミナルの npm コマンドか）がここで変わる。
/// </summary>
public enum StackKind
{
    /// <summary>.NET（C# / Visual Studio）。</summary>
    DotNet = 0,
    /// <summary>JavaScript / TypeScript（Node.js・npm・VS Code）。</summary>
    JavaScript = 1,
    /// <summary>両方を含む（.NET のバックエンド + JS のフロントエンドなど）。</summary>
    Mixed = 2,
}

/// <summary>JavaScript 側で使っているフレームワーク。</summary>
public enum WebFramework
{
    None = 0,
    React = 1,
    Vue = 2,
    /// <summary>フレームワークなしの素の JavaScript。</summary>
    Vanilla = 3,
}

/// <summary>
/// ファイルが担う役割。手順書の書き方（どのテンプレートで追加するか、手で書くのか）を決める。
/// </summary>
public enum FileRole
{
    Unknown = 0,
    /// <summary>.sln</summary>
    Solution,
    /// <summary>.csproj</summary>
    ProjectFile,
    /// <summary>Main を持つ起動ファイル</summary>
    EntryPoint,
    /// <summary>ふつうの .cs</summary>
    Source,
    /// <summary>Form を継承した画面クラス</summary>
    WinFormsForm,
    /// <summary>UserControl を継承した画面部品</summary>
    UserControl,
    /// <summary>*.Designer.cs（フォームデザイナーが生成）</summary>
    Designer,
    /// <summary>*.resx</summary>
    Resource,
    /// <summary>obj 配下や AssemblyInfo など、ビルドが作るソース</summary>
    BuildGenerated,
    /// <summary>appsettings.json / app.config</summary>
    Config,
    /// <summary>.sql</summary>
    SqlScript,
    /// <summary>テストコード</summary>
    Test,
    /// <summary>.ps1 / .bat</summary>
    Script,
    /// <summary>.md / .txt</summary>
    Document,
    /// <summary>css / js / html などの添付物</summary>
    Asset,

    /* ここから下は JavaScript / TypeScript のプロジェクト用（既存の値は変えない） */

    /// <summary>package.json（npm のプロジェクト定義）</summary>
    PackageManifest,
    /// <summary>package-lock.json / yarn.lock（npm が作る）</summary>
    LockFile,
    /// <summary>vite.config.js / tsconfig.json などのビルド設定</summary>
    BuildConfig,
    /// <summary>index.html（ブラウザーが最初に読む HTML）</summary>
    WebPage,
    /// <summary>React / Vue のコンポーネント</summary>
    Component,
    /// <summary>画面全体を表す React / Vue のビュー（views / pages 配下）</summary>
    WebView,
    /// <summary>.css / .scss</summary>
    StyleSheet,
    /// <summary>ふつうの .js / .ts モジュール</summary>
    JsModule,
    /// <summary>Express などのサーバー側ルート</summary>
    ServerRoute,

    /* ここから下は ASP.NET Core 用（既存の値は変えない） */

    /// <summary>画面の見た目（.cshtml / .razor）</summary>
    RazorPage,
    /// <summary>画面の処理（*.cshtml.cs の PageModel）</summary>
    RazorPageModel,
    /// <summary>_Layout / _ViewStart / _ViewImports / Shared 配下など、画面の土台</summary>
    RazorLayout,
    /// <summary>MVC のコントローラー</summary>
    MvcController,
    /// <summary>wwwroot 配下の、そのままブラウザーへ配られるファイル</summary>
    StaticWebAsset,
}

/// <summary>
/// 教える順番を決めるための層。値が小さいほど先に作る。
/// </summary>
public enum CodeLayer
{
    Solution = 0,
    ProjectFile = 1,
    Configuration = 2,
    Database = 3,
    Model = 4,
    Utility = 5,
    /// <summary>判定できなかったもの。共通の道具である可能性が高いので、早めに作る位置に置く。</summary>
    Other = 6,
    DataAccess = 7,
    Repository = 8,
    Service = 9,
    UiSupport = 10,
    UiForm = 11,
    EntryPoint = 12,
    Test = 13,
    Script = 14,
    Document = 15,
}

/// <summary>ソースコードから取り出した構造の種類。</summary>
public enum CodeElementKind
{
    Namespace = 0,
    Class,
    Record,
    Struct,
    Interface,
    Enum,
    Delegate,
    Constructor,
    Method,
    Property,
    Field,
    Event,
    EnumMember,
    SqlTable,
    SqlColumn,

    /* JavaScript / TypeScript 用 */

    /// <summary>function 宣言・アロー関数</summary>
    Function,
    /// <summary>const / let / var の宣言</summary>
    Variable,
    /// <summary>React / Vue のコンポーネント</summary>
    UiComponent,
    /// <summary>React のカスタムフック（use で始まる関数）</summary>
    Hook,
    /// <summary>.vue の template / script / style ブロック</summary>
    VueBlock,
    /// <summary>import している別ファイル・パッケージ</summary>
    Import,
    /// <summary>export しているもの</summary>
    Export,

    /* ASP.NET Core（Razor）用 */

    /// <summary>@page / @model / @inject など、Razor の先頭に書く指示</summary>
    RazorDirective,
    /// <summary>@section Scripts { … } のように、レイアウトへ差し込むかたまり</summary>
    RazorSection,
    /// <summary>Razor ページの処理（OnGet / OnPost などのハンドラー）</summary>
    RazorHandler,
}

/// <summary>ファイル間・プロジェクト間の依存の種類。</summary>
public enum DependencyKind
{
    /// <summary>コードの中で別ファイルの型を使っている</summary>
    TypeReference = 0,
    /// <summary>.csproj の ProjectReference</summary>
    ProjectReference,
    /// <summary>.csproj の PackageReference（NuGet）</summary>
    PackageReference,
    /// <summary>.csproj の Compile Include（別フォルダのソース共有）</summary>
    CompileInclude,
    /// <summary>SQL のテーブルを参照している</summary>
    SqlReference,
}

/// <summary>手順 1 件の種類。閲覧画面の色分けと出力の書式に使う。</summary>
public enum StepKind
{
    Overview = 0,
    Environment,
    CreateSolution,
    CreateProject,
    ConfigureProject,
    AddPackage,
    AddProjectReference,
    CreateFolder,
    Database,
    AddFile,
    IdeGenerated,
    Build,
    Run,
    Verify,
    Troubleshoot,
    Glossary,
}
