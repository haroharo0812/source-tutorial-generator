using System.Text;

namespace SourceTutor.Core.Analysis;

/// <summary>
/// コメントと文字列リテラルを空白に置き換えたテキストを作る。
/// 文字数と改行位置は元のまま保つので、行番号や列位置がずれない。
/// 「文字列の中の { をブロックの開始と誤認する」といった事故を防ぐための下準備。
/// </summary>
public static class CodeMasker
{
    /// <summary>C# 用のマスク処理。</summary>
    public static string MaskCSharp(string source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return string.Empty;
        }

        var buffer = new StringBuilder(source.Length);
        var i = 0;
        var atLineStart = true;

        while (i < source.Length)
        {
            var c = source[i];

            // 行頭の #if / #region などのプリプロセッサ行はまるごと落とす
            if (atLineStart && c == '#')
            {
                while (i < source.Length && source[i] != '\n')
                {
                    buffer.Append(source[i] == '\r' ? '\r' : ' ');
                    i++;
                }

                continue;
            }

            if (c is not (' ' or '\t'))
            {
                atLineStart = c is '\n' or '\r';
            }

            // 行コメント
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                while (i < source.Length && source[i] != '\n')
                {
                    buffer.Append(source[i] == '\r' ? '\r' : ' ');
                    i++;
                }

                continue;
            }

            // ブロックコメント
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                buffer.Append("  ");
                i += 2;
                while (i < source.Length && !(source[i] == '*' && i + 1 < source.Length && source[i + 1] == '/'))
                {
                    buffer.Append(source[i] is '\n' or '\r' ? source[i] : ' ');
                    i++;
                }

                if (i < source.Length)
                {
                    buffer.Append("  ");
                    i += 2;
                }

