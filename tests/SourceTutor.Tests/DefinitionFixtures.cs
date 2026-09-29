namespace SourceTutor.Tests;

/// <summary>
/// Microsoft 公式ドキュメントの実物から切り出した抜粋。
/// 通信に頼らずに解析を確かめるため、実際の書式をそのまま残している。
/// </summary>
internal static class DefinitionFixtures
{
    /// <summary>keywords/index.md の抜粋（dotnet/docs）。</summary>
    public const string KeywordsMarkdown = """
        ---
        description: "C# Keywords: Find the reference material for the predefined keywords and contextual keywords defined in the C# language."
        title: "C# Keywords and contextual keywords"
        ms.date: 06/05/2026
        f1_keywords:
          - "cs.keywords"
        ---
        # C# keywords

        Keywords are predefined, reserved identifiers that have special meanings to the compiler.

        :::row:::
            :::column:::
                [`abstract`](abstract.md)
                [`as`](../operators/type-testing-and-cast.md#the-as-operator)
                [`class`](class.md)
                [`const`](const.md)
                [`static`](static.md)
            :::column-end:::
            :::column:::
                [`readonly`](readonly.md)
                [`sealed`](sealed.md)
                [`void`](../builtin-types/void.md)
            :::column-end:::
        :::row-end:::

        ## Contextual keywords

        A contextual keyword provides a specific meaning in the code, but it isn't a reserved word in C#. Some contextual keywords, such as `partial` and `where`, have special meanings in two or more contexts.

        :::row:::
            :::column:::
                [`async`](async.md)
                [`await`](../operators/await.md)
                [`field`](field.md)
                [`partial` (type)](partial-type.md)
                [`partial` (member)](partial-member.md)
            :::column-end:::
            :::column:::
                [`record`](record.md)
                [`required`](required.md)
                [`when` (filter condition)](when.md)
                [`where` (generic type constraint)](where-generic-type-constraint.md)
                [`where` (query clause)](where-clause.md)
            :::column-end:::
        :::row-end:::
        """;

    /// <summary>operators/index.md の抜粋（dotnet/docs）。HTML 実体参照を含む行も残してある。</summary>
    public const string OperatorsMarkdown = """
        ---
        title: "C# operators and expressions"
        ms.date: 01/20/2026
        ---
        # C# operators and expressions

        ## Operator precedence

        | Operators | Category or name |
        | --------- | ---------------- |
        | [`x.y`](member-access-operators.md#member-access-expression-), [`x?.y`](member-access-operators.md#null-conditional-operators--and-), [`nameof`](nameof.md) | Primary |
        | [<code>&#43;x</code>](arithmetic-operators.md#unary-plus-and-minus-operators), [<code>&#33;x</code>](boolean-logical-operators.md#logical-negation-operator-), [`await`](await.md) | Unary |
        | [`x * y`](arithmetic-operators.md#multiplication-operator-), [`x / y`](arithmetic-operators.md#division-operator-) | Multiplicative |
        | [`switch`](switch-expression.md), [`with`](with-expression.md) | `switch` and `with` expressions |
        """;

    /// <summary>Language-Version-History.md の抜粋（dotnet/csharplang）。</summary>
    public const string VersionHistoryMarkdown = """
        Features Added in C# Language Versions
        ====================

        # C# 14.0 - .NET 10 and Visual Studio 2026 version 18.0
        - [Extension methods and properties](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-14.0/extensions.md): allows extending an existing type with instance or static methods and properties.
        - [`field` keyword in properties](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-14.0/field-keyword.md): `field` allows access to the property's backing field without having to declare it.

        # C# 11.0 - .NET 7 and Visual Studio 2022 version 17.4
        - [Raw string literals](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-11.0/raw-string-literal.md): a new format for string literals.
        - [`required` members](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-11.0/required-members.md): requires the initialization of `required` members.

        # [C# 7.0](https://blogs.msdn.microsoft.com/dotnet/2017/03/09/new-features-in-c-7-0/) - Visual Studio 2017
        - [Out variables](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-7.0/out-var.md): declare `out` variables inline.
        """;
}
