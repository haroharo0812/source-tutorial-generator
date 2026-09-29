using System.Text;
using System.Text.RegularExpressions;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>1 つの .cs ファイルを読んで分かったこと。</summary>
public sealed class CSharpSyntaxSummary
{
    public List<string> Usings { get; } = new();
    public string? NamespaceName { get; set; }
    public bool IsFileScopedNamespace { get; set; }
    /// <summary>ファイル直下の要素（namespace か型）。</summary>
    public List<CodeElementNode> Elements { get; } = new();
    /// <summary>このファイルで宣言している型の名前。</summary>
    public List<string> DeclaredTypeNames { get; } = new();
    /// <summary>コード中に出てくる大文字始まりの識別子（依存関係の推定に使う）。</summary>
    public HashSet<string> ReferencedNames { get; } = new(StringComparer.Ordinal);
    /// <summary>Main を持つ、または最上位ステートメントがある。</summary>
    public bool HasEntryPoint { get; set; }
    public bool CallsInitializeComponent { get; set; }
    public int LineCount { get; set; }
    /// <summary>コメントと文字列を空白にしたテキスト（文法検出で再利用する）。</summary>
    public string MaskedText { get; set; } = string.Empty;

    /// <summary>入れ子をたどって全要素を平らに並べる。</summary>
    public List<CodeElementNode> Flatten()
    {
        var list = new List<CodeElementNode>();
        void Walk(CodeElementNode node)
        {
            list.Add(node);
            foreach (var child in node.Children)
            {
                Walk(child);
            }
        }

        foreach (var root in Elements)
        {
            Walk(root);
        }

        return list;
    }

    /// <summary>型宣言だけを取り出す。</summary>
    public IEnumerable<CodeElementNode> TypeDeclarations => Flatten().Where(e => e.IsTypeDeclaration);
}

/// <summary>
/// C# のソースを「ブロックの入れ子」として読み、名前空間・型・メンバーを取り出す軽量パーサー。
/// Roslyn を使わず、文字列とコメントを空白に置き換えたテキスト上で
/// { } ; の 3 つだけを頼りに構造を組み立てる。
/// 手順書に載せる見出し（この型は何か、どんなメソッドがあるか）を作るのが目的なので、
/// 型チェックまでは行わない。
/// </summary>
public static class CSharpParser
{
    private static readonly string[] ModifierKeywords =
    [
        "public", "private", "protected", "internal", "file", "static", "abstract", "sealed",
        "virtual", "override", "partial", "readonly", "const", "async", "extern", "unsafe",
        "new", "required", "volatile", "ref", "in", "out",
    ];

    /// <summary>
    /// この解析器が把握している C# のキーワード（C# 14 時点で確認済み）。
    ///
    /// 「⑦ 定義の更新」で Microsoft 公式から取得したキーワードのうち、ここに無いものは
    /// 言語仕様に語が増えた印なので、解析器の見直しが要るかもしれないものとして画面に出す。
    /// 新しい語を確認して対応（または対応不要と判断）したら、ここに足す。
    /// </summary>
    public static readonly IReadOnlySet<string> ReviewedKeywords = new HashSet<string>(StringComparer.Ordinal)
    {
        // 予約語
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const",
        "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern",
        "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface",
        "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override",
        "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
        "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",

        // 文脈キーワード
        "add", "alias", "allows", "and", "args", "ascending", "async", "await", "by", "closed", "descending",
        "dynamic", "equals", "extension", "field", "file", "from", "get", "global", "group", "init", "into",
        "join", "let", "managed", "nameof", "nint", "not", "notnull", "nuint", "on", "or", "orderby", "partial",
        "record", "remove", "required", "safe", "scoped", "select", "set", "unmanaged", "value", "var", "when",
        "where", "with", "yield",
    };

    /// <summary>宣言の判定に使っている修飾子（表示・突き合わせ用）。</summary>
    public static IReadOnlyList<string> KnownModifiers => ModifierKeywords;

