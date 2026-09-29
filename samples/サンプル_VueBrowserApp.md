# Vue ブラウザーアプリ（vue-task-sample） を作る手順書（ゼロから作る）

> Visual Studio Code + Node.js / Vue のブラウザーアプリ + Vite + テストあり

- 生成日時: 2026-09-24 21:53
- 章: 14 章 / 手順: 44 件

---

## 目次

- **第 1 章　この手順書で作るもの**
    - 手順 1　完成するとどうなるか
    - 手順 2　作業の流れ（章の一覧）
    - 手順 3　この手順書の読み方
- **第 2 章　開発環境を用意する（Node.js）**
    - 手順 4　Node.js を入れる
    - 手順 5　Visual Studio Code を入れる
    - 手順 6　作業フォルダーを開いてターミナルを出す
- **第 3 章　プロジェクトを作る（npm）**
    - 手順 7　どんな構成にするかを確認する
    - 手順 8　vue-task-sample を作る（Vue（Vite））
    - 手順 9　vue-task-sample にパッケージを入れる（6 件）
    - 手順 10　package.json の中身を確認する
    - 手順 11　vite.config.js を作る（ビルドの設定）
- **第 4 章　フォルダーを作る**
    - 手順 12　vue-task-sample の中にフォルダーを作る（8 件）
- **第 5 章　API を呼ぶ部分・サーバーの処理を作る**
    - 手順 13　この章で作るファイル（1 件）
    - 手順 14　src\api\client.js を作る
- **第 6 章　画面部品とスタイルを作る**
    - 手順 15　この章で作るファイル（6 件）
    - 手順 16　src\components\TaskForm.vue を作る
    - 手順 17　src\components\TaskItem.vue を作る
    - 手順 18　src\composables\useAsync.js を作る
    - 手順 19　src\router\index.js を作る
    - 手順 20　src\stores\tasks.js を作る
    - 手順 21　src\styles.css を作る
- **第 7 章　画面（ビュー）を作る**
    - 手順 22　この章で作るファイル（4 件）
    - 手順 23　src\App.vue を作る
    - 手順 24　src\views\AboutView.vue を作る
    - 手順 25　src\views\TaskDetailView.vue を作る
    - 手順 26　src\views\TaskListView.vue を作る
- **第 8 章　入口（HTML と起動スクリプト）を作る**
    - 手順 27　この章で作るファイル（2 件）
    - 手順 28　index.html を作る
    - 手順 29　src\main.js を作る
- **第 9 章　単体テストを書く**
    - 手順 30　この章で作るファイル（1 件）
    - 手順 31　tests\tasks.test.js を作る
- **第 10 章　ビルドで自動生成されるファイル（作らなくてよいもの）**
    - 手順 32　何が自動で作られるのかを知る 〔自動生成〕
    - 手順 33　読み込んだソースに含まれていた自動生成ファイル（1 件） 〔自動生成〕
- **第 11 章　ビルドする（npm run build）**
    - 手順 34　本番用のファイルを作る
- **第 12 章　実行して動きを確かめる**
    - 手順 35　開発サーバーを起動する
    - 手順 36　うまく動かないときの調べ方
- **第 13 章　テストを動かす**
    - 手順 37　テストを実行する
- **第 14 章　用語集**
    - 手順 38　このソースで使っている JavaScript のキーワード・API（36 語）
    - 手順 39　言語文法（14 語）
    - 手順 40　.NET（2 語）
    - 手順 41　設計（1 語）
    - 手順 42　JS操作（1 語）
    - 手順 43　React/Vue（3 語）
    - 手順 44　ブラウザー（2 語）

---

## 第 1 章　この手順書で作るもの

### 手順 1　完成するとどうなるか

**ねらい**　これから作るものの全体像をつかむ。

■ 作るもの: Vue ブラウザーアプリ（vue-task-sample）
■ 種別: Vue のブラウザーアプリ + Vite + テストあり

■ 規模
・プロジェクト: 1 個
・自分で書くファイル: 17 個（670 行）
・自動生成されるファイル: 1 個（手で作らない）
・宣言する型（クラスなど）: 1 個

■ プロジェクトの構成
● vue-task-sample　（Vue（Vite） / ）
　ファイル 18 個 / NuGet 6 件

■ 作る順番の考え方
下の層（他から使われるもの）から上の層（使う側）へ向かって作ります。
こうすると、コードを書いた時点で必要な相手がすでにあるので、途中でビルドが通らなくなりません。

　 1. プロジェクト設定　（1 ファイル）
　 2. 設定ファイル　（1 ファイル）
　 3. 処理の流れ　（1 ファイル）
　 4. 画面の部品・土台　（6 ファイル）
　 5. 画面（フォーム）　（4 ファイル）
　 6. 起動処理　（2 ファイル）
　 7. 単体テスト　（1 ファイル）
　 8. ドキュメント　（1 ファイル）


### 手順 2　作業の流れ（章の一覧）

**ねらい**　どの順番で進めるかを確認する。上から順に進めれば、作った時点で必ず動く状態になる。

全部で 14 章 / 44 手順です。

第 1 章　この手順書で作るもの　（手順 1 〜 3 / 3 手順）
第 2 章　開発環境を用意する（Node.js）　（手順 4 〜 6 / 3 手順）
第 3 章　プロジェクトを作る（npm）　（手順 7 〜 11 / 5 手順）
第 4 章　フォルダーを作る　（手順 12 〜 12 / 1 手順）
第 5 章　API を呼ぶ部分・サーバーの処理を作る　（手順 13 〜 14 / 2 手順）
第 6 章　画面部品とスタイルを作る　（手順 15 〜 21 / 7 手順）
第 7 章　画面（ビュー）を作る　（手順 22 〜 26 / 5 手順）
第 8 章　入口（HTML と起動スクリプト）を作る　（手順 27 〜 29 / 3 手順）
第 9 章　単体テストを書く　（手順 30 〜 31 / 2 手順）
第 10 章　ビルドで自動生成されるファイル（作らなくてよいもの）　（手順 32 〜 33 / 2 手順）
第 11 章　ビルドする（npm run build）　（手順 34 〜 34 / 1 手順）
第 12 章　実行して動きを確かめる　（手順 35 〜 36 / 2 手順）
第 13 章　テストを動かす　（手順 37 〜 37 / 1 手順）
第 14 章　用語集　（手順 38 〜 44 / 7 手順）

※ 章はこの順に進める前提で書いています。飛ばすと、参照先が無くてビルドできない状態になります。


### 手順 3　この手順書の読み方

**ねらい**　記号の意味と、つまずいたときの戻り方を知る。

この手順書は、1 つの「手順」に次の 5 つが入っています。

1. ねらい　… この手順で何ができるようになるか。
2. Visual Studio の操作　… クリックする場所と入力する文字。上から順に 1 行ずつ実行します。
3. 入力するコード　… そのまま貼り付けて構いません。全文が載っています。
4. コードの解説　… 何のための行なのか。用語は都度説明します。
5. 確認とつまずき　… ここまでで確認できること／よくある失敗。

◆ IDE が自動生成するファイルについて
Visual Studio が自動で作るファイル（.sln、.csproj、*.Designer.cs、*.resx、obj フォルダーの中身など）は、
「自動生成」と明記し、手で作らないことが分かるようにしています。
内容は確認用に載せていますが、書き写す必要はありません。

◆ うまくいかないときは
・エラーは上から 1 件ずつ直します（1 つの原因で複数のエラーが出ることがよくあります）。
・手順を飛ばしていないかを確認します。特にフォルダーの作成とプロジェクト参照の追加は忘れやすい場所です。
・この手順書には「困ったときは」の章があります（ビルドエラーと実行時エラーの一覧）。

◆ 解説の細かさ: ゼロベースの初心者向け（操作・用語・コードの読み方まで書く）

**確認**

- [ ] 手順の番号は通し番号です。中断したら、最後に終えた手順番号を覚えておくと再開しやすくなります。


## 第 2 章　開発環境を用意する（Node.js）

### 手順 4　Node.js を入れる

**ねらい**　JavaScript をブラウザーの外でも動かせるようにする。npm（パッケージ管理）も一緒に入る。

ブラウザーアプリでも、開発中は Node.js を使います。役割は 2 つです。

・npm … 他の人が作った部品（パッケージ）を入れる・管理する。
・開発サーバー … ソースを保存すると自動で画面へ反映し、複数ファイルを 1 つにまとめて配る。

版は LTS（長期サポート版）を選んでおけば問題ありません。

**ターミナル / エディターでの操作**

1. ブラウザーで https://nodejs.org/ja を開く。
2. [LTS]（長期サポート版）と書かれた方のボタンを押して、インストーラーをダウンロードする。
3. ダウンロードした .msi を実行し、既定のまま [Next] を押していく（「Add to PATH」のチェックは付けたままにする）。
4. インストールが終わったら、いったんターミナル（コマンド プロンプト / PowerShell）を開き直す。
5. node -v と入力して Enter。v22.x のようにバージョンが出れば成功。
6. npm -v と入力して Enter。10.x のように出れば、パッケージ管理の npm も使える。

**確認**

- [ ] node -v と npm -v の両方がバージョンを返す。

**つまずきやすい点**

- インストール後にターミナルを開き直さないと、node コマンドが見つからないことがある。
- 会社の端末でプロキシがある場合、npm install が失敗する。npm config set proxy で設定するか、情報システム部門に確認する。


### 手順 5　Visual Studio Code を入れる

**ねらい**　JavaScript を書くエディターを用意する。Visual Studio ではなく、軽い方の VS Code を使う。

JavaScript のブラウザーアプリは、Visual Studio の「画面デザイナー」のような仕組みを使いません。画面もコードで書くので、エディターとターミナルがあれば作れます。

**ターミナル / エディターでの操作**

1. ブラウザーで https://code.visualstudio.com/ を開き、[Download for Windows] を押す。
2. ダウンロードしたインストーラーを実行する。「PATH への追加」にチェックが入っていることを確認して進める。
3. Visual Studio Code を起動し、左端の [拡張機能]（四角が 4 つのアイコン）を開く。
4. 検索ボックスに「Vue」と入力し、[Vue - Official] を入れる（.vue ファイルの色分けと補完に必要）。
5. [ファイル] > [フォルダーを開く] で、これから作る作業用フォルダーを開けるようにしておく。

