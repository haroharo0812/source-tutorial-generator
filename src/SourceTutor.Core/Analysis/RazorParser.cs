using System.Text.RegularExpressions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>Razor の先頭に書く指示 1 件（@page / @model / @inject …）。</summary>
public sealed class RazorDirectiveInfo
{
    public string Name { get; init; } = string.Empty;
    /// <summary>@ の後ろに続く部分（@model Foo なら "Foo"）。</summary>
    public string Value { get; init; } = string.Empty;
    public int Line { get; init; }

    public override string ToString() => Value.Length == 0 ? "@" + Name : $"@{Name} {Value}";
}

/// <summary>1 つの .cshtml / .razor を読んで分かったこと。</summary>
public sealed class RazorSyntaxSummary
{
    public List<RazorDirectiveInfo> Directives { get; } = new();

    public List<CodeElementNode> Elements { get; } = new();

    /// <summary>@page が付いているか（＝ URL から直接開けるページか）。</summary>
    public bool IsPage { get; set; }

    /// <summary>@page "/xxx" で上書きした URL（既定のままなら null）。</summary>
    public string? PageRoute { get; set; }

    /// <summary>@model で指定した型（この画面が受け取るデータの形）。</summary>
    public string? ModelType { get; set; }

    /// <summary>@inherits で指定した基底型。</summary>
    public string? BaseType { get; set; }

    /// <summary>@layout（Blazor）で指定したレイアウト。</summary>
    public string? LayoutName { get; set; }

    /// <summary>@namespace で指定した名前空間。</summary>
    public string? Namespace { get; set; }

    /// <summary>@using で読み込んでいる名前空間。</summary>
    public List<string> Usings { get; } = new();

    /// <summary>@inject で受け取っているサービス（"IFoo Foo" の形）。</summary>
    public List<string> Injects { get; } = new();

    /// <summary>@section で定義しているセクション名。</summary>
    public List<string> Sections { get; } = new();

    /// <summary>使っているタグヘルパー（asp-for などの属性、&lt;partial&gt; などのタグ）。</summary>
    public SortedSet<string> TagHelpers { get; } = new(StringComparer.Ordinal);

    /// <summary>@{ … } や @code { … } で C# を書いているか。</summary>
    public bool HasCodeBlock { get; set; }

    /// <summary>コメントと文字列を空白にしたテキスト。</summary>
    public string MaskedText { get; set; } = string.Empty;

    /// <summary>@inject の型名だけ（依存関係の判定に使う）。</summary>
    public IEnumerable<string> InjectedTypes =>
        Injects.Select(i => i.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty)
            .Where(t => t.Length > 0);
}

/// <summary>
/// .cshtml / .razor（Razor）を軽く解析する。
///
/// Razor は「HTML の中に、@ で始まる C# の指示が混ざったもの」なので、
/// C# / JavaScript と同じ方針で「コメントと文字列を消してから、行単位で拾う」。
/// 取り出すのは次の 4 つで、手順書の解説と依存関係に使う。
///   ・ディレクティブ（@page / @model / @inject / @using …）＝ そのページの性格
///   ・セクション（@section Scripts { … }）＝ レイアウトのどこへ差し込むか
///   ・タグヘルパー（asp-for などの属性、&lt;partial&gt; などのタグ）＝ 使っている ASP.NET の機能
///   ・埋め込みの C#（@{ … } / @code { … }）の有無
/// </summary>
public static class RazorParser
{
    /// <summary>このアプリが意味を説明できる Razor のディレクティブ（⑦ で公式と突き合わせる）。</summary>
    public static IReadOnlySet<string> ReviewedDirectives => Directives;

    /// <summary>
    /// 公式の一覧に載っている書き方が、このアプリの解析器で扱えるか。
    /// 公式は「@bind:culture」「@on{EVENT}:preventDefault」のように
    /// 修飾子つき・イベント名が可変の形で載るので、頭の部分に直してから突き合わせる。
    /// </summary>
    public static bool IsKnownDirective(string name)
    {
        var text = name.TrimStart('@').Trim();
        var colon = text.IndexOf(':');
        if (colon > 0)
        {
            text = text[..colon];
        }

        var brace = text.IndexOf('{');
        if (brace > 0)
        {
            text = text[..brace];
        }

        return Directives.Contains(text)
               || (text.StartsWith("on", StringComparison.Ordinal) && Directives.Contains("on"));
    }

