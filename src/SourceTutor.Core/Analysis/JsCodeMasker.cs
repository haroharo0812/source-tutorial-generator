using System.Text;

namespace SourceTutor.Core.Analysis;

/// <summary>
/// JavaScript / TypeScript のコメントと文字列を空白に置き換える。
/// 文字数と改行位置は変えないので、行番号がずれない（C# 用の <see cref="CodeMasker"/> と同じ考え方）。
///
/// JavaScript には C# に無いものが 3 つある。
///   ・テンプレートリテラル（`...${式}...`）… 中の ${ } は式なので、そこだけは残す
///   ・正規表現リテラル（/ab+c/i）… 中の " や { を数えないように落とす
///   ・JSX（&lt;div&gt;テキスト&lt;/div&gt;）… タグの中身は式ではないが、括弧の対応は壊さないのでそのまま残す
/// </summary>
public static class JsCodeMasker
{
    public static string Mask(string source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return string.Empty;
        }

        var buffer = new StringBuilder(source.Length);
        var i = 0;

        // テンプレートリテラルの入れ子（`a${ `b` }c`）を数える
        var templateDepth = 0;
        var braceDepthInTemplate = new Stack<int>();
        var braceDepth = 0;

        while (i < source.Length)
        {
            var c = source[i];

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

            // 正規表現リテラル（直前の文字から「割り算ではない」と判断できるときだけ）
            if (c == '/' && IsRegexStart(buffer))
            {
                var end = SkipRegex(source, i);
                if (end > i)
                {
                    for (var k = i; k < end; k++)
                    {
                        buffer.Append(source[k] is '\n' or '\r' ? source[k] : ' ');
                    }

                    i = end;
                    continue;
                }
            }

            // ' と " の文字列
            if (c is '\'' or '"')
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

                    // 行をまたぐ壊れた文字列でも、改行はそのまま残して位置をずらさない
                    buffer.Append(source[i] is '\n' or '\r' ? source[i] : ' ');
                    i++;
                }

                if (i < source.Length)
                {
                    buffer.Append(' ');
                    i++;
                }

                continue;
            }

            // テンプレートリテラルの始まり
            // （閉じる方の ` は下の「テンプレートの中」で処理する。ここで拾うと入れ子と誤認する）
            if (c == '`' && templateDepth == 0)
            {
                templateDepth++;
                buffer.Append(' ');
                i++;
                continue;
            }

            if (templateDepth > 0)
            {
                // ${ の中だけは式なので、ふつうに処理させる
                if (c == '$' && i + 1 < source.Length && source[i + 1] == '{')
                {
                    braceDepthInTemplate.Push(braceDepth);
                    buffer.Append(" {");
                    braceDepth++;
                    i += 2;
                    templateDepth--;   // 式の中ではテンプレート扱いを一時解除
                    continue;
                }

                if (c == '\\' && i + 1 < source.Length)
                {
                    buffer.Append("  ");
                    i += 2;
                    continue;
                }

                if (c == '`')
                {
                    templateDepth--;
                    buffer.Append(' ');
                    i++;
                    continue;
                }

                buffer.Append(c is '\n' or '\r' ? c : ' ');
                i++;
                continue;
            }

            if (c == '{')
            {
                braceDepth++;
            }
            else if (c == '}')
            {
                braceDepth--;
                if (braceDepthInTemplate.Count > 0 && braceDepthInTemplate.Peek() == braceDepth)
                {
                    // ${ } が閉じたので、またテンプレートリテラルの中に戻る
                    braceDepthInTemplate.Pop();
                    templateDepth++;
                }
            }

            buffer.Append(c);
            i++;
        }

        return buffer.ToString();
    }

    /// <summary>直前の意味のある文字から、この / が正規表現の始まりかどうかを判断する。</summary>
    private static bool IsRegexStart(StringBuilder written)
    {
        for (var i = written.Length - 1; i >= 0; i--)
        {
            var c = written[i];
            if (char.IsWhiteSpace(c))
            {
                continue;
            }

            // 値の後ろなら割り算、そうでなければ正規表現
            if (char.IsLetterOrDigit(c) || c is '_' or '$' or ')' or ']' or '.')
            {
                // return / typeof などのキーワードの直後は正規表現
                return EndsWithKeyword(written, i);
            }

            return true;
        }

        return true;
    }

    private static readonly string[] RegexPrecedingKeywords =
        ["return", "typeof", "instanceof", "in", "of", "case", "delete", "void", "yield", "await", "new", "do", "else"];

    private static bool EndsWithKeyword(StringBuilder written, int lastIndex)
    {
        var end = lastIndex + 1;
        var start = end;
        while (start > 0 && (char.IsLetterOrDigit(written[start - 1]) || written[start - 1] is '_' or '$'))
        {
            start--;
        }

        if (start == end)
        {
            return false;
        }

        var word = written.ToString(start, end - start);
        return RegexPrecedingKeywords.Contains(word, StringComparer.Ordinal);
    }

    /// <summary>正規表現リテラルの終わりの次の位置を返す。見つからなければ開始位置をそのまま返す。</summary>
    private static int SkipRegex(string source, int start)
    {
        var i = start + 1;
        var inClass = false;

        while (i < source.Length)
        {
            var c = source[i];
            if (c is '\n' or '\r')
            {
                return start;   // 1 行で閉じていない＝正規表現ではなかった
            }

            if (c == '\\')
            {
                i += 2;
                continue;
            }

            if (c == '[')
            {
                inClass = true;
            }
            else if (c == ']')
            {
                inClass = false;
            }
            else if (c == '/' && !inClass)
            {
                i++;

                // 末尾のフラグ（gimsuy）も一緒に飛ばす
                while (i < source.Length && char.IsLetter(source[i]))
                {
                    i++;
                }

                return i;
            }

            i++;
        }

        return start;
    }
}