**確認**

- [ ] VS Code でフォルダーを開き、Ctrl+@ でターミナルが出る。


### 手順 6　作業フォルダーを開いてターミナルを出す

**ねらい**　これ以降のコマンドをすべてこのターミナルで実行する。

**ターミナル / エディターでの操作**

1. エクスプローラーで、作業用のフォルダー（例: C:\work\Vue ブラウザーアプリ（vue-task-sample））を作る。深い階層や日本語を含むパスは避ける。
2. Visual Studio Code で [ファイル] > [フォルダーを開く] を選び、作ったフォルダーを開く。
3. [表示] > [ターミナル]（または Ctrl+@）でターミナルを開く。以降のコマンドはここに入力する。
4. ターミナルの左側に、いま開いているフォルダーのパスが出ていることを確認する。

**確認**

- [ ] ターミナルの現在位置が、作業フォルダーになっている。

**つまずきやすい点**

- フォルダーを開かずにターミナルを開くと、別の場所でコマンドを実行してしまう。npm ERR! code ENOENT が出たらここを疑う。


## 第 3 章　プロジェクトを作る（npm）

### 手順 7　どんな構成にするかを確認する

**ねらい**　作るものが 1 つなのか、画面とサーバーの 2 つなのかを先に決める。

このアプリは package.json が 1 個あります。package.json 1 個が「1 つの npm プロジェクト」です。

・package.json　… vue-task-sample（Vue（Vite））
　　ブラウザーで動く画面。Vue の単一ファイルコンポーネントで作る。
　　コマンド: npm run dev / npm run build / npm run preview / npm run test


### 手順 8　vue-task-sample を作る（Vue（Vite））

**ねらい**　ブラウザーで動く画面。Vue の単一ファイルコンポーネントで作る。

**対象ファイル**　`package.json`

ブラウザーで動く画面。Vue の単一ファイルコンポーネントで作る。

■ このプロジェクトの設定
・name: vue-task-sample
・type: module　（import / export で書く。ES モジュール）
・ビルドツール: vite

■ 使えるコマンド
・npm run dev　→　vite
・npm run build　→　vite build
・npm run preview　→　vite preview
・npm run test　→　vitest run

**ターミナル / エディターでの操作**

1. ターミナルで次を実行する: npm create vite@latest vue-task-sample -- --template vue
2. 「Ok to proceed? (y)」と聞かれたら y を入力して Enter。
3. 作られた vue-task-sample フォルダーへ移動する: cd vue-task-sample
4. npm install と入力して Enter。package.json に書かれたパッケージが node_modules に入る（数十秒かかる）。
5. npm run dev と入力して Enter。http://localhost:5173/ が出たらブラウザーで開き、雛形の画面が出ることを確認する。
6. 確認できたらターミナルで Ctrl+C を押して、いったん開発サーバーを止める。
7. Visual Studio Code で、この後の手順に合わせて src の中身を作り替えていく。

**確認**

- [ ] package.json ができている。
- [ ] npm run dev で雛形の画面がブラウザーに出る。

**つまずきやすい点**

- npm create vite の途中でテンプレートを選び間違えると、後で構成が合わなくなる。作り直すのが早い。


### 手順 9　vue-task-sample にパッケージを入れる（6 件）

**ねらい**　他の人が作った部品を取り込む。これが無いと import で読み込めない。

**対象ファイル**　`package.json`

■ アプリの動作に必要なもの（dependencies）
・pinia　^2.2.0
　　Vue の画面どうしで共有する状態（データ）を置く場所。
・vue　^3.5.0
　　画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。
・vue-router　^4.4.0
　　Vue で URL に応じて表示を切り替える（画面遷移）。

■ 開発のときだけ使うもの（devDependencies）
・@vitejs/plugin-vue　^5.1.0
　　Vite で .vue ファイルを扱えるようにするプラグイン。（開発時だけ使う）
・vite　^5.4.0
　　開発サーバーとビルドの道具。保存するとブラウザーへ即反映される。（開発時だけ使う）
・vitest　^2.1.0
　　Vite と同じ設定のまま動く単体テストの実行ツール。（開発時だけ使う）

devDependencies は、配るときの中身には含まれません（ビルドや開発サーバーのための道具）。

**ターミナル / エディターでの操作**

1. ターミナルで次を実行する: npm install pinia vue vue-router
2. 終わると package.json の "dependencies" に追加され、node_modules の中に本体が入る。
3. package-lock.json も自動で更新される（実際に入れた版の記録。手では書き換えない）。
4. ターミナルで次を実行する: npm install --save-dev @vitejs/plugin-vue vite vitest
5. 終わると package.json の "devDependencies" に追加され、node_modules の中に本体が入る。
6. package-lock.json も自動で更新される（実際に入れた版の記録。手では書き換えない）。

**確認**

- [ ] package.json の dependencies / devDependencies が上の表と同じになっている。
- [ ] node_modules フォルダーができている（中身は見なくてよい）。

**つまずきやすい点**

- node_modules はソース管理に入れない。数万ファイルになるうえ、npm install で復元できる。
- バージョンの ^ は「その範囲で新しいもの」の意味。まったく同じ版を入れたいときは package-lock.json ごと配る。


### 手順 10　package.json の中身を確認する

**ねらい**　npm が書き換えるファイル。何が書いてあるかを読めるようにする。

**対象ファイル**　`package.json`

package.json は「このプロジェクトの名札と取扱説明書」です。
npm install や npm uninstall を実行すると、dependencies の部分が自動で書き換わります。
scripts の部分は手で書きます（よく使うコマンドに短い名前を付けておく場所）。

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで package.json を開く。
2. name（プロジェクト名）と version を確認する。
3. "type": "module" があることを確認する。import / export（ES モジュール）で書く設定。
4. "scripts" の "dev": "vite" … npm run dev で実行できる。
5. "scripts" の "build": "vite build" … npm run build で実行できる。
6. "scripts" の "preview": "vite preview" … npm run preview で実行できる。
7. "scripts" の "test": "vitest run" … npm run test で実行できる（npm test でも可）。

**入力するコード**

```json
{
  "name": "vue-task-sample",
  "version": "1.0.0",
  "description": "作業メモを登録・完了できる小さな Vue アプリ（手順書ジェネレーターの動作確認用）",
  "private": true,
  "type": "module",
  "scripts": {
    "dev": "vite",
    "build": "vite build",
    "preview": "vite preview",
    "test": "vitest run"
  },
  "dependencies": {
    "pinia": "^2.2.0",
    "vue": "^3.5.0",
    "vue-router": "^4.4.0"
  },
  "devDependencies": {
    "@vitejs/plugin-vue": "^5.1.0",
    "vite": "^5.4.0",
    "vitest": "^2.1.0"
  }
}
```

**コードの解説**

■ このファイルの役割
npm のプロジェクト定義です。名前・依存パッケージ・実行コマンドを書きます。

■ 主な項目
・name　… vue-task-sample
・type　… module（import / export で書く。Node.js では拡張子まで書く必要がある）

■ scripts（npm run で呼ぶコマンド）
・dev　… vite
　　開発サーバーを起動する（保存すると自動で反映される）。
・build　… vite build
　　本番用のファイルを dist に作る。
・preview　… vite preview
　　開発サーバーを起動する（保存すると自動で反映される）。
・test　… vitest run
　　npm test だけで実行できる。

■ 依存パッケージ
・pinia ^2.2.0（実行に必要）
　　Vue の画面どうしで共有する状態（データ）を置く場所。
・vue ^3.5.0（実行に必要）
　　画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。
・vue-router ^4.4.0（実行に必要）
　　Vue で URL に応じて表示を切り替える（画面遷移）。
・@vitejs/plugin-vue ^5.1.0（開発用）
　　Vite で .vue ファイルを扱えるようにするプラグイン。（開発時だけ使う）
・vite ^5.4.0（開発用）
　　開発サーバーとビルドの道具。保存するとブラウザーへ即反映される。（開発時だけ使う）
・vitest ^2.1.0（開発用）
　　Vite と同じ設定のまま動く単体テストの実行ツール。（開発時だけ使う）

**確認**

- [ ] JSON なので、末尾のカンマや コメント は書けない（書くと npm がエラーになる）。


### 手順 11　vite.config.js を作る（ビルドの設定）

**ねらい**　開発サーバーとビルドの動きを決める。

**対象ファイル**　`vite.config.js`

Vite（開発サーバーとビルドの道具）の設定ファイルです。
・plugins … JSX や .vue を扱えるようにするプラグインを並べる。
・server.proxy … 開発中に /api への通信をサーバー側のポートへ転送する（CORS を避けられる）。
・build … 出力先（既定は dist）やチャンクの分け方。

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで、いちばん上のフォルダー名の右にある [新しいファイル] のアイコンを押す。
2. ファイル名に vite.config.js と入力して Enter。
3. .js はそのままブラウザーや Node.js が読める JavaScript のファイル。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```javascript
import { defineConfig } from 'vite';
import vue from '@vitejs/plugin-vue';

/**
 * 開発サーバーとビルドの設定。
 * plugins に @vitejs/plugin-vue を入れると .vue ファイルを扱えるようになる。
 */
export default defineConfig({
  plugins: [vue()],
  server: {
    port: 5173,
    proxy: {
      // 開発中は /api への通信を、別ポートで動く API サーバーへ転送する（CORS を避ける）
      '/api': {
        target: 'http://localhost:3000',
        changeOrigin: true,
      },
    },
  },
});
```

**コードの解説**

■ このファイルの役割
ビルドと開発サーバーの設定ファイルです。

■ 先頭の import（使う道具の読み込み）
・import { defineConfig } from 'vite'
　　npm で入れたパッケージ。開発サーバーとビルドの道具。保存するとブラウザーへ即反映される。
・import vue from '@vitejs/plugin-vue'
　　npm で入れたパッケージ。Vite で .vue ファイルを扱えるようにするプラグイン。

■ このファイルが公開するもの（export）
　default
　他のファイルからは import { 名前 } または import 既定名 で読み込みます。

■ このファイルに出てくる書き方
・export / import　… ファイルの中身を他のファイルから使えるようにする（ES モジュール）。

**確認**

- [ ] 保存したあと npm run dev を実行し直すと、設定が反映される。


