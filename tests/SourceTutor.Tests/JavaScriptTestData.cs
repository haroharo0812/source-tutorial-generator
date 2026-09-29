namespace SourceTutor.Tests;

/// <summary>JavaScript / TypeScript / Vue のテスト用ソース。</summary>
public static class JavaScriptTestData
{
    /// <summary>React の画面部品（JSX・フック・分割代入・テンプレートリテラル）。</summary>
    public const string ReactComponent = """
        import { useState, useEffect } from 'react';
        import { useNavigate } from 'react-router-dom';
        import { api } from '../api/client.js';
        import './styles.css';

        const PAGE_SIZE = 20;

        /**
         * 伝票の一覧を出す画面部品。
         */
        export default function SlipList({
          companyCode,
          onSelect,
        }) {
          const [rows, setRows] = useState([]);
          const navigate = useNavigate();

          useEffect(() => {
            api.get(`/api/slips?company=${companyCode}&size=${PAGE_SIZE}`)
              .then((r) => setRows(r.items));
          }, [companyCode]);

          return (
            <div className="list">
              {rows.map((row) => (
                <button key={row.id} onClick={() => onSelect(row)}>{row.title}</button>
              ))}
            </div>
          );
        }

        export const formatTitle = (row) => `${row.code} ${row.title}`;

        const total = rows.reduce((sum, r) => sum + r.amount, 0);
        """;

    /// <summary>Node.js のサーバー（CommonJS ではなく ESM、ルート定義あり）。</summary>
    public const string ServerRoutes = """
        import { Router } from 'express';
        import { query } from '../db/database.js';
        import { handler } from '../lib/http.js';

        export const router = Router();

        router.get('/api/slips', handler(async (req, res) => {
          const rows = await query('SELECT * FROM t_slip');
          res.json({ items: rows });
        }));

        router.post('/api/slips', handler(async (req, res) => {
          res.status(201).json({ ok: true });
        }));

        class BusinessError extends Error {
          constructor(message, code) {
            super(message);
            this.code = code;
          }

          describe() {
            return `${this.code}: ${this.message}`;
          }
        }

        export { BusinessError };
        """;

    /// <summary>CommonJS の書き方。</summary>
    public const string CommonJsModule = """
        const fs = require('node:fs');
        const { join } = require('path');

        function readConfig(folder) {
          return JSON.parse(fs.readFileSync(join(folder, 'config.json'), 'utf-8'));
        }

        module.exports = { readConfig };
        """;

    /// <summary>Vue の単一ファイルコンポーネント。</summary>
    public const string VueComponent = """
        <template>
          <div class="counter">
            <p v-if="count > 0">{{ count }} 件</p>
            <button @click="add">追加</button>
          </div>
        </template>

        <script setup>
        import { ref, computed } from 'vue';

        const count = ref(0);
        const doubled = computed(() => count.value * 2);

        function add() {
          count.value += 1;
        }
        </script>

        <style scoped>
        .counter { padding: 8px; }
        </style>
        """;

    public const string PackageJsonWeb = """
        {
          "name": "sample-web",
          "version": "1.0.0",
          "private": true,
          "type": "module",
          "scripts": {
            "dev": "vite",
            "build": "vite build"
          },
          "dependencies": {
            "react": "^19.1.1",
            "react-dom": "^19.1.1"
          },
          "devDependencies": {
            "vite": "^7.1.5",
            "@vitejs/plugin-react": "^5.0.2"
          }
        }
        """;

    public const string PackageJsonServer = """
        {
          "name": "sample-server",
          "type": "module",
          "engines": { "node": ">=22" },
          "scripts": {
            "start": "node src/index.js",
            "test": "node --test tests/*.test.js"
          },
          "dependencies": {
            "express": "^5.0.0",
            "mssql": "^11.0.0"
          }
        }
        """;

    /// <summary>React + Vite の小さなソースツリーを解析した結果（複数のテストで使う）。</summary>
    public static SourceTutor.Core.Models.AnalysisResult BuildWebAnalysis()
    {
        var scan = new SourceTutor.Core.Models.ScanResult { RootPath = "C:" };
        void Add(string path, string content)
        {
            var extension = Path.GetExtension(path);
            scan.Files.Add(new SourceTutor.Core.Models.SourceFileRecord
            {
                RelativePath = path,
                FileName = Path.GetFileName(path),
                Extension = extension,
                Language = SourceTutor.Core.Analysis.FileClassifier.DetectLanguage(extension),
                Content = content,
                LineCount = content.Count(c => c == '\n') + 1,
            });
        }

        Add("package.json", PackageJsonWeb);
        Add("index.html", "<div id=\"root\"></div>");
        Add(Path.Combine("src", "main.jsx"), "import App from './App.jsx';\n");
        Add(Path.Combine("src", "App.jsx"), "export default function App() { return <div />; }\n");
        return new SourceTutor.Core.Analysis.SolutionAnalyzer().Analyze(scan, "sample-web");
    }

    /* ------------------------------------------------------------------
       ⑦ 定義の更新で読む公式ドキュメントの、形だけを真似たもの
       ------------------------------------------------------------------ */

