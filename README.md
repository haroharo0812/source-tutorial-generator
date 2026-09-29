# ソースコード解説手順書ジェネレーター

指定したフォルダーのソースコードを読み込んで登録し、
**そのプログラムをゼロから作り直すための手順書**（Visual Studio の操作を含む）を自動生成する
Windows フォーム アプリです。

- C# / .NET 10 / Windows フォーム
- SQL Server 2022 Express（`SourceTutorDb`）
- テスト 489 件（`dotnet test`）

## 読み込めるソース

| ソースの種類 | 手順書の書き方 |
| --- | --- |
| C# / .NET（WinForms・コンソール・クラスライブラリ・テスト） | Visual Studio の画面操作 |
| **C# の Web アプリ（ASP.NET Core：Razor Pages・MVC・Blazor・Web API）** | Visual Studio の画面操作＋ブラウザーでの確認（URL つき） |
| JavaScript / TypeScript のブラウザーアプリ（React・Vue・素の JS） | ターミナルの npm コマンドと VS Code の操作 |
| Node.js のサーバー | 同上（`npm start` / `node --test`） |
| 両方を含むもの（C# のサーバー + React の画面など） | 両方の章を出す |

`package.json` / `.jsx` / `.tsx` / `.vue` があると JavaScript として扱い、
「Node.js を入れる → `npm create vite` → `npm install` → `npm run dev`」の手順書になります。

`.csproj` が `Microsoft.NET.Sdk.Web` か、`.cshtml` / `.razor` があると ASP.NET Core として扱い、
「[ASP.NET と Web 開発] を入れる → Web アプリのテンプレートで作る → 画面は .cshtml と .cshtml.cs の 2 枚 1 組 →
F5 でブラウザーが開く」の手順書になります。ページごとに開く URL も一覧にします
（`Properties\launchSettings.json` に書かれたポートを読み取ります）。

## 何が出てくるか

1 ファイル 1 手順で、次がすべて書かれた手順書が出ます。

- Visual Studio Community のインストールとワークロードの選択
- ソリューション／プロジェクトの作成（選ぶテンプレート名・入力する名前・フレームワーク）
- NuGet パッケージと参照の追加（GUI と `dotnet` コマンドの両方）
- フォルダーの作成
- データベースの構築（SSMS / sqlcmd）
- ソースファイルごとの「追加操作 → コード全文 → 逐条解説 → 確認 → つまずきやすい点」
- **IDE / ビルドが自動生成するファイル**（`.sln` / `.csproj` / `*.Designer.cs` / `*.resx` / `obj` / `bin`）を
  「手で作らない」と明示した説明
- ビルド（Ctrl+Shift+B）と実行（F5）、エラーの読み方
- ソース内で実際に使われている文法だけを集めた用語集
- ソースで使っている言語のキーワード・API 一覧（公式の分類と説明ページ付き）
  - C# … Microsoft 公式
  - ASP.NET Core … Razor のディレクティブ（`@page` など）・タグヘルパー・ミドルウェア
  - JavaScript … MDN / TC39、Node.js の組み込みモジュール、React のフック、Vue の API

出力は Markdown / HTML（1 枚完結・進捗チェック付き）/ テキスト。

## はじめかた

```powershell
powershell -ExecutionPolicy Bypass -File build\setup-database.ps1
powershell -ExecutionPolicy Bypass -File build\create-shortcut.ps1
```

デスクトップにショートカットができます。コマンドから直接起動する場合は次のとおりです。

```powershell
powershell -ExecutionPolicy Bypass -File build\run-app.ps1
```

親フォルダーの下にあるプロジェクトをまとめて登録したいときは、
① タブの［一括登録…］、または `SourceTutor.App.exe --bulk` で一括登録の画面を直接開けます。

試した登録を片付けたいときは、① タブの［**すべて消して初期状態に戻す…**］
（［ツール］メニューにも同じ項目）で、登録したソースと手順書をまとめて消せます。
マスタ（設定・項目テンプレート・用語集・⑦ の取得元）は残るので、`setup-database.ps1` の直後と同じ状態に戻ります。
⑦ で取り込んだ定義を消すかどうかは、確認画面のチェックで選べます。**元に戻せません。**