## 第 4 章　フォルダーを作る

### 手順 12　vue-task-sample の中にフォルダーを作る（8 件）

**ねらい**　ファイルを置く場所を先に用意する。import のパスはこのフォルダー構成がそのまま出る。

作るフォルダーと、そこに入るものの役割は次のとおりです。

・src　… 画面の部品・土台／画面（フォーム）／起動処理（3 ファイル）
・src\api　… 処理の流れ（1 ファイル）
・src\components　… 画面の部品・土台（2 ファイル）
・src\composables　… 画面の部品・土台（1 ファイル）
・src\router　… 画面の部品・土台（1 ファイル）
・src\stores　… 画面の部品・土台（1 ファイル）
・src\views　… 画面（フォーム）（3 ファイル）
・tests　… 単体テスト（1 ファイル）

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。
2. フォルダー名に src と入力して Enter。
3. （ターミナル派なら mkdir src でも同じ）
4. Visual Studio Code の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。
5. フォルダー名に tests と入力して Enter。
6. （ターミナル派なら mkdir tests でも同じ）
7. Visual Studio Code の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。
8. フォルダー名に api と入力して Enter。
9. （ターミナル派なら mkdir src/api でも同じ）
10. Visual Studio Code の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。
11. フォルダー名に components と入力して Enter。
12. （ターミナル派なら mkdir src/components でも同じ）
13. Visual Studio Code の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。
14. フォルダー名に composables と入力して Enter。
15. （ターミナル派なら mkdir src/composables でも同じ）
16. Visual Studio Code の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。
17. フォルダー名に router と入力して Enter。
18. （ターミナル派なら mkdir src/router でも同じ）
19. Visual Studio Code の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。
20. フォルダー名に stores と入力して Enter。
21. （ターミナル派なら mkdir src/stores でも同じ）
22. Visual Studio Code の左のエクスプローラーで、作りたい場所を右クリックし [新しいフォルダー] を選ぶ。
23. フォルダー名に views と入力して Enter。
24. （ターミナル派なら mkdir src/views でも同じ）

**確認**

- [ ] エディターの左のツリーが、上の一覧と同じ形になっている。

**つまずきやすい点**

- エクスプローラー（Windows）で作ったフォルダーは、Visual Studio 側に自動では出ないことがある。ソリューション エクスプローラーから作るのが確実。
- フォルダーを作ると、そこに追加するクラスの名前空間に自動でフォルダー名が付く。名前空間を揃えたくない場合は、貼り付け後に namespace 行を直す。


## 第 5 章　API を呼ぶ部分・サーバーの処理を作る

### 手順 13　この章で作るファイル（1 件）

**ねらい**　複数の部品を呼び分けて、業務としての 1 つの処理を組み立てる。

・src\api\client.js
　　クラス ApiError、関数 request


### 手順 14　src\api\client.js を作る

**ねらい**　クラス ApiError、関数 request

**対象ファイル**　`src\api\client.js`

■ なぜ、この順番で作るのか
このファイルは、ほかの自作クラスに依存していません。単独でビルドできるので、最初のほうで作ります。
逆に、このファイルは tasks.js から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\api
ファイル名: client.js
行数: 42 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\api フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に client.js と入力して Enter。
3. .js はそのままブラウザーや Node.js が読める JavaScript のファイル。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```javascript
/**
 * サーバーとのやり取りをまとめた窓口。
 * 画面からは fetch を直接呼ばず、この api だけを使う。
 */

export class ApiError extends Error {
  constructor(message, status) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

async function request(method, path, body) {
  let response;
  try {
    response = await fetch(path, {
      method,
      headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new ApiError('サーバーに接続できませんでした。', 0);
  }

  const text = await response.text();
  const payload = text ? JSON.parse(text) : null;

  if (!response.ok) {
    throw new ApiError(payload?.error ?? `HTTP ${response.status}`, response.status);
  }

  return payload;
}

export const api = {
  get: (path) => request('GET', path),
  post: (path, body) => request('POST', path, body ?? {}),
  put: (path, body) => request('PUT', path, body ?? {}),
  del: (path) => request('DELETE', path),
};
```

**コードの解説**

■ このファイルの役割
処理をまとめたモジュールです。export した関数を、ほかのファイルから import して使います。

■ このファイルが公開するもの（export）
　ApiError、api
　他のファイルからは import { 名前 } または import 既定名 で読み込みます。

■ 定義している中身
・クラス ApiError（6〜12 行）　export
　　Error を継承したクラス。
　　- コンストラクター constructor
・関数 request（14〜34 行）　async
・変数 api（36〜41 行）　export

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・async / await　… 時間のかかる処理を「終わるまで待つ」書き方。await は async を付けた関数の中でだけ使える。
・オプショナルチェーン　… 途中が null / undefined でもエラーにせず undefined を返す（a?.b?.c）。
・null 合体演算子　… 左が null / undefined のときだけ右を使う（a ?? 既定値）。
・export / import　… ファイルの中身を他のファイルから使えるようにする（ES モジュール）。
・JSON.stringify　… オブジェクトを JSON の文字列にする。
・JSON.parse　… JSON の文字列をオブジェクトに戻す。
・fetch　… サーバーへ HTTP 要求を送る。戻り値は Promise。
・try / catch　… 失敗する可能性のある処理を囲み、失敗時の処理を書く。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] 宣言されている型: ApiError。ファイル名と主な型の名前が一致していることを確認する。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


## 第 6 章　画面部品とスタイルを作る

### 手順 15　この章で作るファイル（6 件）

**ねらい**　画面で共通に使う部品・見た目の設定を作る。

・src\components\TaskForm.vue
　　Vue の単一ファイルコンポーネント（script setup / template / style scoped）
・src\components\TaskItem.vue
　　Vue の単一ファイルコンポーネント（script setup / template / style scoped）
・src\composables\useAsync.js
　　カスタムフック useAsync
・src\router\index.js
　　4 件の import をまとめたモジュール
・src\stores\tasks.js
　　関数 load、関数 find、関数 add ほか 1 件
・src\styles.css
　　スタイルシート


### 手順 16　src\components\TaskForm.vue を作る

**ねらい**　Vue の単一ファイルコンポーネント（script setup / template / style scoped）

**対象ファイル**　`src\components\TaskForm.vue`

■ なぜ、この順番で作るのか
このファイルは、ほかの自作クラスに依存していません。単独でビルドできるので、最初のほうで作ります。
逆に、このファイルは TaskListView.vue から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\components
ファイル名: TaskForm.vue
行数: 41 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\components フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に TaskForm.vue と入力して Enter。
3. .vue は「1 つのファイルに template / script / style をまとめて書く」Vue の書き方。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。
    ※ [名前] に拡張子 .vue まで含めて入力する。

**入力するコード**

```vue
<script setup>
/**
 * 作業メモを 1 件追加する入力欄。
 * v-model で入力値を持ち、Enter または [追加] で親へ知らせる。
 */
import { ref } from 'vue';

const emit = defineEmits(['add']);

const title = ref('');

function submit() {
  if (title.value.trim().length === 0) {
    return;
  }

  emit('add', title.value);
  title.value = '';
}
</script>

<template>
  <form class="task-form" @submit.prevent="submit">
    <input v-model="title" type="text" placeholder="やることを入力" />
    <button type="submit" :disabled="title.trim().length === 0">追加</button>
  </form>
</template>

<style scoped>
.task-form {
  display: flex;
  gap: 8px;
  margin-bottom: 12px;
}

.task-form input {
  flex: 1;
  padding: 6px 8px;
}
</style>
```

**コードの解説**

■ このファイルの役割
画面部品（コンポーネント）のファイルです。ほかの画面から呼び出して使い回します。

■ .vue の構成
・<script setup>　… 処理の部分。script setup の中で書いた変数と関数は、そのまま template から使える。
・<template>　… 画面に出す HTML。v-if / v-for などの指示をここに書く。
・<style scoped>　… この部品だけに効くスタイル（scoped）。ほかの画面には影響しない。

■ 先頭の import（使う道具の読み込み）
・import { ref } from 'vue'
　　npm で入れたパッケージ。画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。

■ 定義している中身
・変数 emit（8〜8 行）
・変数 title（10〜10 行）
・関数 submit（12〜19 行）

■ 使っている Vue の API
・ref()　… 1 つの値を持つ箱。.value で読み書きし、変えると画面が更新される。
・defineEmits()　… 親へ知らせるイベントの宣言（script setup の中で使う）。

■ このファイルに出てくる書き方
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 17　src\components\TaskItem.vue を作る

**ねらい**　Vue の単一ファイルコンポーネント（script setup / template / style scoped）

**対象ファイル**　`src\components\TaskItem.vue`

■ なぜ、この順番で作るのか
このファイルは、ほかの自作クラスに依存していません。単独でビルドできるので、最初のほうで作ります。
逆に、このファイルは TaskListView.vue から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\components
ファイル名: TaskItem.vue
行数: 46 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\components フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に TaskItem.vue と入力して Enter。
3. .vue は「1 つのファイルに template / script / style をまとめて書く」Vue の書き方。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。
    ※ [名前] に拡張子 .vue まで含めて入力する。

**入力するコード**

```vue
<script setup>
/**
 * 一覧の 1 行分。
 * 受け取った値（props）は書き換えず、押されたことだけを親へ知らせる（emit）。
 */
import { computed } from 'vue';
import { RouterLink } from 'vue-router';

const props = defineProps({
  task: { type: Object, required: true },
});

const emit = defineEmits(['toggle']);

const label = computed(() => (props.task.done ? '完了' : '未完了'));
</script>

<template>
  <li class="task" :class="{ done: task.done }">
    <input type="checkbox" :checked="task.done" @change="emit('toggle', task.id)" />
    <RouterLink :to="`/tasks/${task.id}`">{{ task.title }}</RouterLink>
    <span class="state">{{ label }}</span>
  </li>
</template>

<style scoped>
.task {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 6px 0;
  border-bottom: 1px solid #e6e8ec;
}

.task.done a {
  color: #8a8f98;
  text-decoration: line-through;
}

.state {
  margin-left: auto;
  font-size: 12px;
  color: #69707a;
}
</style>
```

**コードの解説**

