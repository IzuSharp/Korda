using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class StructuralJoinCases
{
    internal static void VerifySchemaFields(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles) =>
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.Select(Sql.Field(left.Column("id", SqlTypes.Int32), new Field<int>[] { Sql.Zero(), Sql.One() })).From(left)),
            Case((left, right) => Sql.Select(Sql.Field(left.Column("id", SqlTypes.Int32))).From(left)),
            Case((left, right) => Sql.Select(Sql.Field<int>(Sql.Name("id"), new IField[] {
                Sql.Field(Sql.Name("left_rows", "id"), new IField[] { left.Column("id", SqlTypes.Int32), right.Column("id", SqlTypes.Int32) }) })).From(left)),
            Case((left, right) => Sql.Select(Sql.Field(Sql.Name("id"), SqlTypes.Int32,
                new IField[] { left.Column("value", SqlTypes.Text), left.Column("id", SqlTypes.Int32) })).From(left)),
            Case((left, right) => Sql.Select(Sql.Field(Sql.Name("id"), SqlTypes.Int32, Sql.Comment("stored value"),
                new IField[] { left.Column("id", SqlTypes.Int32) })).From(left)),
        ], "metadata.scope-field");
}