    private static readonly Regex TypeKeywordRegex =
        new(@"\b(class|record\s+class|record\s+struct|record|struct|interface|enum|delegate)\b", RegexOptions.Compiled);

    private static readonly Regex IdentifierRegex = new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

    private static readonly Regex PascalCaseRegex = new(@"\b[A-Z][A-Za-z0-9_]{1,}\b", RegexOptions.Compiled);

    private enum ScopeKind
    {
        Root,
        Namespace,
        Type,
        Enum,
        Member,
        Other,
    }

    private sealed class Scope
    {
        public ScopeKind Kind { get; init; }
        public CodeElementNode? Node { get; init; }
        public int BodyStartIndex { get; init; }
        public string TypeName { get; init; } = string.Empty;
    }

    public static CSharpSyntaxSummary Parse(string source)
    {
        var summary = new CSharpSyntaxSummary();
        if (string.IsNullOrWhiteSpace(source))
        {
            return summary;
        }

        var masked = CodeMasker.MaskCSharp(source);
        summary.MaskedText = masked;
        summary.LineCount = CodeMasker.SplitLines(source).Length;
        summary.CallsInitializeComponent = masked.Contains("InitializeComponent", StringComparison.Ordinal);

        var docComments = CollectDocComments(source);

        var scopes = new List<Scope> { new() { Kind = ScopeKind.Root } };
        CodeElementNode? ambientNamespace = null;

        var buffer = new StringBuilder();
        var bufferStartLine = 1;
        var bufferHasContent = false;
        var line = 1;

        void ResetBuffer()
        {
            buffer.Clear();
            bufferHasContent = false;
        }

        for (var i = 0; i < masked.Length; i++)
        {
            var c = masked[i];
            if (c == '\n')
            {
                line++;
                buffer.Append(' ');
                continue;
            }

            switch (c)
            {
                case '{':
                {
                    var header = CleanHeader(buffer.ToString());
                    var parent = scopes[^1];
                    var node = CanDeclare(parent.Kind)
                        ? ClassifyBlock(header, parent, bufferStartLine, docComments, summary)
                        : null;

                    if (node is not null)
                    {
                        Attach(node, parent, ambientNamespace, summary);
                    }

                    scopes.Add(new Scope
                    {
                        Kind = DetermineScopeKind(node, parent),
                        Node = node,
                        BodyStartIndex = i + 1,
                        TypeName = node?.IsTypeDeclaration == true ? node.Name : parent.TypeName,
                    });

                    ResetBuffer();
                    break;
                }

                case '}':
                {
                    var closing = scopes[^1];
                    if (closing.Kind == ScopeKind.Enum && closing.Node is not null)
                    {
                        AddEnumMembers(closing.Node, masked[closing.BodyStartIndex..i], closing.Node.StartLine);
                    }

                    if (closing.Node is not null)
                    {
                        closing.Node.EndLine = line;
                    }

                    if (scopes.Count > 1)
                    {
                        scopes.RemoveAt(scopes.Count - 1);
                    }

                    ResetBuffer();
                    break;
                }

                case ';':
                {
                    var statement = CleanHeader(buffer.ToString());
                    var parent = scopes[^1];
                    if (CanDeclare(parent.Kind))
                    {
                        var node = ClassifyStatement(statement, parent, bufferStartLine, line, docComments, summary,
                            ref ambientNamespace);
                        if (node is not null)
                        {
                            Attach(node, parent, ambientNamespace, summary);
                        }
                    }

                    ResetBuffer();
                    break;
                }

                default:
                {
                    if (!char.IsWhiteSpace(c) && !bufferHasContent)
                    {
                        bufferStartLine = line;
                        bufferHasContent = true;
                    }

                    buffer.Append(c);
                    break;
                }
            }
        }

        foreach (var match in PascalCaseRegex.Matches(masked).Cast<Match>())
        {
            summary.ReferencedNames.Add(match.Value);
        }

        if (!summary.HasEntryPoint)
        {
            summary.HasEntryPoint = summary.Flatten()
                .Any(e => e.Kind == CodeElementKind.Method
                          && (e.Name == "Main" || e.Name == "<Main>"));
        }

        return summary;
    }