■ このファイルの役割
画面部品（コンポーネント）のファイルです。ほかの画面から呼び出して使い回します。

■ .vue の構成
・<script setup>　… 処理の部分。script setup の中で書いた変数と関数は、そのまま template から使える。
・<template>　… 画面に出す HTML。v-if / v-for などの指示をここに書く。
・<style scoped>　… この部品だけに効くスタイル（scoped）。ほかの画面には影響しない。

■ 先頭の import（使う道具の読み込み）
・import { computed } from 'vue'
　　npm で入れたパッケージ。画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。
・import { RouterLink } from 'vue-router'
　　npm で入れたパッケージ。Vue で URL に応じて表示を切り替える（画面遷移）。

■ 定義している中身
・変数 props（9〜11 行）
・変数 emit（13〜13 行）
・変数 label（15〜15 行）

■ 使っている Vue の API
・computed()　… 他の値から計算して求まる値。元が変わったときだけ計算し直す。
・defineProps()　… 親から受け取る値の宣言（script setup の中で使う）。
・defineEmits()　… 親へ知らせるイベントの宣言（script setup の中で使う）。

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 18　src\composables\useAsync.js を作る

**ねらい**　カスタムフック useAsync

**対象ファイル**　`src\composables\useAsync.js`

■ なぜ、この順番で作るのか
このファイルは、ほかの自作クラスに依存していません。単独でビルドできるので、最初のほうで作ります。
逆に、このファイルは AboutView.vue から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\composables
ファイル名: useAsync.js
行数: 30 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\composables フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に useAsync.js と入力して Enter。
3. .js はそのままブラウザーや Node.js が読める JavaScript のファイル。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```javascript
/**
 * 「読み込み中」「失敗した」を毎回書かなくて済むようにまとめた関数。
 * 複数の画面から使い回すので composables フォルダーに置く。
 */
import { onMounted, ref } from 'vue';

export function useAsync(load, { immediate = true } = {}) {
  const data = ref(null);
  const loading = ref(false);
  const error = ref(null);

  async function run() {
    loading.value = true;
    error.value = null;
    try {
      data.value = await load();
    } catch (e) {
      error.value = e.message ?? String(e);
    } finally {
      loading.value = false;
    }
  }

  if (immediate) {
    onMounted(run);
  }

  return { data, loading, error, run };
}
```

**コードの解説**

■ このファイルの役割
画面から使い回す処理（カスタムフック）をまとめたファイルです。

■ 先頭の import（使う道具の読み込み）
・import { onMounted, ref } from 'vue'
　　npm で入れたパッケージ。画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。

■ このファイルが公開するもの（export）
　useAsync
　他のファイルからは import { 名前 } または import 既定名 で読み込みます。

■ 定義している中身
・カスタムフック useAsync（7〜29 行）　export
　　カスタムフック。複数の部品で使い回す処理をまとめたもの。名前は use で始めます。

■ 使っている React のフック
・useAsync　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。

■ 使っている Vue の API
・ref()　… 1 つの値を持つ箱。.value で読み書きし、変えると画面が更新される。
・onMounted()　… 画面に出た直後に 1 回だけ動く処理。

■ このファイルに出てくる書き方
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・async / await　… 時間のかかる処理を「終わるまで待つ」書き方。await は async を付けた関数の中でだけ使える。
・null 合体演算子　… 左が null / undefined のときだけ右を使う（a ?? 既定値）。
・export / import　… ファイルの中身を他のファイルから使えるようにする（ES モジュール）。
・try / catch　… 失敗する可能性のある処理を囲み、失敗時の処理を書く。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 19　src\router\index.js を作る

**ねらい**　4 件の import をまとめたモジュール

**対象ファイル**　`src\router\index.js`

■ なぜ、この順番で作るのか
まだ作っていない TaskListView.vue、TaskDetailView.vue、AboutView.vue も使うため、ここではビルドが通りません（後の手順で解消します）。
逆に、このファイルは main.js から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\router
ファイル名: index.js
行数: 37 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\router フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に index.js と入力して Enter。
3. .js はそのままブラウザーや Node.js が読める JavaScript のファイル。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```javascript
/**
 * URL と画面の対応を決める。
 * ページ全体を読み込み直さずに、<RouterView /> の中身だけが入れ替わる。
 */
import { createRouter, createWebHistory } from 'vue-router';

import TaskListView from '../views/TaskListView.vue';

const routes = [
  {
    path: '/',
    name: 'tasks',
    component: TaskListView,
    meta: { title: '作業メモ' },
  },
  {
    path: '/tasks/:id',
    name: 'task-detail',
    // 必要になったときだけ読み込む（初回表示を軽くする）
    component: () => import('../views/TaskDetailView.vue'),
    meta: { title: '作業メモの詳細' },
  },
  {
    path: '/about',
    name: 'about',
    component: () => import('../views/AboutView.vue'),
    meta: { title: 'このアプリについて' },
  },
];

const router = createRouter({
  history: createWebHistory(),
  routes,
});

export default router;
```

**コードの解説**

■ このファイルの役割
処理をまとめたモジュールです。export した関数を、ほかのファイルから import して使います。

■ 先頭の import（使う道具の読み込み）
・import { createRouter, createWebHistory } from 'vue-router'
　　npm で入れたパッケージ。Vue で URL に応じて表示を切り替える（画面遷移）。
・import TaskListView from '../views/TaskListView.vue'
　　同じプロジェクトの src\views\TaskListView.vue（画面（ビュー））。
・import '../views/TaskDetailView.vue'
　　同じプロジェクトの src\views\TaskDetailView.vue（画面（ビュー））。
・import '../views/AboutView.vue'
　　同じプロジェクトの src\views\AboutView.vue（画面（ビュー））。

■ このファイルが公開するもの（export）
　default
　他のファイルからは import { 名前 } または import 既定名 で読み込みます。

■ 定義している中身
・変数 routes（9〜15 行）
・変数 router（31〜34 行）

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・export / import　… ファイルの中身を他のファイルから使えるようにする（ES モジュール）。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] この時点でビルドすると、次の型がまだ無いためエラーになる（後の手順で作るので問題ない）: TaskListView、../views/TaskDetailView.vue、../views/AboutView.vue

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 20　src\stores\tasks.js を作る

**ねらい**　関数 load、関数 find、関数 add ほか 1 件

**対象ファイル**　`src\stores\tasks.js`

■ なぜ、この順番で作るのか
このファイルは、すでに作った client.js を使います。
逆に、このファイルは App.vue、TaskDetailView.vue、TaskListView.vue、tasks.test.js から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\stores
ファイル名: tasks.js
行数: 69 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\stores フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に tasks.js と入力して Enter。
3. .js はそのままブラウザーや Node.js が読める JavaScript のファイル。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```javascript
/**
 * 画面をまたいで共有する「作業メモ」の置き場（Pinia のストア）。
 * どの画面からも useTaskStore() で同じ 1 つの入れ物を取り出せる。
 */
import { defineStore } from 'pinia';
import { computed, ref } from 'vue';

import { api } from '../api/client.js';

export const useTaskStore = defineStore('tasks', () => {
  const items = ref([]);
  const loading = ref(false);
  const error = ref(null);

  const remaining = computed(() => items.value.filter((t) => !t.done).length);
  const sorted = computed(() =>
    [...items.value].sort((a, b) => Number(a.done) - Number(b.done) || a.title.localeCompare(b.title)),
  );

  async function load() {
    loading.value = true;
    error.value = null;
    try {
      items.value = await api.get('/api/tasks');
    } catch (e) {
      error.value = e.message;
      // サーバーが無いときでも画面を確認できるように、最初の数件を入れておく
      items.value = [
        { id: 1, title: '見積書を作る', done: false, note: '先方の様式に合わせる' },
        { id: 2, title: '検収書を送る', done: true, note: '' },
      ];
    } finally {
      loading.value = false;
    }
  }

  function find(id) {
    return items.value.find((t) => t.id === Number(id)) ?? null;
  }

  async function add(title) {
    const trimmed = title.trim();
    if (trimmed.length === 0) {
      return;
    }

    const created = { id: Date.now(), title: trimmed, done: false, note: '' };
    items.value = [...items.value, created];

    try {
      await api.post('/api/tasks', created);
    } catch {
      // 送信に失敗しても、画面の一覧はそのまま残す
    }
  }

  async function toggle(id) {
    const task = find(id);
    if (!task) {
      return;
    }

    task.done = !task.done;
    await api.put(`/api/tasks/${id}`, task).catch(() => {});
  }

  return { items, loading, error, remaining, sorted, load, find, add, toggle };
});
```

**コードの解説**

■ このファイルの役割
処理をまとめたモジュールです。export した関数を、ほかのファイルから import して使います。

■ 先頭の import（使う道具の読み込み）
・import { defineStore } from 'pinia'
　　npm で入れたパッケージ。Vue の画面どうしで共有する状態（データ）を置く場所。
・import { computed, ref } from 'vue'
　　npm で入れたパッケージ。画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。
・import { api } from '../api/client.js'
　　同じプロジェクトの src\api\client.js（JavaScript モジュール）。

■ このファイルが公開するもの（export）
　useTaskStore
　他のファイルからは import { 名前 } または import 既定名 で読み込みます。

■ 定義している中身
・変数 useTaskStore（10〜10 行）　export
・変数 items（11〜11 行）
・変数 loading（12〜12 行）
・変数 error（13〜13 行）
・変数 remaining（15〜15 行）
・変数 sorted（16〜18 行）
・関数 load（20〜20 行）　async
・関数 find（37〜37 行）
・関数 add（41〜41 行）　async
・変数 trimmed（42〜42 行）
・変数 created（47〜47 行）
・関数 toggle（57〜57 行）　async
・変数 task（58〜58 行）

■ 使っている Vue の API
・ref()　… 1 つの値を持つ箱。.value で読み書きし、変えると画面が更新される。
・computed()　… 他の値から計算して求まる値。元が変わったときだけ計算し直す。

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・async / await　… 時間のかかる処理を「終わるまで待つ」書き方。await は async を付けた関数の中でだけ使える。
・スプレッド構文　… 配列やオブジェクトを展開する。{ ...obj, a: 1 } で「元の内容＋書き換え」を作れる。
・null 合体演算子　… 左が null / undefined のときだけ右を使う（a ?? 既定値）。
・export / import　… ファイルの中身を他のファイルから使えるようにする（ES モジュール）。
・filter　… 条件に合う要素だけを残す。
・try / catch　… 失敗する可能性のある処理を囲み、失敗時の処理を書く。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 21　src\styles.css を作る

