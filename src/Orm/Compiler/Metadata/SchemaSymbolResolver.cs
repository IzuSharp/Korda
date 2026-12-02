using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Korda.Orm.Generation.Model;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Korda.Orm.Compiler.Metadata;

internal static class SchemaSymbolResolver
{
    internal static (ImmutableDictionary<ISymbol, SchemaId>, string, ImmutableDictionary<SchemaId, SchemaTablePlan>) Resolve(CSharpCompilation compilation,
        IAssemblySymbol owner, IAssemblySymbol contracts, SchemaSnapshot snapshot)
    {
        SchemaPlan plan;
        try { plan = SchemaPlanBuilder.Build(snapshot); }
        catch (InvalidOperationException e) { throw CompiledSchemaReader.Invalid("Invalid schema binding: " + e.Message); }
        var types = new SchemaCarrierResolver(compilation, owner);
        var signatures = new List<(string Id, string Name, string Type)>();
        var members = ImmutableDictionary.CreateBuilder<ISymbol, SchemaId>(SymbolEqualityComparer.Default);
        string ns = plan.Namespace.Replace("@", "", StringComparison.Ordinal);
        var tables = owner.GetTypeByMetadataName(ns + ".Tables");
        if (tables is not { IsStatic: true, DeclaredAccessibility: Accessibility.Public, Arity: 0, TypeKind: TypeKind.Class })
            throw CompiledSchemaReader.Invalid("Missing public static Tables in " + ns);
        var tableType = contracts.GetTypeByMetadataName("Korda.Orm.Table");
        var fieldType = contracts.GetTypeByMetadataName("Korda.Orm.Field`1");
        if (tableType is null || fieldType is null) throw CompiledSchemaReader.Invalid("Missing field/table contract.");

        foreach (var table in plan.Tables)
        {
            string name = table.Name.TrimStart('@');
            var wrapper = owner.GetTypeByMetadataName(ns + ".TableRefs." + name);
            if (wrapper is not { IsStatic: false, IsSealed: true, DeclaredAccessibility: Accessibility.Public, Arity: 0, TypeKind: TypeKind.Class })
                throw CompiledSchemaReader.Invalid("Invalid generated table wrapper " + name);
            Property(tables, name, wrapper, true, table.Relation.Id);
            Property(wrapper, "Table", tableType, false, table.Relation.Id);
            var alias = wrapper.GetMembers("As").OfType<IMethodSymbol>().Where(method =>
                method.DeclaredAccessibility == Accessibility.Public && !method.IsStatic && method.Arity == 0 &&
                method.RefKind == RefKind.None && method.Parameters is [{ RefKind: RefKind.None, Type.SpecialType: SpecialType.System_String }] &&
                SymbolEqualityComparer.Default.Equals(method.ReturnType, wrapper)).ToArray();
            if (alias.Length != 1) throw CompiledSchemaReader.Invalid("Invalid As signature on " + name);
            Add(alias[0], wrapper, table.Relation.Id);
            foreach (var column in table.Columns)
            {
                var carrier = types.Resolve(column.Carrier);
                var property = Property(wrapper, column.Name.TrimStart('@'), fieldType.Construct(carrier), false, column.Column.Id);
                var actual = ((INamedTypeSymbol)property.Type).TypeArguments[0];
                if (!SymbolEqualityComparer.IncludeNullability.Equals(actual, carrier))
                    throw SchemaDiagnosticSource.Invalid("Invalid generated column nullability on " + property.Name, wrapper, property.Name);
            }
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var entry in signatures.OrderBy(e => e.Id, StringComparer.Ordinal).ThenBy(e => e.Name, StringComparer.Ordinal))
        {
            Append(entry.Id);
            Append(entry.Name);
            Append(entry.Type);
        }
        return (members.ToImmutable(), Convert.ToHexStringLower(hash.GetHashAndReset()), plan.Tables.ToImmutableDictionary(t => t.Relation.Id));

        void Append(string value)
        {
            byte[] text = Encoding.UTF8.GetBytes(value);
            Span<byte> length = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(length, text.Length);
            hash.AppendData(length);
            hash.AppendData(text);
        }

        void Add(ISymbol symbol, ITypeSymbol type, SchemaId id)
        {
            members.Add(symbol, id);
            signatures.Add((id.Value, symbol.GetDocumentationCommentId()!,
                ClrIdentityBuilder.FromSymbol(type, compilation).CanonicalName));
        }

        IPropertySymbol Property(INamedTypeSymbol declaring, string name, INamedTypeSymbol type, bool isStatic, SchemaId id)
        {
            var properties = declaring.GetMembers(name).OfType<IPropertySymbol>().ToArray();
            if (properties is not [var property] || property.IsStatic != isStatic || property.RefKind != RefKind.None ||
                property.DeclaredAccessibility != Accessibility.Public || property.GetMethod?.DeclaredAccessibility != Accessibility.Public ||
                property.SetMethod is not null || !property.Parameters.IsEmpty || !SymbolEqualityComparer.Default.Equals(type, property.Type))
                throw SchemaDiagnosticSource.Invalid("Invalid generated property " + declaring.MetadataName + "." + name, declaring, name);
            Add(property, type, id);
            return property;
        }
    }
}
