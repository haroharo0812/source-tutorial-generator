using System.Text.RegularExpressions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>import / require 1 件。</summary>
public sealed class JsImportInfo
{
    /// <summary>読み込み先（'react' や './lib/format.js'）。</summary>
    public string Specifier { get; init; } = string.Empty;

    /// <summary>既定インポートの名前（import React from 'react' の React）。</summary>
    public string? DefaultName { get; init; }

    /// <summary>名前付きインポート（import { useState } の useState）。</summary>
    public List<string> Names { get; } = new();

    /// <summary>require( ) で読み込んでいるか（CommonJS）。</summary>
    public bool IsRequire { get; init; }

    /// <summary>import type（TypeScript の型だけの読み込み）。</summary>
    public bool IsTypeOnly { get; init; }

    public int Line { get; init; }

    /// <summary>相対パス（= 同じプロジェクトの別ファイル）か。</summary>
    public bool IsRelative => Specifier.StartsWith('.') || Specifier.StartsWith('/');

    /// <summary>npm パッケージ名（@scope/name まで）。相対パスのときは null。</summary>
    public string? PackageName
    {
        get
        {
            if (IsRelative || Specifier.Length == 0)
            {
                return null;
            }

            var parts = Specifier.Split('/');
            return Specifier.StartsWith('@') && parts.Length >= 2 ? $"{parts[0]}/{parts[1]}" : parts[0];
        }
    }

    public override string ToString() => Specifier;
}

/// <summary>サーバー側のルート定義 1 件（app.get('/api/x', ...)）。</summary>
public sealed class JsRouteInfo
{
    public string Method { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public int Line { get; init; }

    public override string ToString() => $"{Method.ToUpperInvariant()} {Path}";
}

/// <summary>1 つの .js / .jsx / .ts / .tsx / .vue を読んで分かったこと。</summary>
public sealed class JsSyntaxSummary
{
    public List<JsImportInfo> Imports { get; } = new();

    /// <summary>export している名前（default は "default"）。</summary>
    public List<string> Exports { get; } = new();

    public List<CodeElementNode> Elements { get; } = new();

    /// <summary>このファイルが宣言している関数・クラス・コンポーネントの名前。</summary>
    public List<string> DeclaredNames { get; } = new();

    /// <summary>本文中に出てくる識別子（別ファイルの部品を使っているかの判定に使う）。</summary>
    public HashSet<string> ReferencedNames { get; } = new(StringComparer.Ordinal);

    /// <summary>使っている React のフック（useState など）。</summary>
    public List<string> UsedHooks { get; } = new();

    /// <summary>定義している画面部品（大文字始まりで JSX を返すもの）。</summary>
    public List<string> Components { get; } = new();

    /// <summary>サーバー側のルート定義。</summary>
    public List<JsRouteInfo> Routes { get; } = new();

    /// <summary>JSX を含むか。</summary>
    public bool HasJsx { get; set; }

    /// <summary>import / export を使う ES モジュールか。</summary>
    public bool IsEsModule { get; set; }

    /// <summary>require / module.exports を使う CommonJS か。</summary>
    public bool IsCommonJs { get; set; }

    /// <summary>.vue の単一ファイルコンポーネントか。</summary>
    public bool IsVueSfc { get; set; }

    /// <summary>.vue の中にあったブロック（template / script / style）。</summary>
    public List<string> VueBlocks { get; } = new();

    /// <summary>Vue の &lt;script setup&gt; を使っているか。</summary>
    public bool UsesScriptSetup { get; set; }

    /// <summary>最上位で await している（ES モジュールのトップレベル await）。</summary>
    public bool HasTopLevelAwait { get; set; }

    public int LineCount { get; set; }

    /// <summary>コメントと文字列を空白にしたテキスト。</summary>
    public string MaskedText { get; set; } = string.Empty;