**ねらい**　スタイルシート

**対象ファイル**　`src\styles.css`

■ なぜ、この順番で作るのか
このファイルは、ほかの自作クラスに依存していません。単独でビルドできるので、最初のほうで作ります。
逆に、このファイルは main.js から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src
ファイル名: styles.css
行数: 18 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に styles.css と入力して Enter。
3. .css は見た目（色・余白・並べ方）を決めるファイル。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```css
:root {
  font-family: "Yu Gothic UI", system-ui, sans-serif;
  color: #1f2329;
  background: #ffffff;
}

body {
  margin: 0;
}

a {
  color: #0b5394;
}

button {
  padding: 4px 10px;
}
```

**コードの解説**

■ このファイルの役割
見た目（色・余白・文字の大きさ・並べ方）を決めるファイルです。
JavaScript 側で import './styles.css' のように読み込むと、ページ全体に適用されます。

■ 読むときの要点
・「セレクター { プロパティ: 値; }」の並びでできている。
・.クラス名 は class="…" を付けた要素に効く。React では className="…" と書く。
・同じ要素に複数の指定が当たるときは、後に書いた方・より具体的な方が勝つ。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。


## 第 7 章　画面（ビュー）を作る

### 手順 22　この章で作るファイル（4 件）

**ねらい**　ユーザーが触る画面を作る。ここまで作れば動きが目で見える。

・src\App.vue
　　Vue の単一ファイルコンポーネント（script setup / template / style scoped）
・src\views\AboutView.vue
　　Vue の単一ファイルコンポーネント（script setup / template / style scoped）
・src\views\TaskDetailView.vue
　　Vue の単一ファイルコンポーネント（script setup / template / style scoped）
・src\views\TaskListView.vue
　　Vue の単一ファイルコンポーネント（script setup / template / style scoped）


### 手順 23　src\App.vue を作る

**ねらい**　Vue の単一ファイルコンポーネント（script setup / template / style scoped）

**対象ファイル**　`src\App.vue`

■ なぜ、この順番で作るのか
このファイルは、すでに作った tasks.js を使います。
逆に、このファイルは main.js から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src
ファイル名: App.vue
行数: 64 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に App.vue と入力して Enter。
3. .vue は「1 つのファイルに template / script / style をまとめて書く」Vue の書き方。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。
    ※ [名前] に拡張子 .vue まで含めて入力する。

**入力するコード**

```vue
<script setup>
/**
 * いちばん外側の画面。
 * 上に見出しとメニューを出し、下の <RouterView /> に各画面を差し込む。
 */
import { computed } from 'vue';
import { RouterLink, RouterView, useRoute } from 'vue-router';
import { useTaskStore } from './stores/tasks.js';

const route = useRoute();
const store = useTaskStore();

const remaining = computed(() => store.remaining);
const title = computed(() => route.meta.title ?? '作業メモ');
</script>

<template>
  <div class="app">
    <header class="app-header">
      <h1>{{ title }}</h1>
      <p class="badge" v-if="remaining > 0">未完了 {{ remaining }} 件</p>
      <p class="badge done" v-else>すべて完了</p>
    </header>

    <nav class="app-nav">
      <RouterLink to="/">一覧</RouterLink>
      <RouterLink to="/about">このアプリについて</RouterLink>
    </nav>

    <main class="app-main">
      <RouterView />
    </main>
  </div>
</template>

<style scoped>
.app {
  max-width: 720px;
  margin: 0 auto;
  padding: 16px;
}

.app-header {
  display: flex;
  align-items: baseline;
  gap: 12px;
}

.badge {
  font-size: 13px;
  color: #b02a2a;
}

.badge.done {
  color: #147846;
}

.app-nav {
  display: flex;
  gap: 12px;
  margin: 12px 0;
}
</style>
```

**コードの解説**

■ このファイルの役割
1 つの画面（ページ）を表すファイルです。画面部品を組み合わせて、その画面の見た目と操作を決めます。

■ .vue の構成
・<script setup>　… 処理の部分。script setup の中で書いた変数と関数は、そのまま template から使える。
・<template>　… 画面に出す HTML。v-if / v-for などの指示をここに書く。
・<style scoped>　… この部品だけに効くスタイル（scoped）。ほかの画面には影響しない。

■ 先頭の import（使う道具の読み込み）
・import { computed } from 'vue'
　　npm で入れたパッケージ。画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。
・import { RouterLink, RouterView, useRoute } from 'vue-router'
　　npm で入れたパッケージ。Vue で URL に応じて表示を切り替える（画面遷移）。
・import { useTaskStore } from './stores/tasks.js'
　　同じプロジェクトの src\stores\tasks.js（JavaScript モジュール）。

■ 定義している中身
・変数 route（10〜10 行）
・変数 store（11〜11 行）
・変数 remaining（13〜13 行）
・変数 title（14〜14 行）

■ 使っている React のフック
・useRoute　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。
・useTaskStore　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。

■ 使っている Vue の API
・computed()　… 他の値から計算して求まる値。元が変わったときだけ計算し直す。

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・null 合体演算子　… 左が null / undefined のときだけ右を使う（a ?? 既定値）。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 24　src\views\AboutView.vue を作る

**ねらい**　Vue の単一ファイルコンポーネント（script setup / template / style scoped）

**対象ファイル**　`src\views\AboutView.vue`

■ なぜ、この順番で作るのか
このファイルは、すでに作った useAsync.js を使います。
逆に、このファイルは index.js から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\views
ファイル名: AboutView.vue
行数: 44 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\views フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に AboutView.vue と入力して Enter。
3. .vue は「1 つのファイルに template / script / style をまとめて書く」Vue の書き方。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。
    ※ [名前] に拡張子 .vue まで含めて入力する。

**入力するコード**

```vue
<script setup>
/**
 * このアプリの説明。
 * 画面の中で変わる値が無いので、script は読み込みだけで済む。
 */
import { useAsync } from '../composables/useAsync.js';

const { data, loading } = useAsync(async () => ({
  name: 'vue-task-sample',
  framework: 'Vue 3 + Vite',
}));
</script>

<template>
  <section>
    <!-- data は最初 null なので、入ってから表示する（v-else だけだと null を読んで落ちる） -->
    <p v-if="loading || !data">読み込み中…</p>
    <dl v-else>
      <dt>名前</dt>
      <dd>{{ data.name }}</dd>
      <dt>使っているもの</dt>
      <dd>{{ data.framework }}</dd>
    </dl>

    <Teleport to="body">
      <p class="footer">手順書ジェネレーターの動作確認用サンプル</p>
    </Teleport>
  </section>
</template>

<style scoped>
dt {
  font-weight: bold;
}

.footer {
  position: fixed;
  right: 12px;
  bottom: 8px;
  font-size: 12px;
  color: #8a8f98;
}
</style>
```

**コードの解説**

■ このファイルの役割
1 つの画面（ページ）を表すファイルです。画面部品を組み合わせて、その画面の見た目と操作を決めます。

■ .vue の構成
・<script setup>　… 処理の部分。script setup の中で書いた変数と関数は、そのまま template から使える。
・<template>　… 画面に出す HTML。v-if / v-for などの指示をここに書く。
・<style scoped>　… この部品だけに効くスタイル（scoped）。ほかの画面には影響しない。

■ 先頭の import（使う道具の読み込み）
・import { useAsync } from '../composables/useAsync.js'
　　同じプロジェクトの src\composables\useAsync.js（JavaScript モジュール）。

■ 使っている React のフック
・useAsync　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・async / await　… 時間のかかる処理を「終わるまで待つ」書き方。await は async を付けた関数の中でだけ使える。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 25　src\views\TaskDetailView.vue を作る

**ねらい**　Vue の単一ファイルコンポーネント（script setup / template / style scoped）

**対象ファイル**　`src\views\TaskDetailView.vue`

■ なぜ、この順番で作るのか
このファイルは、すでに作った tasks.js を使います。
逆に、このファイルは index.js から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\views
ファイル名: TaskDetailView.vue
行数: 79 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\views フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に TaskDetailView.vue と入力して Enter。
3. .vue は「1 つのファイルに template / script / style をまとめて書く」Vue の書き方。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。
    ※ [名前] に拡張子 .vue まで含めて入力する。

**入力するコード**

```vue
<script setup>
/**
 * 作業メモ 1 件の詳細画面。
 * URL の /tasks/:id から id を取り出し、ストアから対象を探す。
 */
import { computed, onMounted, watch, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';

import { useTaskStore } from '../stores/tasks.js';

const route = useRoute();
const router = useRouter();
const store = useTaskStore();

onMounted(() => {
  // この URL を直接開いたときは、一覧をまだ読んでいないので取りに行く
  if (store.items.length === 0) {
    store.load();
  }
});

const task = computed(() => store.find(route.params.id));
const note = ref('');

watch(
  task,
  (value) => {
    note.value = value?.note ?? '';
  },
  { immediate: true },
);

function back() {
  router.push('/');
}
</script>

<template>
  <section v-if="task">
    <h2>{{ task.title }}</h2>
    <p>状態: {{ task.done ? '完了' : '未完了' }}</p>

    <label class="note">
      メモ
      <textarea v-model="note" rows="4"></textarea>
    </label>

    <div class="actions">
      <button type="button" @click="store.toggle(task.id)">
        {{ task.done ? '未完了に戻す' : '完了にする' }}
      </button>
      <button type="button" @click="back">一覧へ戻る</button>
    </div>
  </section>

  <section v-else>
    <p>この作業メモは見つかりませんでした。</p>
    <button type="button" @click="back">一覧へ戻る</button>
  </section>
</template>

<style scoped>
.note {
  display: block;
  margin: 12px 0;
}

.note textarea {
  display: block;
  width: 100%;
  margin-top: 4px;
}

.actions {
  display: flex;
  gap: 8px;
}
</style>
```

**コードの解説**

■ このファイルの役割
1 つの画面（ページ）を表すファイルです。画面部品を組み合わせて、その画面の見た目と操作を決めます。