                continue;
            }

            // 補間文字列 $"..." / $@"..." / @$"..." / $$"""..."""。
            // 穴 {…} の中に "" や "s" のような別の文字列があるので、ふつうの文字列として読むと
            // 穴の中の " を閉じと取り違え、そこから後ろの文字列と波かっこの対応が全部ずれる
            if (IsInterpolatedStart(source, i))
            {
                var end = SkipInterpolated(source, i);
                AppendMasked(buffer, source, i, end);
                i = end;
                continue;
            }

            // 逐語的文字列 @"..."（"" で " を表す）
            if (c == '@' && i + 1 < source.Length && source[i + 1] == '"')
            {
                buffer.Append("  ");
                i += 2;
                while (i < source.Length)
                {
                    if (source[i] == '"')
                    {
                        if (i + 1 < source.Length && source[i + 1] == '"')
                        {
                            buffer.Append("  ");
                            i += 2;
                            continue;
                        }

                        buffer.Append(' ');
                        i++;
                        break;
                    }

                    buffer.Append(source[i] is '\n' or '\r' ? source[i] : ' ');
                    i++;
                }

                continue;
            }

            // 生文字列リテラル """..."""
            if (c == '"' && i + 2 < source.Length && source[i + 1] == '"' && source[i + 2] == '"')
            {
                var quoteCount = 0;
                while (i + quoteCount < source.Length && source[i + quoteCount] == '"')
                {
                    quoteCount++;
                }

                buffer.Append(new string(' ', quoteCount));
                i += quoteCount;

                while (i < source.Length)
                {
                    if (source[i] == '"')
                    {
                        var run = 0;
                        while (i + run < source.Length && source[i + run] == '"')
                        {
                            run++;
                        }

                        buffer.Append(new string(' ', run));
                        i += run;
                        if (run >= quoteCount)
                        {
                            break;
                        }

                        continue;
                    }

                    buffer.Append(source[i] is '\n' or '\r' ? source[i] : ' ');
                    i++;
                }

                continue;
            }

            // ふつうの文字列と文字リテラル（$"..." もここで処理する）
            if (c is '"' or '\'')
            {
                var quote = c;
                buffer.Append(' ');
                i++;
                while (i < source.Length && source[i] != quote)
                {
                    if (source[i] == '\\' && i + 1 < source.Length)
                    {
                        buffer.Append("  ");
                        i += 2;
                        continue;
                    }

                    if (source[i] is '\n' or '\r')
                    {
                        // 閉じていない文字列。行末で打ち切る
                        break;
                    }

                    buffer.Append(' ');
                    i++;
                }

                if (i < source.Length && source[i] == quote)
                {
                    buffer.Append(' ');
                    i++;
                }

                continue;
            }

            buffer.Append(c);
            if (c == '\n')
            {
                atLineStart = true;
            }

            i++;
        }

        return buffer.ToString();
    }

    /// <summary>位置 i から補間文字列（$ を 1 個以上、@ は前後どちらでも可、続いて "）が始まるか。</summary>
    private static bool IsInterpolatedStart(string s, int i)
    {
        var j = i;
        if (j < s.Length && s[j] == '@')
        {
            j++;
        }

        if (j >= s.Length || s[j] != '$')
        {
            return false;
        }

        while (j < s.Length && s[j] == '$')
        {
            j++;
        }

        if (j < s.Length && s[j] == '@' && s[i] != '@')
        {
            j++;
        }

        return j < s.Length && s[j] == '"';
    }

    /// <summary>補間文字列を読み飛ばし、閉じた直後の位置を返す。穴の中の文字列・入れ子の補間文字列も読む。</summary>
    private static int SkipInterpolated(string s, int i)
    {
        var verbatim = false;
        var dollars = 0;
        while (i < s.Length && s[i] is '$' or '@')
        {
            if (s[i] == '@')
            {
                verbatim = true;
            }
            else
            {
                dollars++;
            }

            i++;
        }

        var quotes = 0;
        while (i + quotes < s.Length && s[i + quotes] == '"')
        {
            quotes++;
        }

        // 生の補間文字列 $"""…"""（$ の数だけ { が並ぶと穴になる）
        if (quotes >= 3)
        {
            i += quotes;
            while (i < s.Length)
            {
                if (s[i] == '"')
                {
                    var run = 0;
                    while (i + run < s.Length && s[i + run] == '"')
                    {
                        run++;
                    }

                    i += run;
                    if (run >= quotes)
                    {
                        return i;
                    }

                    continue;
                }

                if (s[i] == '{')
                {
                    var run = 0;
                    while (i + run < s.Length && s[i + run] == '{')
                    {
                        run++;
                    }

                    i += run;
                    if (run >= dollars)
                    {
                        i = SkipHole(s, i, dollars);
                    }

                    continue;
                }

                i++;
            }

            return i;
        }

        i++; // 開きの "
        while (i < s.Length)
        {
            var c = s[i];
            if (c == '"')
            {
                if (verbatim && i + 1 < s.Length && s[i + 1] == '"')
                {
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            if (!verbatim && c == '\\' && i + 1 < s.Length)
            {
                i += 2;
                continue;
            }

            if (!verbatim && c is '\n' or '\r')
            {
                // 閉じていない文字列。行末で打ち切る
                return i;
            }

            if (c == '{')
            {
                if (i + 1 < s.Length && s[i + 1] == '{')
                {
                    i += 2; // {{ は波かっこそのもの
                    continue;
                }

                i = SkipHole(s, i + 1, 1);
                continue;
            }

            i++;
        }

        return i;
    }

    /// <summary>補間の穴 {…} の中身を読み飛ばし、閉じの } の直後を返す（i は開きの直後）。</summary>
    private static int SkipHole(string s, int i, int closeCount)
    {
        var depth = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (IsInterpolatedStart(s, i))
            {
                i = SkipInterpolated(s, i);
                continue;
            }

            if (c == '@' && i + 1 < s.Length && s[i + 1] == '"')
            {
                i += 2;
                while (i < s.Length)
                {
                    if (s[i] == '"')
                    {
                        if (i + 1 < s.Length && s[i + 1] == '"')
                        {
                            i += 2;
                            continue;
                        }

                        i++;
                        break;
                    }

                    i++;
                }

                continue;
            }

            if (c is '"' or '\'')
            {
                i++;
                while (i < s.Length && s[i] != c && s[i] is not ('\n' or '\r'))
                {
                    i += s[i] == '\\' ? 2 : 1;
                }

                if (i < s.Length && s[i] == c)
                {
                    i++;
                }

                continue;
            }

            if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                if (depth == 0)
                {
                    var run = 0;
                    while (run < closeCount && i + run < s.Length && s[i + run] == '}')
                    {
                        run++;
                    }

                    return i + Math.Max(run, 1);
                }

                depth--;
            }

            i++;
        }

        return i;
    }

    /// <summary>[start, end) を空白に置き換えて書き足す（改行は残す）。</summary>
    private static void AppendMasked(StringBuilder buffer, string source, int start, int end)
    {
        for (var k = start; k < end && k < source.Length; k++)
        {
            buffer.Append(source[k] is '\n' or '\r' ? source[k] : ' ');
        }
    }

    /// <summary>SQL 用のマスク処理（-- コメント、/* */ コメント、'文字列'）。</summary>
    public static string MaskSql(string source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return string.Empty;
        }

        var buffer = new StringBuilder(source.Length);
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];

            if (c == '-' && i + 1 < source.Length && source[i + 1] == '-')
            {
                while (i < source.Length && source[i] != '\n')
                {
                    buffer.Append(source[i] == '\r' ? '\r' : ' ');
                    i++;
                }

                continue;
            }

            if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                buffer.Append("  ");
                i += 2;
                while (i < source.Length && !(source[i] == '*' && i + 1 < source.Length && source[i + 1] == '/'))
                {
                    buffer.Append(source[i] is '\n' or '\r' ? source[i] : ' ');
                    i++;
                }

                if (i < source.Length)
                {
                    buffer.Append("  ");
                    i += 2;
                }

                continue;
            }

            if (c == '\'')
            {
                buffer.Append(' ');
                i++;
                while (i < source.Length)
                {
                    if (source[i] == '\'')
                    {
                        if (i + 1 < source.Length && source[i + 1] == '\'')
                        {
                            buffer.Append("  ");
                            i += 2;
                            continue;
                        }

                        buffer.Append(' ');
                        i++;
                        break;
                    }

                    buffer.Append(source[i] is '\n' or '\r' ? source[i] : ' ');
                    i++;
                }

                continue;
            }

            buffer.Append(c);
            i++;
        }

        return buffer.ToString();
    }

    /// <summary>&lt;&gt; () [] の入れ子を数えながら、一番外側の区切り文字だけで分割する。</summary>
    public static List<string> SplitTopLevel(string text, char separator)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            return result;
        }

        var angle = 0;
        var paren = 0;
        var bracket = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            switch (c)
            {
                case '<': angle++; break;
                case '>': if (angle > 0) { angle--; } break;
                case '(': paren++; break;
                case ')': if (paren > 0) { paren--; } break;
                case '[': bracket++; break;
                case ']': if (bracket > 0) { bracket--; } break;
            }

            if (c == separator && angle == 0 && paren == 0 && bracket == 0)
            {
                result.Add(text[start..i].Trim());
                start = i + 1;
            }
        }

        result.Add(text[start..].Trim());
        result.RemoveAll(string.IsNullOrEmpty);
        return result;
    }

    /// <summary>行に分解する（改行コードは CRLF / LF / CR のいずれでも良い）。</summary>
    public static string[] SplitLines(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
}