    private static readonly HashSet<string> Directives = new(StringComparer.Ordinal)
    {
        // ページ・ビューの性格を決めるもの
        "page", "model", "namespace", "inherits", "implements", "layout", "using", "inject",
        "addTagHelper", "removeTagHelper", "tagHelperPrefix", "attribute", "section",
        // コードを書くもの
        "functions", "code", "typeparam", "preservewhitespace", "rendermode",
        // Blazor のディレクティブ属性（@on… は @onclick / @oninput のようにイベント名が続く）
        "attributes", "bind", "formname", "key", "ref", "on", "onclick", "oninput", "onchange",
    };

    /// <summary>asp- で始まるタグヘルパー属性。</summary>
    private static readonly Regex TagHelperAttributeRegex =
        new(@"\s(asp-[a-zA-Z0-9\-]+)", RegexOptions.Compiled);

    /// <summary>&lt;partial …&gt; のような、タグそのものがタグヘルパーのもの。</summary>
    private static readonly string[] TagHelperTags =
        ["partial", "environment", "cache", "distributed-cache", "component", "persist-component-state"];

    private static readonly Regex DirectiveRegex =
        new(@"^\s*@(?<name>[a-zA-Z]+)(?<rest>.*)$", RegexOptions.Compiled);

    private static readonly Regex SectionRegex =
        new(@"^\s*@section\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Compiled);

    public static RazorSyntaxSummary Parse(string content)
    {
        var summary = new RazorSyntaxSummary();
        if (string.IsNullOrEmpty(content))
        {
            return summary;
        }

        summary.MaskedText = Mask(content);
        var lines = summary.MaskedText.Replace("\r\n", "\n").Split('\n');
        var rawLines = content.Replace("\r\n", "\n").Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var raw = i < rawLines.Length ? rawLines[i] : line;
            var lineNumber = i + 1;

            var section = SectionRegex.Match(line);
            if (section.Success)
            {
                var name = section.Groups["name"].Value;
                summary.Sections.Add(name);
                summary.Elements.Add(new CodeElementNode
                {
                    Kind = CodeElementKind.RazorSection,
                    Name = name,
                    Signature = raw.Trim(),
                    StartLine = lineNumber,
                    EndLine = FindBlockEnd(lines, i),
                });
                continue;
            }

            var directive = DirectiveRegex.Match(line);
            if (!directive.Success)
            {
                CollectTagHelpers(summary, line);
                continue;
            }

            var directiveName = directive.Groups["name"].Value;
            if (!Directives.Contains(directiveName))
            {
                // @Model.Xxx や @foreach のような「式・制御構文」はディレクティブではない
                CollectTagHelpers(summary, line);
                continue;
            }

            var value = directive.Groups["rest"].Value.Trim();
            summary.Directives.Add(new RazorDirectiveInfo
            {
                Name = directiveName,
                Value = value,
                Line = lineNumber,
            });
            summary.Elements.Add(new CodeElementNode
            {
                Kind = CodeElementKind.RazorDirective,
                Name = "@" + directiveName,
                Signature = raw.Trim(),
                StartLine = lineNumber,
                EndLine = lineNumber,
            });

            switch (directiveName)
            {
                case "page":
                    summary.IsPage = true;
                    summary.PageRoute = ExtractQuoted(raw);
                    break;
                case "model":
                    summary.ModelType = value.Trim();
                    break;
                case "inherits":
                    summary.BaseType = value.Trim();
                    break;
                case "layout":
                    summary.LayoutName = value.Trim();
                    break;
                case "using":
                    summary.Usings.Add(value.Trim());
                    break;
                case "inject":
                    summary.Injects.Add(value.Trim());
                    break;
                case "namespace":
                    summary.Namespace = value.Trim();
                    break;
                case "functions":
                case "code":
                    summary.HasCodeBlock = true;
                    break;
            }

            CollectTagHelpers(summary, line);
        }

        summary.HasCodeBlock |= summary.MaskedText.Contains("@{", StringComparison.Ordinal);
        return summary;
    }

