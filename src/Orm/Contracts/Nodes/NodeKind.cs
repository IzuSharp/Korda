namespace Korda.Orm;

internal enum NodeKind
{
    JoinedRelation = 200, TableProjection = 201,
    AggregateCall = 0, Alias, Arithmetic, ArrayContains, ArrayElement, Between, Case, Cast, Column, Compare,
    CteDefinition, CteReference, DdlCommand, Delete, DerivedTable, Excluded, Exists, Function, Grouping, In,
    InSubquery, Insert, Join, JsonConstruction, JsonExists, JsonPath, JsonTable, JsonText, JsonValue,
    Junction, Like, Literal, Merge, NamedFunction, NamedWindow, NestedMultiset, NestedOptionalRow, NestedRow,
    Not, NullTest, Nullability, Over, Parameter, Predicate, QuantifiedComparison, RangeContains,
    RelationDecoration, ReturningProjection, RowCompare, RowIn, RowNullTest, RowValue, SQLLambda,
    ScalarSubquery, Seek, Select, SequenceValue, Set, SqlVariable, StatementSequence, Table, TableFunction,
    Truth, UdtConstructor, UdtMember, Update, Window, WindowCall, XmlConstruction, XmlTable,
    ControlStatement, StatementBlock, KeyedMerge, Default, TryCast, SqlFragment, QualifiedAsterisk, NoCondition, SqlFragmentTable, Collated, DomainValue, DataChangeDelta, SqlFragmentQuery, SqlPartList, SqlFragmentCommand, SqlFragmentStorage, SelectNullTest, NoTable = 210, PhysicalLocator = 211, IdentifierPart = 212, KeywordPart = 213
}