## 進め方（① → ④ → ⑥）

**登録しただけでは手順書のファイルはできません。** 次の 3 段階です。

| 段階 | タブ | 押すボタン |
| --- | --- | --- |
| ソースを取り込む | ① ソース登録 | ［読み込んで解析］→［データベースへ登録］（複数まとめてなら［一括登録…］） |
| 手順書を作る | ④ 手順書を作る | ［手順書を生成する］ |
| ファイルにする | ⑥ 書き出し | ［書き出す］（Markdown / HTML / テキスト） |

**最新の仕様の取り込み（⑦）は、画面の一番上の帯から**いつでも開けます。
左に「いまの定義: 語 587 件 / 機能 286 件　最終取得: …」が出て、右の
［**⑦ 最新の仕様を公式から取り込む**］でそのタブへ移動します（［ツール］メニューからも開けます）。

各タブの一番下に**「次にやること」の帯**があり、青いボタンで次の段階へ進めます。
① で行を選んで［選んだプロジェクトの手順書を作る（④へ）］を押せば、
プロジェクトが選ばれた状態で ④ が開きます。一括登録の画面にも［④ 手順書を作る へ進む］があります。

詳しい使い方は [docs/利用手順書.md](docs/利用手順書.md)、
設計は [docs/設計書.md](docs/設計書.md) を参照してください。

## 実物のサンプル

`samples/` に、実際に生成した手順書を 4 種類入れています。

| サンプル | 元にしたソース | 中身 |
| --- | --- | --- |
| `サンプル_SourceTutorialGenerator.*` | **このアプリ自身**（C# / WinForms、104 ファイル / 31,542 行） | 20 章 / 144 手順。Visual Studio の操作で作る手順書 |
| `サンプル_ReactBrowserApp.*` | **React + Vite のブラウザーアプリ**（103 ファイル / 32,485 行） | 14 章 / 130 手順。npm と VS Code で作る手順書 |
| `サンプル_VueBrowserApp.*` | **Vue 3 + Vite のブラウザーアプリ**（18 ファイル / 2,431 行） | 14 章 / 44 手順。単一ファイルコンポーネント（.vue）の手順書 |
| `サンプル_AspNetCoreWebApp.*` | **ASP.NET Core の Web アプリ**（Razor Pages、313 ファイル / 43,008 行） | 13 章 / 335 手順。.cshtml と .cshtml.cs を 2 枚 1 組で作り、ページごとの URL で確認する手順書 |

それぞれ `.html`（目次・検索・進捗チェック付き）／`.md`／`.txt` の 3 形式があります。

Vue のサンプルの元ソースは `Desktop\Calude\vue-task-sample`（Vue 3 + Vite + Pinia + Vue Router）です。
手順書の内容どおりに動くことを確かめるため、`npm install` → `npm run dev` まで実行してブラウザーで動作確認しています
（確認後に `node_modules` と `dist` は消してありますが、どちらも読み込み対象外なので再登録しても結果は同じです）。

## 画面

`build/screenshots/` に全 7 タブと一括登録画面の実行時スクリーンショットがあります。

| タブ | 内容 |
| --- | --- |
| ① ソース登録 | フォルダーを読み込み、内容を確認して登録。**一括登録**もここから |
| ② ソース閲覧 | ファイル本文と構造（クラス・メソッド） |
| ③ 解析結果 | 依存関係・NuGet・自動生成ファイル・作る順番 |
| ④ 手順書を作る | オプションを選んで生成 |
| ⑤ 手順書を読む | 1 手順ずつ確認 |
| ⑥ 書き出し | Markdown / HTML / テキスト |
| ⑦ 定義の更新 | C# / ASP.NET Core / JavaScript / Node.js / React / Vue の定義を、それぞれの公式から取り込み |