    public IEnumerable<CodeElementNode> Flatten()
    {
        IEnumerable<CodeElementNode> Walk(CodeElementNode node)
        {
            yield return node;
            foreach (var child in node.Children)
            {
                foreach (var descendant in Walk(child))
                {
                    yield return descendant;
                }
            }
        }

        return Elements.SelectMany(Walk);
    }
}

/// <summary>
/// JavaScript / TypeScript / JSX / Vue SFC の軽量パーサー。
///
/// 目的は「手順書を書くのに足りるだけ」の構造把握で、実行はしない。
/// ・何を import しているか（＝どのファイル・どのパッケージに依存するか）
/// ・何を定義して export しているか（関数・クラス・コンポーネント・フック）
/// ・React のフック、Express のルートなど、説明のために名前を出したいもの
///
/// 方針は C# 側（<see cref="CSharpParser"/>）と同じで、
/// コメントと文字列を空白に置き換えてから、行と波かっこの深さだけを見て判断する。
/// </summary>
public static class JavaScriptParser
{
    private static readonly Regex ImportFrom = new(
        @"^\s*import\s+(?<type>type\s+)?(?<clause>[^;]*?)\s+from\s*['""](?<spec>[^'""]+)['""]",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex ImportSideEffect = new(
        @"^\s*import\s*['""](?<spec>[^'""]+)['""]",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex ExportFrom = new(
        @"^\s*export\s+(?<clause>\*|\{[^}]*\})\s+from\s*['""](?<spec>[^'""]+)['""]",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex RequireCall = new(
        @"(?<name>(?:const|let|var)\s+(?<binding>[^=]+?)\s*=\s*)?require\s*\(\s*['""](?<spec>[^'""]+)['""]\s*\)",
        RegexOptions.Compiled);

    private static readonly Regex DynamicImport = new(
        @"import\s*\(\s*['""](?<spec>[^'""]+)['""]\s*\)",
        RegexOptions.Compiled);

    /// <summary>
    /// app.get('/x', …) / accountingRouter.post('/y', …) のようなルート定義。
    /// 受け口の名前は自由に付けられるので、「app / router / server で終わる名前」まで広げる。
    /// 画面側の `api.get('/api/…')`（HTTP を呼ぶ側）を拾わないよう、名前で線を引いている。
    /// </summary>
    private static readonly Regex RoutePattern = new(
        @"\b(?<obj>[A-Za-z_$][A-Za-z0-9_$]*)\s*\.\s*(?<method>get|post|put|patch|delete|options|head|all|use)\s*\(\s*['""](?<path>[^'""]+)['""]",
        RegexOptions.Compiled);

    private static readonly Regex HookCall = new(@"\b(?<hook>use[A-Z][A-Za-z0-9_]*)\s*\(", RegexOptions.Compiled);

    private static readonly Regex Identifier = new(@"[A-Za-z_$][A-Za-z0-9_$]*", RegexOptions.Compiled);

    /// <summary>
    /// このパーサーが把握している JavaScript の語。
    /// 識別子の拾い出しから除くほか、⑦ の「解析器が知らない語」の判定にも使う
    /// （公式にあってここに無い語が出たら、仕様が増えた合図）。
    /// </summary>
    public static IReadOnlySet<string> ReviewedKeywords => Keywords;

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "await", "break", "case", "catch", "class", "const", "continue", "debugger", "default", "delete", "do",
        "else", "enum", "export", "extends", "false", "finally", "for", "function", "if", "import", "in",
        "instanceof", "new", "null", "return", "super", "switch", "this", "throw", "true", "try", "typeof",
        "var", "void", "while", "with", "yield", "let", "static", "async", "get", "set", "of", "as", "from",
        "type", "interface", "implements", "readonly", "public", "private", "protected", "declare", "namespace",
        "undefined", "NaN", "Infinity",

        // 特別な意味を持つ識別子（予約語ではないが、公式のキーワード一覧に載る）
        "arguments", "eval",

        // ECMAScript 1〜3 の「将来の予約語」。いまは使われないが、公式の一覧には残っている
        "abstract", "boolean", "byte", "char", "double", "final", "float", "goto", "int", "long",
        "native", "package", "short", "synchronized", "throws", "transient", "volatile",
    };

    /// <summary>1 ファイルを解析する。</summary>
    public static JsSyntaxSummary Parse(string source, LanguageKind language = LanguageKind.JavaScript)
    {
        var summary = new JsSyntaxSummary
        {
            LineCount = source.Count(c => c == '\n') + 1,
            IsVueSfc = language == LanguageKind.Vue,
        };

        if (string.IsNullOrWhiteSpace(source))
        {
            return summary;
        }

        var scriptSource = source;
        var scriptLineOffset = 0;

        if (language == LanguageKind.Vue)
        {
            ParseVueBlocks(source, summary);
            var script = ExtractVueScript(source, out scriptLineOffset);
            scriptSource = script ?? string.Empty;
            summary.HasJsx = false;
        }

        var masked = JsCodeMasker.Mask(scriptSource);
        summary.MaskedText = masked;

        CollectImports(scriptSource, summary, scriptLineOffset);
        CollectRoutes(scriptSource, summary, scriptLineOffset);

        summary.IsEsModule = summary.Imports.Any(i => !i.IsRequire)
                             || Regex.IsMatch(masked, @"^\s*export\s", RegexOptions.Multiline);
        summary.IsCommonJs = summary.Imports.Any(i => i.IsRequire)
                             || masked.Contains("module.exports", StringComparison.Ordinal)
                             || masked.Contains("exports.", StringComparison.Ordinal);

        if (language is LanguageKind.Jsx or LanguageKind.Tsx)
        {
            summary.HasJsx = true;
        }
        else if (language != LanguageKind.Vue && LooksLikeJsx(masked))
        {
            summary.HasJsx = true;
        }

        CollectDeclarations(masked, scriptSource, summary, scriptLineOffset);
        CollectHooks(masked, summary);
        CollectReferencedNames(masked, summary);

        summary.HasTopLevelAwait = Regex.IsMatch(masked, @"^\s*(?:await\s|.*=\s*await\s)", RegexOptions.Multiline)
                                   && summary.IsEsModule;

        return summary;
    }

    /// <summary>拡張子から言語を決める。</summary>
    public static bool IsJavaScriptFamily(LanguageKind language) =>
        language is LanguageKind.JavaScript or LanguageKind.TypeScript
            or LanguageKind.Jsx or LanguageKind.Tsx or LanguageKind.Vue;

    private static bool LooksLikeJsx(string masked) =>
        Regex.IsMatch(masked, @"return\s*\(\s*<[A-Za-z]") || Regex.IsMatch(masked, @"=>\s*\(?\s*<[A-Za-z]")
        || Regex.IsMatch(masked, @"<\/[A-Za-z][A-Za-z0-9]*>");

    private static void CollectImports(string source, JsSyntaxSummary summary, int lineOffset)
    {
        foreach (Match match in ImportFrom.Matches(source))
        {
            var info = new JsImportInfo
            {
                Specifier = match.Groups["spec"].Value,
                IsTypeOnly = match.Groups["type"].Success,
                DefaultName = ExtractDefaultName(match.Groups["clause"].Value),
                Line = LineOf(source, match.Index) + lineOffset,
            };
            info.Names.AddRange(ExtractNamedBindings(match.Groups["clause"].Value));
            summary.Imports.Add(info);
        }

        foreach (Match match in ImportSideEffect.Matches(source))
        {
            var spec = match.Groups["spec"].Value;
            if (summary.Imports.Any(i => i.Specifier == spec && i.Line == LineOf(source, match.Index) + lineOffset))
            {
                continue;
            }

            // import './styles.css' のような副作用だけの読み込み
            summary.Imports.Add(new JsImportInfo
            {
                Specifier = spec,
                Line = LineOf(source, match.Index) + lineOffset,
            });
        }

        foreach (Match match in ExportFrom.Matches(source))
        {
            summary.Imports.Add(new JsImportInfo
            {
                Specifier = match.Groups["spec"].Value,
                Line = LineOf(source, match.Index) + lineOffset,
            });
        }

        foreach (Match match in RequireCall.Matches(source))
        {
            var info = new JsImportInfo
            {
                Specifier = match.Groups["spec"].Value,
                IsRequire = true,
                DefaultName = ExtractDefaultName(match.Groups["binding"].Value),
                Line = LineOf(source, match.Index) + lineOffset,
            };
            info.Names.AddRange(ExtractNamedBindings(match.Groups["binding"].Value));
            summary.Imports.Add(info);
        }

        foreach (Match match in DynamicImport.Matches(source))
        {
            summary.Imports.Add(new JsImportInfo
            {
                Specifier = match.Groups["spec"].Value,
                Line = LineOf(source, match.Index) + lineOffset,
            });
        }
    }

    private static string? ExtractDefaultName(string clause)
    {
        if (string.IsNullOrWhiteSpace(clause))
        {
            return null;
        }

        var text = clause.Trim();
        if (text.StartsWith('{'))
        {
            return null;
        }

        // import React, { useState } from 'react' / const fs = require('fs')
        var head = text.Split(',')[0].Trim();
        if (head.StartsWith('{') || head.Length == 0)
        {
            return null;
        }

        if (head.StartsWith("* as ", StringComparison.Ordinal))
        {
            return head[5..].Trim();
        }

        return Identifier.IsMatch(head) && !head.Contains('{') ? head : null;
    }

    private static IEnumerable<string> ExtractNamedBindings(string clause)
    {
        if (string.IsNullOrWhiteSpace(clause))
        {
            yield break;
        }

        var open = clause.IndexOf('{');
        var close = clause.LastIndexOf('}');
        if (open < 0 || close <= open)
        {
            yield break;
        }

        foreach (var part in clause[(open + 1)..close].Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = part.Trim();
            if (name.Length == 0)
            {
                continue;
            }

            // { useState as state } は元の名前を採る
            var asIndex = name.IndexOf(" as ", StringComparison.Ordinal);
            if (asIndex > 0)
            {
                name = name[..asIndex].Trim();
            }

            if (name.StartsWith("type ", StringComparison.Ordinal))
            {
                name = name[5..].Trim();
            }

            if (Identifier.IsMatch(name))
            {
                yield return name;
            }
        }
    }

    private static void CollectRoutes(string source, JsSyntaxSummary summary, int lineOffset)
    {
        foreach (Match match in RoutePattern.Matches(source))
        {
            var method = match.Groups["method"].Value;
            var path = match.Groups["path"].Value;
            if (!IsRouteReceiver(match.Groups["obj"].Value))
            {
                continue;
            }

            if (method.Equals("use", StringComparison.OrdinalIgnoreCase) && !path.StartsWith('/'))
            {
                continue;
            }

            summary.Routes.Add(new JsRouteInfo
            {
                Method = method,
                Path = path,
                Line = LineOf(source, match.Index) + lineOffset,
            });
        }
    }

    /// <summary>
    /// その名前は「要求を受ける側」か。
    /// app / router / server、または accountingRouter・apiApp のように
    /// それらで終わる名前だけを受け口とみなす（画面側の api.get(…) を除くため）。
    /// </summary>
    internal static bool IsRouteReceiver(string name)
    {
        if (name.Length == 0)
        {
            return false;
        }

        if (name.Equals("app", StringComparison.OrdinalIgnoreCase)
            || name.Equals("router", StringComparison.OrdinalIgnoreCase)
            || name.Equals("server", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return name.EndsWith("Router", StringComparison.Ordinal)
               || name.EndsWith("router", StringComparison.Ordinal)
               || name.EndsWith("App", StringComparison.Ordinal)
               || name.EndsWith("Server", StringComparison.Ordinal);
    }

    private static void CollectHooks(string masked, JsSyntaxSummary summary)
    {
        foreach (Match match in HookCall.Matches(masked))
        {
            var hook = match.Groups["hook"].Value;
            if (!summary.UsedHooks.Contains(hook, StringComparer.Ordinal))
            {
                summary.UsedHooks.Add(hook);
            }
        }
    }

    private static void CollectReferencedNames(string masked, JsSyntaxSummary summary)
    {
        foreach (Match match in Identifier.Matches(masked))
        {
            var name = match.Value;
            if (name.Length < 2 || Keywords.Contains(name))
            {
                continue;
            }

            summary.ReferencedNames.Add(name);
        }
    }

    /// <summary>宣言（function / class / const …）を行と波かっこの深さで拾う。</summary>
    private static void CollectDeclarations(string masked, string original, JsSyntaxSummary summary, int lineOffset)
    {
        var lines = masked.Replace("\r\n", "\n").Split('\n');
        var originalLines = original.Replace("\r\n", "\n").Split('\n');
        var depth = 0;
        var parenDepth = 0;
        CodeElementNode? currentClass = null;
        var classDepth = -1;
        var openNodes = new List<(CodeElementNode Node, int Depth)>();

        for (var index = 0; index < lines.Length; index++)
        {
            var trimmed = lines[index].Trim();
            var lineNumber = index + 1 + lineOffset;
            var originalLine = index < originalLines.Length ? originalLines[index].Trim() : trimmed;
            var lastIndex = index;

            if (trimmed.Length > 0)
            {
                // 引数リストが複数行に分かれている書き方（export default function X({\n a, b\n}) {）にも合わせる
                var joined = JoinContinuation(lines, index, out var joinedEnd);

                var node = depth == 0
                    ? ParseTopLevelDeclaration(joined, originalLine, lineNumber, summary)
                    : currentClass is not null && depth == classDepth + 1
                        ? ParseClassMember(joined, originalLine, lineNumber)
                        : null;

                if (node is not null)
                {
                    if (depth == 0)
                    {
                        summary.Elements.Add(node);
                        summary.DeclaredNames.Add(node.Name);
                        if (node.Kind == CodeElementKind.Class)
                        {
                            currentClass = node;
                            classDepth = depth;
                        }
                    }
                    else
                    {
                        currentClass!.Children.Add(node);
                        node.Depth = 1;
                    }

                    // 宣言が複数行にまたがっていたら、その範囲の波かっこはまとめて数える
                    // （引数の分割代入 { a, b } を本文の始まりと数えないため）
                    lastIndex = joinedEnd;

                    if (joined.TrimEnd().EndsWith(';'))
                    {
                        // その行で閉じている宣言（const x = f();）。閉じかっこ待ちにしない
                        node.EndLine = lastIndex + 1 + lineOffset;
                    }
                    else
                    {
                        openNodes.Add((node, depth));
                    }
                }
            }

            for (var k = index; k <= lastIndex && k < lines.Length; k++)
            {
                var currentLineNumber = k + 1 + lineOffset;
                foreach (var c in lines[k])
                {
                    // 引数の分割代入 ({ children }) を本文の始まりと数えないよう、
                    // かっこ ( ) の中にある波かっこは無視する
                    if (c == '(')
                    {
                        parenDepth++;
                        continue;
                    }

                    if (c == ')')
                    {
                        parenDepth = Math.Max(0, parenDepth - 1);
                        continue;
                    }

                    if (parenDepth > 0)
                    {
                        continue;
                    }

                    if (c == '{')
                    {
                        depth++;
                    }
                    else if (c == '}')
                    {
                        depth--;
                        for (var n = openNodes.Count - 1; n >= 0; n--)
                        {
                            if (openNodes[n].Depth == depth)
                            {
                                openNodes[n].Node.EndLine = currentLineNumber;
                                openNodes.RemoveAt(n);
                            }
                        }

                        if (currentClass is not null && depth <= classDepth)
                        {
                            currentClass = null;
                            classDepth = -1;
                        }
                    }
                }
            }

            index = lastIndex;
        }

        foreach (var (node, _) in openNodes)
        {
            if (node.EndLine == 0)
            {
                node.EndLine = node.StartLine;
            }
        }
    }

    /// <summary>
    /// 宣言の行を、判定に足りるところまで次の行とつなげる。
    /// 「function X({」で始まって引数が次の行に続く書き方でも、名前と =&gt; を見つけられるようにする。
    /// </summary>
    private static string JoinContinuation(string[] lines, int index, out int endIndex)
    {
        endIndex = index;
        var first = lines[index].Trim();
        if (first.Length == 0)
        {
            return first;
        }

        // 1 行で閉じているなら、次の行は関係ない。
        // ここで打ち切らないと「const a = f(1);」の次の行にある宣言まで飲み込んでしまう
        if (IsBalanced(first)
            && (first.EndsWith(';') || first.EndsWith('{') || first.Contains("=>", StringComparison.Ordinal)
                || !(first.EndsWith('=') || first.EndsWith(',') || first.EndsWith('(') || first.EndsWith('{'))))
        {
            return first;
        }

        var builder = new System.Text.StringBuilder(first);
        for (var i = index + 1; i < lines.Length && i <= index + 8; i++)
        {
            builder.Append(' ').Append(lines[i].Trim());
            var text = builder.ToString();

            if (IsBalanced(text) && (text.EndsWith('{') || text.Contains("=>", StringComparison.Ordinal)
                                                        || text.EndsWith(';')))
            {
                endIndex = i;
                return text;
            }
        }

        return builder.ToString();
    }

    /// <summary>( と [ と { の数が合っているか。</summary>
    private static bool IsBalanced(string text)
    {
        var paren = 0;
        var bracket = 0;
        foreach (var c in text)
        {
            switch (c)
            {
                case '(': paren++; break;
                case ')': paren--; break;
                case '[': bracket++; break;
                case ']': bracket--; break;
            }
        }

        return paren <= 0 && bracket <= 0;
    }

    private static readonly Regex FunctionDeclaration = new(
        @"^(?<export>export\s+(?:default\s+)?)?(?<async>async\s+)?function\s*(?<gen>\*)?\s*(?<name>[A-Za-z_$][\w$]*)\s*\(",
        RegexOptions.Compiled);

    private static readonly Regex ClassDeclaration = new(
        @"^(?<export>export\s+(?:default\s+)?)?(?:abstract\s+)?class\s+(?<name>[A-Za-z_$][\w$]*)(?:\s+extends\s+(?<base>[\w$.]+))?",
        RegexOptions.Compiled);

    private static readonly Regex VariableDeclaration = new(
        @"^(?<export>export\s+(?:default\s+)?)?(?<kind>const|let|var)\s+(?<name>[A-Za-z_$][\w$]*)\s*(?::[^=]+)?=\s*(?<value>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex ExportDefaultExpression = new(
        @"^export\s+default\s+(?<value>.+)$", RegexOptions.Compiled);

    private static readonly Regex ExportList = new(
        @"^export\s*\{(?<names>[^}]*)\}", RegexOptions.Compiled);

    private static readonly Regex ArrowFunctionValue = new(
        @"^(?:async\s+)?(?:\([^)]*\)|[A-Za-z_$][\w$]*)\s*(?::\s*[^=]+)?=>", RegexOptions.Compiled);

    private static readonly Regex FunctionExpressionValue = new(
        @"^(?:async\s+)?function\b", RegexOptions.Compiled);

    private static readonly Regex ClassMember = new(
        @"^(?<mod>(?:static\s+|async\s+|get\s+|set\s+|#)*)(?<name>[A-Za-z_$#][\w$]*)\s*(?<args>\([^)]*\))\s*\{?",
        RegexOptions.Compiled);

    private static CodeElementNode? ParseTopLevelDeclaration(string line, string originalLine, int lineNumber,
        JsSyntaxSummary summary)
    {
        var exportList = ExportList.Match(line);
        if (exportList.Success)
        {
            foreach (var name in exportList.Groups["names"].Value
                         .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var exported = name.Contains(" as ", StringComparison.Ordinal)
                    ? name[(name.IndexOf(" as ", StringComparison.Ordinal) + 4)..].Trim()
                    : name;
                if (exported.Length > 0 && !summary.Exports.Contains(exported, StringComparer.Ordinal))
                {
                    summary.Exports.Add(exported);
                }
            }

            return null;
        }

        var function = FunctionDeclaration.Match(line);
        if (function.Success)
        {
            var name = function.Groups["name"].Value;
            RecordExport(function.Groups["export"].Value, name, summary);
            return new CodeElementNode
            {
                Kind = ClassifyFunction(name, line, summary),
                Name = name,
                Signature = Shorten(originalLine),
                Modifiers = BuildModifiers(function.Groups["export"].Value, function.Groups["async"].Value),
                StartLine = lineNumber,
            };
        }

        var cls = ClassDeclaration.Match(line);
        if (cls.Success)
        {
            var name = cls.Groups["name"].Value;
            RecordExport(cls.Groups["export"].Value, name, summary);
            return new CodeElementNode
            {
                Kind = CodeElementKind.Class,
                Name = name,
                Signature = Shorten(originalLine),
                BaseTypes = cls.Groups["base"].Success ? cls.Groups["base"].Value : null,
                Modifiers = BuildModifiers(cls.Groups["export"].Value, string.Empty),
                StartLine = lineNumber,
            };
        }

        var variable = VariableDeclaration.Match(line);
        if (variable.Success)
        {
            var name = variable.Groups["name"].Value;
            var value = variable.Groups["value"].Value.Trim();
            RecordExport(variable.Groups["export"].Value, name, summary);

            var isFunction = LooksLikeFunctionValue(value);
            return new CodeElementNode
            {
                Kind = isFunction ? ClassifyFunction(name, line, summary) : CodeElementKind.Variable,
                Name = name,
                Signature = Shorten(originalLine),
                Modifiers = BuildModifiers(variable.Groups["export"].Value,
                    value.StartsWith("async", StringComparison.Ordinal) ? "async" : string.Empty),
                StartLine = lineNumber,
            };
        }

        var exportDefault = ExportDefaultExpression.Match(line);
        if (exportDefault.Success && !summary.Exports.Contains("default", StringComparer.Ordinal))
        {
            summary.Exports.Add("default");
        }

        return null;
    }

    private static CodeElementNode? ParseClassMember(string line, string originalLine, int lineNumber)
    {
        if (line.StartsWith("if", StringComparison.Ordinal) || line.StartsWith("for", StringComparison.Ordinal)
            || line.StartsWith("while", StringComparison.Ordinal) || line.StartsWith("switch", StringComparison.Ordinal)
            || line.StartsWith("return", StringComparison.Ordinal) || line.StartsWith("catch", StringComparison.Ordinal))
        {
            return null;
        }

        var member = ClassMember.Match(line);
        if (!member.Success)
        {
            return null;
        }

        var name = member.Groups["name"].Value;
        return new CodeElementNode
        {
            Kind = string.Equals(name, "constructor", StringComparison.Ordinal)
                ? CodeElementKind.Constructor
                : CodeElementKind.Method,
            Name = name,
            Signature = Shorten(originalLine),
            Modifiers = member.Groups["mod"].Value.Trim(),
            StartLine = lineNumber,
        };
    }

    /// <summary>
    /// 代入の右辺が関数かどうか。
    /// 「(引数) =&gt;」「引数 =&gt;」「function …」だけを関数とみなす。
    /// `const ids = items.map(i =&gt; i.id)` のような「中に =&gt; があるだけ」の式は変数のままにする。
    /// </summary>
    internal static bool LooksLikeFunctionValue(string value)
    {
        var text = value.Trim();
        if (text.Length == 0)
        {
            return false;
        }

        if (FunctionExpressionValue.IsMatch(text))
        {
            return true;
        }

        if (text.StartsWith("async ", StringComparison.Ordinal))
        {
            text = text[6..].TrimStart();
        }

        var index = 0;
        if (text.StartsWith('('))
        {
            var depth = 0;
            for (; index < text.Length; index++)
            {
                if (text[index] == '(')
                {
                    depth++;
                }
                else if (text[index] == ')')
                {
                    depth--;
                    if (depth == 0)
                    {
                        index++;
                        break;
                    }
                }
            }
        }
        else
        {
            while (index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] is '_' or '$'))
            {
                index++;
            }

            if (index == 0)
            {
                return false;
            }
        }

        var rest = text[index..].TrimStart();

        // TypeScript の戻り値型注釈（): Foo =>）を飛ばす
        if (rest.StartsWith(':'))
        {
            var arrow = rest.IndexOf("=>", StringComparison.Ordinal);
            return arrow >= 0;
        }

        return rest.StartsWith("=>", StringComparison.Ordinal);
    }

    /// <summary>関数を「ふつうの関数・React のフック・画面部品」に分ける。</summary>
    private static CodeElementKind ClassifyFunction(string name, string line, JsSyntaxSummary summary)
    {
        if (name.StartsWith("use", StringComparison.Ordinal) && name.Length > 3 && char.IsUpper(name[3]))
        {
            return CodeElementKind.Hook;
        }

        if (char.IsUpper(name[0]) && (summary.HasJsx || line.Contains("=> (", StringComparison.Ordinal)))
        {
            if (!summary.Components.Contains(name, StringComparer.Ordinal))
            {
                summary.Components.Add(name);
            }

            return CodeElementKind.UiComponent;
        }

        return CodeElementKind.Function;
    }

    private static void RecordExport(string exportPrefix, string name, JsSyntaxSummary summary)
    {
        if (string.IsNullOrWhiteSpace(exportPrefix))
        {
            return;
        }

        if (!summary.Exports.Contains(name, StringComparer.Ordinal))
        {
            summary.Exports.Add(name);
        }

        if (exportPrefix.Contains("default", StringComparison.Ordinal)
            && !summary.Exports.Contains("default", StringComparer.Ordinal))
        {
            summary.Exports.Add("default");
        }
    }

    private static string BuildModifiers(string exportPrefix, string asyncPrefix)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(exportPrefix))
        {
            parts.Add(exportPrefix.Contains("default", StringComparison.Ordinal) ? "export default" : "export");
        }

        if (!string.IsNullOrWhiteSpace(asyncPrefix))
        {
            parts.Add("async");
        }

        return string.Join(' ', parts);
    }