    public const string MdnLexicalGrammar = """
        ---
        title: Lexical grammar
        ---

        ## Keywords

        ### Reserved words

        These keywords cannot be used as identifiers.

        - {{jsxref("Statements/break", "break")}}
        - {{jsxref("delete")}}
        - [`extends`](/en-US/docs/Web/JavaScript/Reference/Classes/extends)
        - [`false`](#boolean_literal)

        The following are only reserved when they are found in strict mode code:

        - {{jsxref("Statements/let", "let")}}
        - [`static`](/en-US/docs/Web/JavaScript/Reference/Classes/static)

        ### Future reserved words

        These are always reserved:

        - `enum`

        #### Future reserved words in older standards

        - `abstract`
        - `boolean`

        ### Identifiers with special meanings

        - {{jsxref("Functions/arguments", "arguments")}}
        - `as` ([`import * as ns from "mod"`](/en-US/docs/Web/JavaScript/Reference/Statements/import#namespace_import))

        ## Literals
        """;

    public const string MdnOperators = """
        ---
        title: Expressions and operators
        ---

        ## Expressions and operators by category

        ### Primary expressions

        - {{jsxref("this")}}
          - : The `this` keyword refers to a special property of an execution context.
        - {{jsxref("Operators/function", "function")}}
          - : The `function` keyword defines a function expression.

        ### Left-hand-side expressions

        - {{jsxref("Operators/Optional_chaining", "?.")}}
          - : The optional chaining operator returns `undefined` instead of causing an error.

        ## Specifications
        """;

    public const string Tc39Proposals = """
        # Finished Proposals

        | Proposal | Author | Champion(s) | Meeting Notes | Expected Publication Year |
        | -------- | ------ | ----------- | ------------- | ------------------------- |
        | [`Error.isError`][is-error] | Jordan Harband | Jordan Harband | <sub>notes</sub> | 2026 |
        | [Temporal][temporal] | Philipp Dunkel<br />Shane Carr | Shane Carr | <sub>notes</sub> | 2027 |
        | [`Array.prototype.at`][at] | Shu-yu Guo | Shu-yu Guo | <sub>notes</sub> | 2022 |

        [is-error]: https://github.com/tc39/proposal-is-error
        [temporal]: https://github.com/tc39/proposal-temporal
        [at]: https://github.com/tc39/proposal-relative-indexing-method
        """;

    public const string NodeApiIndex = """
        # Index

        * [About this documentation](documentation.md)

        <hr class="line"/>

        * [Assertion testing](assert.md)
        * [File system](fs.md)
        * [Path](path.md)
        """;

    public const string NodeReleaseReadme = """
        # Node.js Release Working Group

        | Release  | Status              | Codename     |Initial Release | Active LTS Start | Maintenance Start | End-of-life |
        | :--:     | :---:               | :---:        | :---:          | :---:            | :---:             | :---:       |
        | [22.x][] | **Maintenance LTS** | [Jod][]      | 2024-04-24     | 2024-10-29       | 2025-10-21        | 2027-04-30  |
        | [24.x][] | **Active LTS**      | [Krypton][]  | 2025-05-06     | 2025-10-28       | 2026-10-20        | 2028-04-30  |
        """;

    public const string ReactSidebar = """
        {
          "title": "API Reference",
          "path": "/reference/react",
          "routes": [
            {
              "title": "Hooks",
              "path": "/reference/react/hooks",
              "routes": [
                { "title": "useState", "path": "/reference/react/useState" },
                { "title": "useEffect", "path": "/reference/react/useEffect" }
              ]
            },
            {
              "title": "Components",
              "path": "/reference/react/components",
              "routes": [
                { "title": "<Suspense>", "path": "/reference/react/Suspense" }
              ]
            },
            {
              "title": "APIs",
              "path": "/reference/react/apis",
              "routes": [
                { "title": "createContext", "path": "/reference/react/createContext" }
              ]
            }
          ]
        }
        """;

    public const string VueDirectivesPage = """
        ---
        title: Built-in Directives
        ---

        ## v-if {#v-if}

        Conditionally render an element based on the truthiness of the expression value.

        - **Expects:** `any`

        ## v-for {#v-for}

        Render the element multiple times based on the source data.

        - **Expects:** `Array | Object`
        """;

    public const string VueReactivityPage = """
        ---
        title: Reactivity API
        ---

        ## ref() {#ref}

        Takes an inner value and returns a reactive and mutable ref object.

        ## computed() {#computed}

        Takes a getter function and returns a readonly reactive ref object.
        """;

    public const string VueLifecyclePage = """
        ---
        title: Lifecycle Hooks
        ---

        ## onMounted() {#onmounted}

        Registers a callback to be called after the component has been mounted.

        ## onUnmounted() {#onunmounted}

        Registers a callback to be called after the component has been unmounted.
        """;

    public const string VueComponentsPage = """
        ---
        title: Built-in Components
        ---

        ## `<Transition>` {#transition}

        Provides animated transition effects to a single element or component.

        ## `<Suspense>` <sup class="vt-badge experimental" /> {#suspense}

        Used for orchestrating nested async dependencies.
        """;
}