    /// <summary>この拡張子は Razor か。</summary>
    public static bool IsRazor(LanguageKind language) => language == LanguageKind.Razor;

    /// <summary>_Layout.cshtml / _ViewStart.cshtml のような「土台」のファイル名か。</summary>
    public static bool IsLayoutFileName(string fileName) =>
        fileName.StartsWith("_", StringComparison.Ordinal);

    /// <summary>
    /// コメントと文字列を空白にして、@ の判定が中身に引っ張られないようにする。
    /// 行番号は保ちたいので、改行だけは残す。
    /// </summary>
    internal static string Mask(string content)
    {
        var buffer = content.ToCharArray();
        var inHtmlComment = false;
        var inRazorComment = false;
        var quote = '\0';

        for (var i = 0; i < buffer.Length; i++)
        {
            var c = buffer[i];
            var next = i + 1 < buffer.Length ? buffer[i + 1] : '\0';

            if (inHtmlComment)
            {
                if (c == '-' && next == '-' && i + 2 < buffer.Length && buffer[i + 2] == '>')
                {
                    Blank(buffer, i, 3);
                    i += 2;
                    inHtmlComment = false;
                    continue;
                }

                Blank(buffer, i, 1);
                continue;
            }

            if (inRazorComment)
            {
                if (c == '*' && next == '@')
                {
                    Blank(buffer, i, 2);
                    i++;
                    inRazorComment = false;
                    continue;
                }

                Blank(buffer, i, 1);
                continue;
            }

            if (quote != '\0')
            {
                if (c == '\\')
                {
                    Blank(buffer, i, 2);
                    i++;
                    continue;
                }

                if (c == quote)
                {
                    quote = '\0';
                    continue;
                }

                Blank(buffer, i, 1);
                continue;
            }

            if (c == '@' && next == '*')
            {
                Blank(buffer, i, 2);
                i++;
                inRazorComment = true;
                continue;
            }

            if (c == '<' && next == '!' && i + 3 < buffer.Length && buffer[i + 2] == '-' && buffer[i + 3] == '-')
            {
                Blank(buffer, i, 4);
                i += 3;
                inHtmlComment = true;
                continue;
            }

            if (c is '"' or '\'')
            {
                quote = c;
            }
        }

        return new string(buffer);
    }

    private static void Blank(char[] buffer, int start, int length)
    {
        for (var i = start; i < start + length && i < buffer.Length; i++)
        {
            if (buffer[i] != '\n' && buffer[i] != '\r')
            {
                buffer[i] = ' ';
            }
        }
    }

    private static void CollectTagHelpers(RazorSyntaxSummary summary, string line)
    {
        foreach (Match match in TagHelperAttributeRegex.Matches(line))
        {
            summary.TagHelpers.Add(match.Groups[1].Value);
        }

        foreach (var tag in TagHelperTags)
        {
            if (line.Contains("<" + tag, StringComparison.OrdinalIgnoreCase))
            {
                summary.TagHelpers.Add("<" + tag + ">");
            }
        }
    }

    /// <summary>@page "/path" の " " の中身（無ければ null）。マスク前の行から取る。</summary>
    private static string? ExtractQuoted(string line)
    {
        var start = line.IndexOf('"');
        if (start < 0)
        {
            return null;
        }

        var end = line.IndexOf('"', start + 1);
        return end <= start ? null : line[(start + 1)..end];
    }

    /// <summary>{ } のかたまりが閉じる行を探す（見つからなければ開始行を返す）。</summary>
    private static int FindBlockEnd(string[] lines, int startIndex)
    {
        var depth = 0;
        var started = false;
        for (var i = startIndex; i < lines.Length; i++)
        {
            foreach (var c in lines[i])
            {
                if (c == '{')
                {
                    depth++;
                    started = true;
                }
                else if (c == '}')
                {
                    depth--;
                    if (started && depth <= 0)
                    {
                        return i + 1;
                    }
                }
            }
        }

        return startIndex + 1;
    }
}