    private static string Shorten(string line) => line.Length <= 200 ? line : line[..200] + " …";

    private static int LineOf(string source, int index) =>
        source.Take(index).Count(c => c == '\n') + 1;

    /* ------------------------------------------------------------------
       Vue の単一ファイルコンポーネント（.vue）
       ------------------------------------------------------------------ */

    private static readonly Regex VueBlockTag = new(
        @"^<(?<tag>template|script|style)(?<attrs>[^>]*)>", RegexOptions.Compiled | RegexOptions.Multiline);

    private static void ParseVueBlocks(string source, JsSyntaxSummary summary)
    {
        foreach (Match match in VueBlockTag.Matches(source))
        {
            var tag = match.Groups["tag"].Value;
            var attributes = match.Groups["attrs"].Value.Trim();
            var label = attributes.Length == 0 ? tag : $"{tag} {attributes}";

            if (!summary.VueBlocks.Contains(label, StringComparer.Ordinal))
            {
                summary.VueBlocks.Add(label);
            }

            if (tag == "script" && attributes.Contains("setup", StringComparison.Ordinal))
            {
                summary.UsesScriptSetup = true;
            }

            // 閉じタグまでを 1 つのブロックとして扱う（何行目から何行目かを出すため）
            var closing = source.IndexOf($"</{tag}>", match.Index, StringComparison.OrdinalIgnoreCase);
            var startLine = LineOf(source, match.Index);

            summary.Elements.Add(new CodeElementNode
            {
                Kind = CodeElementKind.VueBlock,
                Name = label,
                Signature = match.Value.Trim(),
                StartLine = startLine,
                EndLine = closing < 0 ? startLine : LineOf(source, closing),
            });
        }
    }

    /// <summary>.vue の &lt;script&gt; ブロックの中身だけを取り出す。</summary>
    internal static string? ExtractVueScript(string source, out int lineOffset)
    {
        lineOffset = 0;
        var match = Regex.Match(source, @"<script[^>]*>(?<body>[\s\S]*?)</script>", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return null;
        }

        lineOffset = LineOf(source, match.Groups["body"].Index) - 1;
        return match.Groups["body"].Value;
    }
}