    private static bool CanDeclare(ScopeKind kind) =>
        kind is ScopeKind.Root or ScopeKind.Namespace or ScopeKind.Type;

    private static ScopeKind DetermineScopeKind(CodeElementNode? node, Scope parent)
    {
        if (node is null)
        {
            // 判定できなかったブロック（メソッドの中の if / foreach など）は入れ子だけ数える
            return ScopeKind.Other;
        }

        return node.Kind switch
        {
            CodeElementKind.Namespace => ScopeKind.Namespace,
            CodeElementKind.Enum => ScopeKind.Enum,
            CodeElementKind.Class or CodeElementKind.Record or CodeElementKind.Struct
                or CodeElementKind.Interface => ScopeKind.Type,
            _ => ScopeKind.Member,
        };
    }

    private static void Attach(CodeElementNode node, Scope parent, CodeElementNode? ambientNamespace,
        CSharpSyntaxSummary summary)
    {
        if (parent.Node is not null)
        {
            node.Depth = parent.Node.Depth + 1;
            parent.Node.Children.Add(node);
            return;
        }

        if (ambientNamespace is not null && node.Kind != CodeElementKind.Namespace)
        {
            node.Depth = ambientNamespace.Depth + 1;
            ambientNamespace.Children.Add(node);
            return;
        }

        node.Depth = 0;
        summary.Elements.Add(node);
    }

    /// <summary>属性・改行・余分な空白を落として 1 行にする。</summary>
    internal static string CleanHeader(string raw)
    {
        var text = raw.Replace('\t', ' ').Trim();

        // 先頭の属性 [Fact] [Obsolete("x")] などを取り除く
        while (text.StartsWith('['))
        {
            var depth = 0;
            var end = -1;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '[')
                {
                    depth++;
                }
                else if (text[i] == ']')
                {
                    depth--;
                    if (depth == 0)
                    {
                        end = i;
                        break;
                    }
                }
            }

            if (end < 0)
            {
                break;
            }

