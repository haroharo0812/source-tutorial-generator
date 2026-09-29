using SourceTutor.Core.Models;

namespace SourceTutor.Core.Generation;

/// <summary>
/// 「このファイルは Visual Studio のどの項目テンプレートで追加するか」を決める。
/// 判定表はデータベース（m_item_template）に持ち、合致するものが無いときだけ既定値を使う。
/// </summary>
public sealed class ItemTemplateResolver
{
    private readonly List<ItemTemplateRule> _rules;

    public ItemTemplateResolver(IEnumerable<ItemTemplateRule>? rules = null)
    {
        _rules = (rules ?? Array.Empty<ItemTemplateRule>()).OrderBy(r => r.Priority).ToList();
    }

    public ItemTemplateRule Resolve(SourceFileRecord file)
    {
        // 1) ファイル名での一致（Program.cs など個別指定）
        var byFileName = _rules.FirstOrDefault(r =>
            r.MatchKind.Equals("filename", StringComparison.OrdinalIgnoreCase)
            && r.MatchValue.Equals(file.FileName, StringComparison.OrdinalIgnoreCase));
        if (byFileName is not null)
        {
            return byFileName;
        }

        // 2) 役割での一致（フォーム・ユーザーコントロールなど）
        var roleKey = file.Role.ToString();
        var byRole = _rules.FirstOrDefault(r =>
            r.MatchKind.Equals("role", StringComparison.OrdinalIgnoreCase)
            && r.MatchValue.Equals(roleKey, StringComparison.OrdinalIgnoreCase));
        if (byRole is not null)
        {
            return byRole;
        }

        if (file.Role == FileRole.Source && HasOnlyInterfaces(file))
        {
            var byInterface = _rules.FirstOrDefault(r =>
                r.MatchKind.Equals("role", StringComparison.OrdinalIgnoreCase)
                && r.MatchValue.Equals("Interface", StringComparison.OrdinalIgnoreCase));
            if (byInterface is not null)
            {
                return byInterface;
            }
        }

        // 3) 拡張子での一致
        var byExtension = _rules.FirstOrDefault(r =>
            r.MatchKind.Equals("extension", StringComparison.OrdinalIgnoreCase)
            && r.MatchValue.Equals(file.Extension, StringComparison.OrdinalIgnoreCase));
        if (byExtension is not null)
        {
            return byExtension;
        }

        return Fallback(file);
    }

    private static bool HasOnlyInterfaces(SourceFileRecord file) =>
        file.TypeDeclarations.Any()
        && file.TypeDeclarations.All(e => e.Kind == CodeElementKind.Interface);

    /// <summary>判定表に無かったときの既定値。</summary>
    internal static ItemTemplateRule Fallback(SourceFileRecord file) => file.Language switch
    {
        LanguageKind.CSharp => new ItemTemplateRule
        {
            MatchKind = "fallback",
            MatchValue = file.Extension,
            Language = "CSharp",
            TemplateName = "クラス",
            DialogPath = "[C#] > [コード] > [クラス]",
            Remarks = "ファイル名を「クラス名.cs」にすると、クラス名が自動で入る。",
        },
        _ => new ItemTemplateRule
        {
            MatchKind = "fallback",
            MatchValue = file.Extension,
            Language = file.Language.ToString(),
            TemplateName = "テキスト ファイル",
            DialogPath = "[全般] > [テキスト ファイル]",
            Remarks = $"[名前] に拡張子 {file.Extension} まで含めて入力する。",
        },
    };
}