■ .vue の構成
・<script setup>　… 処理の部分。script setup の中で書いた変数と関数は、そのまま template から使える。
・<template>　… 画面に出す HTML。v-if / v-for などの指示をここに書く。
・<style scoped>　… この部品だけに効くスタイル（scoped）。ほかの画面には影響しない。

■ 先頭の import（使う道具の読み込み）
・import { computed, onMounted, watch, ref } from 'vue'
　　npm で入れたパッケージ。画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。
・import { useRoute, useRouter } from 'vue-router'
　　npm で入れたパッケージ。Vue で URL に応じて表示を切り替える（画面遷移）。
・import { useTaskStore } from '../stores/tasks.js'
　　同じプロジェクトの src\stores\tasks.js（JavaScript モジュール）。

■ 定義している中身
・変数 route（11〜11 行）
・変数 router（12〜12 行）
・変数 store（13〜13 行）
・変数 task（22〜22 行）
・変数 note（23〜23 行）
・関数 back（33〜35 行）

■ 使っている React のフック
・useRoute　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。
・useRouter　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。
・useTaskStore　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。

■ 使っている Vue の API
・ref()　… 1 つの値を持つ箱。.value で読み書きし、変えると画面が更新される。
・computed()　… 他の値から計算して求まる値。元が変わったときだけ計算し直す。
・watch()　… 指定した値が変わったときに処理を動かす。
・onMounted()　… 画面に出た直後に 1 回だけ動く処理。

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・オプショナルチェーン　… 途中が null / undefined でもエラーにせず undefined を返す（a?.b?.c）。
・null 合体演算子　… 左が null / undefined のときだけ右を使う（a ?? 既定値）。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 26　src\views\TaskListView.vue を作る

**ねらい**　Vue の単一ファイルコンポーネント（script setup / template / style scoped）

**対象ファイル**　`src\views\TaskListView.vue`

■ なぜ、この順番で作るのか
このファイルは、すでに作った TaskForm.vue、TaskItem.vue、tasks.js を使います。
逆に、このファイルは index.js から使われます。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src\views
ファイル名: TaskListView.vue
行数: 61 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src\views フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に TaskListView.vue と入力して Enter。
3. .vue は「1 つのファイルに template / script / style をまとめて書く」Vue の書き方。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。
    ※ [名前] に拡張子 .vue まで含めて入力する。

**入力するコード**

```vue
<script setup>
/**
 * 作業メモの一覧画面。
 * 表示した直後にストアの load() を呼び、その中身を v-for で並べる。
 */
import { onMounted, ref, computed } from 'vue';

import TaskForm from '../components/TaskForm.vue';
import TaskItem from '../components/TaskItem.vue';
import { useTaskStore } from '../stores/tasks.js';

const store = useTaskStore();
const keyword = ref('');

const shown = computed(() =>
  store.sorted.filter((t) => t.title.includes(keyword.value.trim())),
);

onMounted(() => {
  store.load();
});
</script>

<template>
  <section>
    <TaskForm @add="store.add" />

    <input v-model="keyword" class="search" type="search" placeholder="絞り込み" />

    <p v-if="store.loading">読み込み中…</p>
    <p v-else-if="store.error" class="error">{{ store.error }}（保存していない内容で表示しています）</p>

    <ul v-if="shown.length > 0" class="tasks">
      <TaskItem v-for="task in shown" :key="task.id" :task="task" @toggle="store.toggle" />
    </ul>
    <p v-else class="empty">該当する作業メモはありません。</p>
  </section>
</template>

<style scoped>
.search {
  width: 100%;
  padding: 6px 8px;
  margin-bottom: 8px;
}

.tasks {
  list-style: none;
  padding: 0;
  margin: 0;
}

.error {
  color: #b02a2a;
}

.empty {
  color: #69707a;
}
</style>
```

**コードの解説**

■ このファイルの役割
1 つの画面（ページ）を表すファイルです。画面部品を組み合わせて、その画面の見た目と操作を決めます。

■ .vue の構成
・<script setup>　… 処理の部分。script setup の中で書いた変数と関数は、そのまま template から使える。
・<template>　… 画面に出す HTML。v-if / v-for などの指示をここに書く。
・<style scoped>　… この部品だけに効くスタイル（scoped）。ほかの画面には影響しない。

■ 先頭の import（使う道具の読み込み）
・import { onMounted, ref, computed } from 'vue'
　　npm で入れたパッケージ。画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。
・import TaskForm from '../components/TaskForm.vue'
　　同じプロジェクトの src\components\TaskForm.vue（画面部品（コンポーネント））。
・import TaskItem from '../components/TaskItem.vue'
　　同じプロジェクトの src\components\TaskItem.vue（画面部品（コンポーネント））。
・import { useTaskStore } from '../stores/tasks.js'
　　同じプロジェクトの src\stores\tasks.js（JavaScript モジュール）。

■ 定義している中身
・変数 store（12〜12 行）
・変数 keyword（13〜13 行）
・変数 shown（15〜17 行）

■ 使っている React のフック
・useTaskStore　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。

■ 使っている Vue の API
・ref()　… 1 つの値を持つ箱。.value で読み書きし、変えると画面が更新される。
・computed()　… 他の値から計算して求まる値。元が変わったときだけ計算し直す。
・onMounted()　… 画面に出た直後に 1 回だけ動く処理。

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・filter　… 条件に合う要素だけを残す。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


## 第 8 章　入口（HTML と起動スクリプト）を作る

### 手順 27　この章で作るファイル（2 件）

**ねらい**　アプリの起動処理を書いて、最初に開く画面を決める。

・index.html
　　HTML（ブラウザーの入口）
・src\main.js
　　5 件の import をまとめたモジュール


### 手順 28　index.html を作る

**ねらい**　HTML（ブラウザーの入口）

**対象ファイル**　`index.html`

■ なぜ、この順番で作るのか
このファイルは、ほかの自作クラスに依存していません。単独でビルドできるので、最初のほうで作ります。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: プロジェクトの直下
ファイル名: index.html
行数: 14 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで、いちばん上のフォルダー名の右にある [新しいファイル] のアイコンを押す。
2. ファイル名に index.html と入力して Enter。
3. .html はブラウザーが最初に読むファイル。ここから JavaScript が読み込まれる。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```html
<!doctype html>
<html lang="ja">
  <head>
    <meta charset="UTF-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>作業メモ</title>
  </head>
  <body>
    <!-- ここに Vue が画面を描く。中身は空でよい -->
    <div id="app"></div>
    <script type="module" src="/src/main.js"></script>
  </body>
</html>
```

**コードの解説**

■ このファイルの役割
ブラウザーが最初に読む HTML です。中身はほとんど空で、
<div id="root"></div> のような差し込み先と、JavaScript の読み込みだけを書きます。
画面の中身は JavaScript 側（React / Vue）がここへ描きます。

■ 読むときの要点
・<div id="…"> … JavaScript がこの中へ画面を描く。id を変えたら JavaScript 側も直す。
・<script type="module" src="/src/main.jsx"> … 入口のファイル。type="module" は import が使える印。
・<title> … ブラウザーのタブに出る文字。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- <script> の src を書き換えるときは、入口のファイル名（main.jsx など）と一致させる。
- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


### 手順 29　src\main.js を作る

**ねらい**　5 件の import をまとめたモジュール

**対象ファイル**　`src\main.js`

■ なぜ、この順番で作るのか
このファイルは、すでに作った App.vue、index.js、styles.css を使います。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: src
ファイル名: main.js
行数: 19 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで src フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に main.js と入力して Enter。
3. .js はそのままブラウザーや Node.js が読める JavaScript のファイル。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```javascript
/**
 * アプリの入口。
 * Vue の本体を作り、状態の置き場（Pinia）と画面遷移（Vue Router）を組み込んでから
 * index.html の <div id="app"> の中へ描く。
 */
import { createApp } from 'vue';
import { createPinia } from 'pinia';

import App from './App.vue';
import router from './router/index.js';
import './styles.css';

const app = createApp(App);

app.use(createPinia());
app.use(router);

app.mount('#app');
```

**コードの解説**

■ このファイルの役割
アプリの入口です。ここから実行が始まります。

■ 先頭の import（使う道具の読み込み）
・import { createApp } from 'vue'
　　npm で入れたパッケージ。画面を部品（単一ファイルコンポーネント）に分けて組み立てるためのライブラリ。
・import { createPinia } from 'pinia'
　　npm で入れたパッケージ。Vue の画面どうしで共有する状態（データ）を置く場所。
・import App from './App.vue'
　　同じプロジェクトの src\App.vue（画面（ビュー））。
・import router from './router/index.js'
　　同じプロジェクトの src\router\index.js（JavaScript モジュール）。
・import './styles.css'
　　同じプロジェクトの src\styles.css（スタイルシート）。

■ 定義している中身
・変数 app（13〜13 行）

■ このファイルに出てくる書き方
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


## 第 9 章　単体テストを書く

### 手順 30　この章で作るファイル（1 件）

**ねらい**　作った処理が期待どおり動くことを、自動で確認できるようにする。

・tests\tasks.test.js
　　3 件の import をまとめたモジュール


### 手順 31　tests\tasks.test.js を作る

**ねらい**　3 件の import をまとめたモジュール

**対象ファイル**　`tests\tasks.test.js`

■ なぜ、この順番で作るのか
このファイルは、すでに作った tasks.js を使います。

■ 追加のしかた
エディターで新しいファイルを作り、下のコードを貼り付けます（テンプレートはありません）。
置き場所: tests
ファイル名: tasks.test.js
行数: 42 行

**ターミナル / エディターでの操作**

1. Visual Studio Code の左のエクスプローラーで tests フォルダーを右クリックし、[新しいファイル] を選ぶ。
2. ファイル名に tasks.test.js と入力して Enter。
3. .js はそのままブラウザーや Node.js が読める JavaScript のファイル。
4. 下のコードをそのまま貼り付けて、Ctrl+S で保存する。

**入力するコード**

