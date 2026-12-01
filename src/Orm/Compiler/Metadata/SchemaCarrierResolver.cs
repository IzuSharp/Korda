using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Compiler.Metadata;

// Bind the qualified carrier from the defining model's assembly references. A consumer's
// aliases or its own similarly named type cannot change an already compiled property.
internal sealed class SchemaCarrierResolver(CSharpCompilation compilation, IAssemblySymbol owner)
{
    internal ITypeSymbol Resolve(string declaration)
    {
        var syntax = SyntaxFactory.ParseTypeName(declaration);
        if (syntax.ContainsDiagnostics) throw CompiledSchemaReader.Invalid("Invalid generated carrier declaration.");
        return Resolve(syntax);
    }

    private ITypeSymbol Resolve(TypeSyntax type)
    {
        switch (type)
        {
            case NullableTypeSyntax nullable:
                var element = Resolve(nullable.ElementType);
                var lifted = element.IsValueType ? compilation.GetSpecialType(SpecialType.System_Nullable_T).Construct(element) : element;
                return lifted.WithNullableAnnotation(NullableAnnotation.Annotated);
            case ArrayTypeSyntax array:
                var inner = Resolve(array.ElementType);
                foreach (var rank in array.RankSpecifiers.Reverse()) inner = compilation.CreateArrayTypeSymbol(inner, rank.Rank);
                return inner;
            case NameSyntax name:
                return Named(name);
            default:
                throw CompiledSchemaReader.Invalid("A fully qualified schema carrier is required.");
        }
    }

    private INamedTypeSymbol Named(NameSyntax syntax)
    {
        var names = new List<SimpleNameSyntax>();
        Flatten(syntax, names);
        var owners = owner.Modules.SelectMany(m => m.ReferencedAssemblySymbols).Prepend(owner).Distinct<IAssemblySymbol>(SymbolEqualityComparer.Default);
        for (int index = 0; index < names.Count; index++)
        {
            if (names.Take(index).Any(n => n.Arity != 0)) break;
            var head = names[index];
            var metadataName = string.Join('.', names.Take(index + 1).Select(n => n.Identifier.ValueText));
            if (head.Arity > 0) metadataName += "`" + head.Arity;
            var found = owners.Select(a => a.GetTypeByMetadataName(metadataName) ?? a.ResolveForwardedType(metadataName))
                .OfType<INamedTypeSymbol>().Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToArray();
            if (found.Length > 1) throw CompiledSchemaReader.Invalid("Ambiguous generated carrier " + metadataName);
            if (found.Length == 0) continue;
            var current = Close(found[0], head);
            for (int nested = index + 1; nested < names.Count; nested++)
            {
                var name = names[nested];
                var nestedTypes = current.GetTypeMembers(name.Identifier.ValueText, name.Arity);
                if (nestedTypes.Length != 1) throw CompiledSchemaReader.Invalid("Missing nested carrier " + name.Identifier.ValueText);
                current = Close(nestedTypes[0], name);
            }
            return current.WithNullableAnnotation(NullableAnnotation.NotAnnotated) as INamedTypeSymbol ?? current;
        }
        throw CompiledSchemaReader.Invalid("Unknown generated carrier " + syntax);
    }

    private INamedTypeSymbol Close(INamedTypeSymbol type, SimpleNameSyntax name) => name is GenericNameSyntax generic
        ? type.Construct([.. generic.TypeArgumentList.Arguments.Select(Resolve)]) : type;

    private static void Flatten(NameSyntax name, List<SimpleNameSyntax> parts)
    {
        switch (name)
        {
            case QualifiedNameSyntax qualified:
                Flatten(qualified.Left, parts);
                parts.Add(qualified.Right);
                break;
            case AliasQualifiedNameSyntax { Alias.Identifier.ValueText: "global" } global:
                parts.Add(global.Name);
                break;
            case SimpleNameSyntax simple:
                parts.Add(simple);
                break;
            default:
                throw CompiledSchemaReader.Invalid("Unexpected alias in a generated schema carrier.");
        }
    }
}