            text = text[(end + 1)..].TrimStart();
        }

        var builder = new StringBuilder(text.Length);
        var previousWasSpace = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!previousWasSpace)
                {
                    builder.Append(' ');
                }

                previousWasSpace = true;
                continue;
            }

            builder.Append(c);
            previousWasSpace = false;
        }

        return builder.ToString().Trim();
    }

    private static CodeElementNode? ClassifyBlock(string header, Scope parent, int startLine,
        Dictionary<int, string> docComments, CSharpSyntaxSummary summary)
    {
        if (string.IsNullOrWhiteSpace(header) || !header.Any(char.IsLetter))
        {
            return null;
        }

        if (header.StartsWith("namespace ", StringComparison.Ordinal))
        {
            var name = header["namespace ".Length..].Trim();
            summary.NamespaceName ??= name;
            return New(CodeElementKind.Namespace, name, header, startLine, docComments);
        }

        var typeNode = TryParseTypeDeclaration(header, startLine, docComments, summary);
        if (typeNode is not null)
        {
            return typeNode;
        }

        if (parent.Kind != ScopeKind.Type)
        {
            return null;
        }

        // フィールドの初期化子（= new Foo { ... }）はメンバー宣言として扱う
        var assignIndex = FindAssignmentIndex(header);
        var parenIndex = FindTopLevelChar(header, '(');
        if (assignIndex >= 0 && (parenIndex < 0 || assignIndex < parenIndex))
        {
            return ParseField(header[..assignIndex].Trim(), header, startLine, docComments);
        }

        if (parenIndex >= 0)
        {
            return ParseMethod(header, parenIndex, parent.TypeName, startLine, docComments, summary);
        }

        return ParseProperty(header, startLine, docComments);
    }

    private static CodeElementNode? ClassifyStatement(string statement, Scope parent, int startLine, int endLine,
        Dictionary<int, string> docComments, CSharpSyntaxSummary summary, ref CodeElementNode? ambientNamespace)
    {
        if (string.IsNullOrWhiteSpace(statement) || !statement.Any(char.IsLetter))
        {
            return null;
        }

        if (statement.StartsWith(')') || statement.StartsWith(',') || statement.StartsWith('}'))
        {
            return null;
        }

        if (statement.StartsWith("using ", StringComparison.Ordinal)
            || statement.StartsWith("global using ", StringComparison.Ordinal))
        {
            if (parent.Kind is ScopeKind.Root or ScopeKind.Namespace)
            {
                summary.Usings.Add(statement.Replace("global using ", string.Empty, StringComparison.Ordinal)
                    .Replace("using ", string.Empty, StringComparison.Ordinal).Trim());
            }

            return null;
        }

        if (statement.StartsWith("namespace ", StringComparison.Ordinal))
        {
            var name = statement["namespace ".Length..].Trim();
            summary.NamespaceName ??= name;
            summary.IsFileScopedNamespace = true;
            var node = New(CodeElementKind.Namespace, name, statement, startLine, docComments);
            node.EndLine = endLine;
            ambientNamespace = node;
            summary.Elements.Add(node);
            return null;
        }

        var typeNode = TryParseTypeDeclaration(statement, startLine, docComments, summary);
        if (typeNode is not null)
        {
            typeNode.EndLine = endLine;
            return typeNode;
        }

        if (parent.Kind != ScopeKind.Type)
        {
            // 最上位ステートメント（Program.cs の直書き）を検出
            if (parent.Kind == ScopeKind.Root && !statement.StartsWith("using", StringComparison.Ordinal))
            {
                summary.HasEntryPoint = true;
            }

            return null;
        }

        if (Regex.IsMatch(statement, @"\bevent\b"))
        {
            var eventNode = ParseField(statement, statement, startLine, docComments);
            if (eventNode is not null)
            {
                eventNode.Kind = CodeElementKind.Event;
                eventNode.EndLine = endLine;
            }

            return eventNode;
        }

        var arrowIndex = statement.IndexOf("=>", StringComparison.Ordinal);
        var parenIndex = FindTopLevelChar(statement, '(');
        var assignIndex = FindAssignmentIndex(statement);

        CodeElementNode? result;
        if (arrowIndex >= 0)
        {
            result = parenIndex >= 0 && parenIndex < arrowIndex
                ? ParseMethod(statement[..arrowIndex].Trim(), parenIndex, parent.TypeName, startLine, docComments,
                    summary)
                : ParseProperty(statement[..arrowIndex].Trim(), startLine, docComments);
        }
        else if (assignIndex >= 0 && (parenIndex < 0 || assignIndex < parenIndex))
        {
            result = ParseField(statement[..assignIndex].Trim(), statement, startLine, docComments);
        }
        else if (parenIndex >= 0)
        {
            result = ParseMethod(statement, parenIndex, parent.TypeName, startLine, docComments, summary);
        }
        else
        {
            result = ParseField(statement, statement, startLine, docComments);
        }

        if (result is not null)
        {
            result.EndLine = endLine;
        }

        return result;
    }

    private static CodeElementNode? TryParseTypeDeclaration(string header, int startLine,
        Dictionary<int, string> docComments, CSharpSyntaxSummary summary)
    {
        // where 句の "where T : class" に引っかからないよう、先に切り落とす
        var whereIndex = header.IndexOf(" where ", StringComparison.Ordinal);
        var head = whereIndex >= 0 ? header[..whereIndex] : header;

        var colonIndex = FindTopLevelChar(head, ':');
        var declarationPart = colonIndex >= 0 ? head[..colonIndex] : head;
        var basePart = colonIndex >= 0 ? head[(colonIndex + 1)..] : string.Empty;

        var match = TypeKeywordRegex.Match(declarationPart);
        if (!match.Success)
        {
            return null;
        }

        var keyword = Regex.Replace(match.Value, @"\s+", " ");
        var kind = keyword switch
        {
            "class" or "record class" => keyword == "class" ? CodeElementKind.Class : CodeElementKind.Record,
            "record" or "record struct" => CodeElementKind.Record,
            "struct" => CodeElementKind.Struct,
            "interface" => CodeElementKind.Interface,
            "enum" => CodeElementKind.Enum,
            "delegate" => CodeElementKind.Delegate,
            _ => CodeElementKind.Class,
        };

        var after = declarationPart[(match.Index + match.Length)..].Trim();
        if (after.Length == 0)
        {
            return null;
        }

        string name;
        if (kind == CodeElementKind.Delegate)
        {
            // delegate void Handler(int x) → 戻り値の型を飛ばして名前を取る
            var parenIndex = FindTopLevelChar(after, '(');
            var beforeParen = parenIndex >= 0 ? after[..parenIndex] : after;
            var words = CodeMasker.SplitTopLevel(beforeParen, ' ');
            name = words.Count > 0 ? StripGenerics(words[^1]) : beforeParen.Trim();
        }
        else
        {
            var nameToken = after.Split([' ', '(', '{'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (nameToken is null)
            {
                return null;
            }

            name = StripGenerics(nameToken);
        }

        if (!IdentifierRegex.IsMatch(name))
        {
            return null;
        }

        var node = New(kind, name, header, startLine, docComments);
        node.Modifiers = ExtractModifiers(declarationPart);
        if (!string.IsNullOrWhiteSpace(basePart))
        {
            var bases = CodeMasker.SplitTopLevel(basePart, ',');
            node.BaseTypes = string.Join(", ", bases);
        }

        if (kind != CodeElementKind.Delegate)
        {
            summary.DeclaredTypeNames.Add(name);
        }

        return node;
    }

    private static CodeElementNode? ParseMethod(string header, int parenIndex, string enclosingTypeName,
        int startLine, Dictionary<int, string> docComments, CSharpSyntaxSummary summary)
    {
        var beforeParen = header[..parenIndex].TrimEnd();
        var nameToken = LastToken(beforeParen);
        var name = StripGenerics(nameToken);

        var kind = CodeElementKind.Method;
        if (!string.IsNullOrEmpty(enclosingTypeName)
            && string.Equals(name, enclosingTypeName, StringComparison.Ordinal))
        {
            kind = CodeElementKind.Constructor;
        }

        if (name == "this")
        {
            kind = CodeElementKind.Property;
            name = "this[]";
        }

        if (name == "Main")
        {
            summary.HasEntryPoint = true;
        }

        if (name != "this[]" && !IdentifierRegex.IsMatch(name))
        {
            return null;
        }

        var node = New(kind, name, header, startLine, docComments);
        node.Modifiers = ExtractModifiers(beforeParen);
        return node;
    }

    private static CodeElementNode? ParseProperty(string header, int startLine, Dictionary<int, string> docComments)
    {
        var name = StripGenerics(LastToken(header));
        if (!IdentifierRegex.IsMatch(name))
        {
            return null;
        }

        var node = New(CodeElementKind.Property, name, header, startLine, docComments);
        node.Modifiers = ExtractModifiers(header);
        return node;
    }

    private static CodeElementNode? ParseField(string declaration, string fullHeader, int startLine,
        Dictionary<int, string> docComments)
    {
        var name = StripGenerics(LastToken(declaration));
        if (!IdentifierRegex.IsMatch(name))
        {
            return null;
        }

        var node = New(CodeElementKind.Field, name, fullHeader, startLine, docComments);
        node.Modifiers = ExtractModifiers(declaration);
        return node;
    }

    private static void AddEnumMembers(CodeElementNode enumNode, string body, int startLine)
    {
        foreach (var part in CodeMasker.SplitTopLevel(body, ','))
        {
            var text = part.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            var name = text.Split('=', StringSplitOptions.TrimEntries)[0];
            name = name.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? name;
            if (!IdentifierRegex.IsMatch(name))
            {
                continue;
            }

            enumNode.Children.Add(new CodeElementNode
            {
                Kind = CodeElementKind.EnumMember,
                Name = name,
                Signature = text,
                StartLine = startLine,
                EndLine = startLine,
                Depth = enumNode.Depth + 1,
            });
        }
    }

    private static CodeElementNode New(CodeElementKind kind, string name, string signature, int startLine,
        Dictionary<int, string> docComments)
    {
        docComments.TryGetValue(startLine, out var doc);
        return new CodeElementNode
        {
            Kind = kind,
            Name = name,
            Signature = signature,
            StartLine = startLine,
            EndLine = startLine,
            DocComment = string.IsNullOrWhiteSpace(doc) ? null : doc,
        };
    }

    /// <summary>行番号 → その行の直前に書かれていた /// コメント本文。</summary>
    internal static Dictionary<int, string> CollectDocComments(string source)
    {
        var result = new Dictionary<int, string>();
        var lines = CodeMasker.SplitLines(source);
        var collected = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith("///", StringComparison.Ordinal))
            {
                var text = trimmed[3..].Trim();
                text = Regex.Replace(text, @"</?\w+[^>]*>", string.Empty).Trim();
                if (text.Length > 0)
                {
                    collected.Add(text);
                }

                continue;
            }

            if (trimmed.Length == 0 || trimmed.StartsWith('[') || trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                // 属性行・空行はコメントと宣言の間に挟まっても良い
                continue;
            }

            if (collected.Count > 0)
            {
                result[i + 1] = string.Join(" ", collected);
                collected.Clear();
            }
        }

        return result;
    }

    internal static string? ExtractModifiers(string declaration)
    {
        var words = declaration.Split([' '], StringSplitOptions.RemoveEmptyEntries);
        var found = new List<string>();
        foreach (var word in words)
        {
            // 先頭から続く限り修飾子として拾い、修飾子でない語が出たら打ち切る
            if (!ModifierKeywords.Contains(word, StringComparer.Ordinal))
            {
                break;
            }

            found.Add(word);
        }

        return found.Count == 0 ? null : string.Join(" ", found);
    }

    internal static string StripGenerics(string token)
    {
        var index = token.IndexOf('<');
        var text = index < 0 ? token : token[..index];
        return text.TrimEnd('?', '*', '&', ' ');
    }

    private static string LastToken(string text)
    {
        var parts = CodeMasker.SplitTopLevel(text, ' ');
        return parts.Count == 0 ? text.Trim() : parts[^1];
    }

    /// <summary>入れ子の外側にある文字の位置。見つからなければ -1。</summary>
    internal static int FindTopLevelChar(string text, char target)
    {
        var angle = 0;
        var paren = 0;
        var bracket = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            // 判定を先に行う。括弧そのものを探すときに、自分の分を数えてしまわないようにする
            if (c == target && angle == 0 && paren == 0 && bracket == 0)
            {
                // ':' は名前空間修飾（A::B）と紛れるので、前後が : のときは飛ばす
                if (target == ':' && i + 1 < text.Length && text[i + 1] == ':')
                {
                    i++;
                    continue;
                }

                if (target != ':' || i == 0 || text[i - 1] != ':')
                {
                    return i;
                }
            }

            switch (c)
            {
                case '<':
                    // ジェネリックの < だけを数える（比較演算子は宣言部にはほぼ出てこない）
                    angle++;
                    break;
                case '>':
                    if (angle > 0)
                    {
                        angle--;
                    }

                    break;
                case '(': paren++; break;
                case ')': if (paren > 0) { paren--; } break;
                case '[': bracket++; break;
                case ']': if (bracket > 0) { bracket--; } break;
            }
        }

        return -1;
    }

    /// <summary>代入の = の位置（== / =&gt; / &lt;= / &gt;= / != は除く）。</summary>
    internal static int FindAssignmentIndex(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '=')
            {
                continue;
            }

            if (i + 1 < text.Length && (text[i + 1] == '=' || text[i + 1] == '>'))
            {
                i++;
                continue;
            }

            if (i > 0 && text[i - 1] is '=' or '!' or '<' or '>' or '+' or '-' or '*' or '/' or '%' or '&' or '|' or '^')
            {
                continue;
            }

            return i;
        }

        return -1;
    }
}