```javascript
/**
 * ストアの動きを確かめるテスト。
 * 画面を出さずに、値の出入りだけを見る。
 */
import { describe, expect, it, beforeEach } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';

import { useTaskStore } from '../src/stores/tasks.js';

describe('作業メモのストア', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
  });

  it('追加すると未完了の件数が増える', async () => {
    const store = useTaskStore();
    expect(store.remaining).toBe(0);

    await store.add('見積書を作る');

    expect(store.items).toHaveLength(1);
    expect(store.remaining).toBe(1);
  });

  it('空白だけの入力は追加しない', async () => {
    const store = useTaskStore();
    await store.add('   ');
    expect(store.items).toHaveLength(0);
  });

  it('完了にすると未完了の件数が減る', async () => {
    const store = useTaskStore();
    await store.add('検収書を送る');
    const id = store.items[0].id;

    await store.toggle(id);

    expect(store.find(id).done).toBe(true);
    expect(store.remaining).toBe(0);
  });
});
```

**コードの解説**

■ このファイルの役割
テストのファイルです。期待する結果を書いておき、変更で壊れていないかを確認します。

■ 先頭の import（使う道具の読み込み）
・import { describe, expect, it, beforeEach } from 'vitest'
　　npm で入れたパッケージ。Vite と同じ設定のまま動く単体テストの実行ツール。
・import { createPinia, setActivePinia } from 'pinia'
　　npm で入れたパッケージ。Vue の画面どうしで共有する状態（データ）を置く場所。
・import { useTaskStore } from '../src/stores/tasks.js'
　　同じプロジェクトの src\stores\tasks.js（JavaScript モジュール）。

■ 定義している中身
・変数 store（16〜16 行）
・変数 store（26〜26 行）
・変数 store（32〜32 行）
・変数 id（34〜34 行）

■ 使っている React のフック
・useTaskStore　… このアプリで作った自前のフック（use で始まる関数）。中身は定義元のファイルにある。

■ このファイルに出てくる書き方
・アロー関数　… function と書かずに関数を作る短い書き方。(a) => a + 1 のように書く。
・const　… 後から入れ替えない変数。まず const で書き、入れ替えが要るときだけ let にする。
・async / await　… 時間のかかる処理を「終わるまで待つ」書き方。await は async を付けた関数の中でだけ使える。

**確認**

- [ ] Ctrl+S で保存する。開発サーバーが動いていれば、保存と同時にブラウザーが更新される。
- [ ] ここまでのファイルだけで、npm run dev がエラーなく動く（画面はまだ途中でよい）。

**つまずきやすい点**

- 日本語のコメントが含まれる。保存時の文字コードは UTF-8 にする（VS Code は既定で UTF-8。右下の表示で確認できる）。


## 第 10 章　ビルドで自動生成されるファイル（作らなくてよいもの）

### 手順 32　何が自動で作られるのかを知る　〔このファイルは自動生成／手で作らない〕

**ねらい**　「自分で書くファイル」と「勝手に増えるファイル」を区別できるようにする。

ビルドすると、次のファイル・フォルダーが自動で作られます。いずれも手で作る必要はなく、消しても次のビルドで作り直されます。

● node_modules フォルダー（npm install が作る）
　・package.json に書いた依存パッケージの実体。数万ファイルになることもある。
　・ソース管理には入れない（.gitignore に書く）。消しても npm install で元に戻る。

● package-lock.json（npm install が作る）
　・実際に入れた版の記録。手で書き換えない。
　・これはソース管理に入れる。別の端末でも同じ版を再現するため。

● dist フォルダー（npm run build が作る）
　・配布用にまとめた HTML / JavaScript / CSS。ファイル名にハッシュが付く。
　・ビルドのたびに作り直されるので、手で編集しない。ソース管理にも入れない。

● node_modules/.vite（Vite のキャッシュ）
　・変換結果の使い回し。動きがおかしいときは、このフォルダーを消すと直ることがある。

**確認**

- [ ] npm install の後に node_modules、npm run build の後に dist ができている。

**つまずきやすい点**

- node_modules と dist はソース管理に入れない（.gitignore に書く）。package-lock.json は入れる。
- 動きが怪しいときは node_modules を消して npm install からやり直すと直ることがある。


### 手順 33　読み込んだソースに含まれていた自動生成ファイル（1 件）　〔このファイルは自動生成／手で作らない〕

**ねらい**　元のソースツリーに入っていた生成物。作成手順は不要。

・package-lock.json
　　npm install が作る「実際に入れた版の記録」。手で書かず、npm のコマンドで更新する。ソース管理には入れる。


## 第 11 章　ビルドする（npm run build）

### 手順 34　本番用のファイルを作る

**ねらい**　書いた複数のファイルを、ブラウザーが読める形に 1 つへまとめる。

開発中（npm run dev）は、保存するたびに必要な分だけ変換してブラウザーへ渡しています。
配るときは、まとめて変換したファイルを作ります。これがビルドです。

・出力先は dist フォルダー（既定）。
・ファイル名に英数字の並び（ハッシュ）が付くのは、古いキャッシュを読ませないため。
・dist の中身は毎回作り直されるので、手で編集しない。

**ターミナル / エディターでの操作**

1. ターミナルで npm run build と入力して Enter。
2. dist フォルダーに、本番用にまとめられたファイルが作られる。
3. 「built in ○○ms」のように表示されれば成功。赤いエラーが出たら、ファイル名と行番号が出ているので、そこを直してもう一度実行する。
4. dist の中身は毎回作り直されるので、手で編集しない。

**確認**

- [ ] dist フォルダーに index.html と assets フォルダーができている。

**つまずきやすい点**

- 開発中は動いていたのにビルドで落ちる場合、import のパスの大文字小文字が違っていることが多い（Windows は区別しないが、配布先のサーバーは区別する）。
- Cannot find module './xxx.js'　… 原因: import のパスが違う／拡張子が抜けている　対処: 相対パスを確認する。ES モジュール（"type": "module"）では、自分で書いたファイルの拡張子（.js）まで書く必要がある。
- Cannot find package 'react'　… 原因: npm install をしていない　対処: そのフォルダーで npm install を実行する。node_modules が無い状態ではどのパッケージも読めない。
- Error [ERR_REQUIRE_ESM]　… 原因: ESM のパッケージを require で読んでいる　対処: package.json に "type": "module" を足して import で書くか、動的 import を使う。
- SyntaxError: Unexpected token '<'　… 原因: JSX を扱えない設定のまま .js に JSX を書いた　対処: ファイル名を .jsx にするか、Vite の React プラグインが入っているかを確認する。
- EADDRINUSE: address already in use　… 原因: 同じポートで別のサーバーが動いている　対処: 前に起動したターミナルで Ctrl+C を押して止める。止まらないときはポート番号を変える。
- CORS policy でブロックされた　… 原因: 画面（5173 番）と API（3000 番など）でポートが違う　対処: サーバー側で cors を有効にするか、Vite の proxy 設定で同じポートから配るようにする。
- npm ERR! code ENOENT　… 原因: package.json の無いフォルダーで npm コマンドを実行した　対処: cd で正しいフォルダーへ移動してから実行する。ターミナルの現在位置を確認する。


## 第 12 章　実行して動きを確かめる

### 手順 35　開発サーバーを起動する

**ねらい**　ブラウザーで画面を開いて、作ったものを動かす。

開発サーバーを起動すると、ブラウザーから画面を開けるようになります。

**ターミナル / エディターでの操作**

1. ターミナルで npm run dev と入力して Enter。
2. 「Local: http://localhost:5173/」のような行が出る。Ctrl を押しながらそのリンクを押すとブラウザーで開く。
3. ソースを保存すると、ブラウザーが自動で更新される（ホットリロード）。
4. 止めるときは、そのターミナルで Ctrl+C を押す。

**確認**

- [ ] ブラウザーに画面が出る。


### 手順 36　うまく動かないときの調べ方

**ねらい**　どこで止まっているかを自分で切り分けられるようにする。

調べる順番を決めておくと早く直せます。

1. ターミナル　… 起動時のエラー（構文の誤り、モジュールが無い）はここに出る。
2. ブラウザーの [コンソール]　… 実行時のエラー（undefined を読んだなど）はここ。
3. ブラウザーの [ネットワーク]　… 通信が失敗しているか、何が返ってきたか。
4. サーバー側のターミナル　… API がエラーを返した理由。

**ターミナル / エディターでの操作**

1. ブラウザーで F12 を押して開発者ツールを開く。
2. [コンソール] タブに赤いエラーが出ていないことを確認する。
3. [要素] タブで、画面に出ている文字が HTML のどこに対応するかを確認できる。

**つまずきやすい点**

- 画面が真っ白　… 原因: JavaScript の実行時エラー　対処: ブラウザーで F12 を押し、[コンソール] の赤い文字を読む。ファイル名と行番号が出る。
- 変更が反映されない　… 原因: ブラウザーのキャッシュ　対処: Ctrl+F5 で再読み込みする。開発サーバーが動いているかも確認する。


## 第 13 章　テストを動かす

### 手順 37　テストを実行する

**ねらい**　書いたテストがすべて通ることを確認する。

テストのファイルは 1 件あります。
・tests\tasks.test.js

**ターミナル / エディターでの操作**

1. ターミナルで npm test と入力して Enter（中身は vitest run が動く）。
2. すべて pass と出れば成功。fail が出たら、その下に「期待した値」と「実際の値」が出ている。
3. テストだけを直すのではなく、まず本体のどこが違うかを確認する。

**確認**

- [ ] fail が 0 件である。

**つまずきやすい点**

- テストが 1 件も見つからない場合は、ファイル名の付け方（*.test.js）と、実行するフォルダーを確認する。


## 第 14 章　用語集

### 手順 38　このソースで使っている JavaScript のキーワード・API（36 語）

**ねらい**　コードに出てくる語の一覧。分からない語は公式の説明ページで確かめられる。

分類は MDN・Node.js・React・Vue の公式ドキュメントに従っています。
予約語は識別子に使えません。文脈キーワードは決まった場所でだけ特別な意味になり、それ以外の場所では変数名などに使えます。

■ JavaScript の予約語（24 語）
・await（モジュール／async 関数の中でのみ予約）　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Operators/await
・catch　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/try...catch
・class　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/class
・const　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/const
・default　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/switch
・else　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/if...else
・export　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/export
・extends　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Classes/extends
・false　
・finally　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/try...catch
・for　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/for
・function　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/function
・if　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/if...else
・import　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/import
・in　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Operators/in
・let（strict モードでのみ予約 / also reserved in const, let, and class declarations）　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/let
・new　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/new
・null　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/null
・return　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/return
・super　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Operators/super
・this　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/this
・throw　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/throw
・true　
・try　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/try...catch

■ JavaScript の文脈キーワード（3 語）
・async（文脈によって意味を持つ語）　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Statements/async_function
・from（文脈によって意味を持つ語）　
・get（文脈によって意味を持つ語）　https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Functions/get

■ Vue の API（4 語）
・computed()（Takes a getter function and returns a readonly reactive ref object for the returned value from the getter. It can also take an object with get and set functions to create a writable ref object.）　https://ja.vuejs.org/api/reactivity-core.html#computed
・onMounted()（Registers a callback to be called after the component has been mounted.）　https://ja.vuejs.org/api/composition-api-lifecycle.html#onmounted
・ref()（Takes an inner value and returns a reactive and mutable ref object, which has a single property .value that points to the inner value.）　https://ja.vuejs.org/api/reactivity-core.html#ref
・watch()（Watches one or more reactive data sources and invokes a callback function when the sources change.）　https://ja.vuejs.org/api/reactivity-core.html#watch

■ Vue のディレクティブ（5 語）
・v-else（Denote the "else block" for v-if or a v-if / v-else-if chain.）　https://ja.vuejs.org/api/built-in-directives.html#v-else
・v-else-if（Denote the "else if block" for v-if. Can be chained.）　https://ja.vuejs.org/api/built-in-directives.html#v-else-if
・v-for（Render the element or template block multiple times based on the source data.）　https://ja.vuejs.org/api/built-in-directives.html#v-for
・v-if（Conditionally render an element or a template fragment based on the truthy-ness of the expression value.）　https://ja.vuejs.org/api/built-in-directives.html#v-if
・v-model（Create a two-way binding on a form input element or a component.）　https://ja.vuejs.org/api/built-in-directives.html#v-model

**確認**

- [ ] 知らない語があれば、URL を開いて公式の説明を読む。


### 手順 39　言語文法（14 語）

**ねらい**　このソースに出てくる言葉の意味。分からない語が出たらここへ戻る。

● ES モジュール（いーえすもじゅーる）
　import / export でファイル同士をつなぐ、JavaScript の標準のモジュール方式。package.json に "type": "module" と書くと有効になる。

● null 合体演算子（ぬるがったいえんざんし）
　a ?? b と書くと「a が null なら b を使う」という意味になる。??= は「null のときだけ代入」。

● null 条件演算子（ぬるじょうけんえんざんし）
　a?.B と書くと「a が null でなければ B を取る、null ならそのまま null」という意味になる。

● null 許容参照型（ぬるきょようさんしょうがた）
　string? のように ? を付けると「null が入るかもしれない」という意味になる。付けない型に null を入れるとコンパイラが警告する。

● アロー関数（あろーかんすう）
　(a) => a + 1 のように書く短い関数。function と違って this を自分で持たないので、コールバックに向く。

● クラス（くらす）
　データ（フィールド・プロパティ）と処理（メソッド）をひとまとめにした設計図。class で宣言し、new で実体（インスタンス）を作る。

● コンストラクター（こんすとらくたー）
　クラス名と同じ名前のメソッド。new したときに 1 回だけ呼ばれ、必要な値を受け取って初期状態を作る。

● スプレッド構文（すぷれっどこうぶん）
　{ ...obj, a: 1 } や [...list, x] のように、中身を展開して新しい値を作る書き方。元の値は変えない。

● メソッド（めそっど）
　処理のまとまり。戻り値の型 メソッド名(引数) の形で宣言し、呼び出すと中の処理が動く。

● ラムダ式（らむだしき）
　x => x.Name のような short な関数の書き方。=> の左が引数、右が処理。LINQ やイベント登録でよく使う。

● 例外処理（れいがいしょり）
　try / catch / finally。異常が起きたときに catch で受け止め、finally で必ず後片付けをする。

● 分割代入（ぶんかつだいにゅう）
　const { a, b } = obj のように、まとめて取り出す書き方。React の props でよく使う。

● 非同期処理（ひどうきしょり）
　async / await を使って「待っている間に画面を固まらせない」書き方。await を書く場所で処理を中断・再開できる。

● 非同期処理（async / await）（ひどうきしょり）
　時間のかかる処理（通信・ファイル）を待つ書き方。async を付けた関数の中でだけ await が使える。await を忘れると、結果が入る前に次へ進んでしまう。


### 手順 40　.NET（2 語）

**ねらい**　このソースに出てくる言葉の意味。分からない語が出たらここへ戻る。

● Task（たすく）
　「あとで終わる処理」を表す型。Task<T> は結果が T 型になる。await すると終わるまで待つ。

● Windows フォーム（うぃんどうずふぉーむ）
　画面（ウィンドウ）を作るための昔からある仕組み。Form クラスを継承して 1 画面を表す。


### 手順 41　設計（1 語）

**ねらい**　このソースに出てくる言葉の意味。分からない語が出たらここへ戻る。

● 依存関係の注入（いぞんかんけいのちゅうにゅう）
　必要な相手をコンストラクターで受け取る作り方。テスト時に差し替えられるようになる。


### 手順 42　JS操作（1 語）

**ねらい**　このソースに出てくる言葉の意味。分からない語が出たらここへ戻る。

● 開発サーバー（かいはつさーばー）
　npm run dev で起動する、開発中だけ使うサーバー。ソースを保存するとブラウザーへ即反映する（ホットリロード）。


### 手順 43　React/Vue（3 語）

**ねらい**　このソースに出てくる言葉の意味。分からない語が出たらここへ戻る。

● props（ぷろっぷす）
　親の部品から子の部品へ渡す値。子の側では書き換えない（書き換えたいときは親に知らせる）。

● フック（ふっく）
　use で始まる React の関数。部品の中の決まった場所（先頭）でだけ呼べる。自分で作るものはカスタムフックと呼ぶ。

● ルーティング（るーてぃんぐ）
　URL に応じて表示する画面を切り替える仕組み。ページ全体を読み込み直さずに切り替わる。


### 手順 44　ブラウザー（2 語）

**ねらい**　このソースに出てくる言葉の意味。分からない語が出たらここへ戻る。

● fetch（ふぇっち）
　ブラウザーからサーバーへ要求を送る関数。戻り値は Promise なので await で受ける。

● 開発者ツール（かいはつしゃつーる）
　ブラウザーで F12 を押すと出る調査用の画面。[コンソール] でエラー、[ネットワーク] で通信、[要素] で HTML を確認できる。


---

## 付録　用語一覧（五十音・アルファベット順）

| 用語 | 分類 | 説明 |
| --- | --- | --- |
| ES モジュール | 言語文法 | import / export でファイル同士をつなぐ、JavaScript の標準のモジュール方式。package.json に "type": "module" と書くと有効になる。 |
| Task | .NET | 「あとで終わる処理」を表す型。Task<T> は結果が T 型になる。await すると終わるまで待つ。 |
| Windows フォーム | .NET | 画面（ウィンドウ）を作るための昔からある仕組み。Form クラスを継承して 1 画面を表す。 |
| fetch | ブラウザー | ブラウザーからサーバーへ要求を送る関数。戻り値は Promise なので await で受ける。 |
| null 合体演算子 | 言語文法 | a ?? b と書くと「a が null なら b を使う」という意味になる。??= は「null のときだけ代入」。 |
| null 条件演算子 | 言語文法 | a?.B と書くと「a が null でなければ B を取る、null ならそのまま null」という意味になる。 |
| null 許容参照型 | 言語文法 | string? のように ? を付けると「null が入るかもしれない」という意味になる。付けない型に null を入れるとコンパイラが警告する。 |
| props | React/Vue | 親の部品から子の部品へ渡す値。子の側では書き換えない（書き換えたいときは親に知らせる）。 |
| アロー関数 | 言語文法 | (a) => a + 1 のように書く短い関数。function と違って this を自分で持たないので、コールバックに向く。 |
| クラス | 言語文法 | データ（フィールド・プロパティ）と処理（メソッド）をひとまとめにした設計図。class で宣言し、new で実体（インスタンス）を作る。 |
| コンストラクター | 言語文法 | クラス名と同じ名前のメソッド。new したときに 1 回だけ呼ばれ、必要な値を受け取って初期状態を作る。 |
| スプレッド構文 | 言語文法 | { ...obj, a: 1 } や [...list, x] のように、中身を展開して新しい値を作る書き方。元の値は変えない。 |
| フック | React/Vue | use で始まる React の関数。部品の中の決まった場所（先頭）でだけ呼べる。自分で作るものはカスタムフックと呼ぶ。 |
| メソッド | 言語文法 | 処理のまとまり。戻り値の型 メソッド名(引数) の形で宣言し、呼び出すと中の処理が動く。 |
| ラムダ式 | 言語文法 | x => x.Name のような short な関数の書き方。=> の左が引数、右が処理。LINQ やイベント登録でよく使う。 |
| ルーティング | React/Vue | URL に応じて表示する画面を切り替える仕組み。ページ全体を読み込み直さずに切り替わる。 |
| 例外処理 | 言語文法 | try / catch / finally。異常が起きたときに catch で受け止め、finally で必ず後片付けをする。 |
| 依存関係の注入 | 設計 | 必要な相手をコンストラクターで受け取る作り方。テスト時に差し替えられるようになる。 |
| 分割代入 | 言語文法 | const { a, b } = obj のように、まとめて取り出す書き方。React の props でよく使う。 |
| 開発サーバー | JS操作 | npm run dev で起動する、開発中だけ使うサーバー。ソースを保存するとブラウザーへ即反映する（ホットリロード）。 |
| 開発者ツール | ブラウザー | ブラウザーで F12 を押すと出る調査用の画面。[コンソール] でエラー、[ネットワーク] で通信、[要素] で HTML を確認できる。 |
| 非同期処理 | 言語文法 | async / await を使って「待っている間に画面を固まらせない」書き方。await を書く場所で処理を中断・再開できる。 |
| 非同期処理（async / await） | 言語文法 | 時間のかかる処理（通信・ファイル）を待つ書き方。async を付けた関数の中でだけ await が使える。await を忘れると、結果が入る前に次へ進んでしまう。 |

