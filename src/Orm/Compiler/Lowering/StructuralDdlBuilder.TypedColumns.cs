using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.Operations;
using D = Korda.Orm.Ddl;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial record StructuralDdlBuilder
{
    internal static object? Typed(IInvocationOperation call, object? receiver, object?[] args)
    {
        // Roslyn has already selected the exact overload. Close it on the same CLR carrier,
        // including a lifted value type even when its literal boxes as the underlying type.
        var carrier = ScalarValueType.Find(call.TargetMethod.TypeArguments.Single());
        return carrier?.Keyword switch
        {
            "sbyte" => Invoke<sbyte>(),
            "sbyte?" => Invoke<sbyte?>(),
            "byte" => Invoke<byte>(),
            "byte?" => Invoke<byte?>(),
            "short" => Invoke<short>(),
            "short?" => Invoke<short?>(),
            "ushort" => Invoke<ushort>(),
            "ushort?" => Invoke<ushort?>(),
            "int" => Invoke<int>(),
            "int?" => Invoke<int?>(),
            "uint" => Invoke<uint>(),
            "uint?" => Invoke<uint?>(),
            "long" => Invoke<long>(),
            "long?" => Invoke<long?>(),
            "ulong" => Invoke<ulong>(),
            "ulong?" => Invoke<ulong?>(),
            "bool" => Invoke<bool>(),
            "bool?" => Invoke<bool?>(),
            "float" => Invoke<float>(),
            "float?" => Invoke<float?>(),
            "double" => Invoke<double>(),
            "double?" => Invoke<double?>(),
            "decimal" => Invoke<decimal>(),
            "decimal?" => Invoke<decimal?>(),
            "global::System.Numerics.BigInteger" => Invoke<System.Numerics.BigInteger>(),
            "global::System.Numerics.BigInteger?" => Invoke<System.Numerics.BigInteger?>(),
            "global::System.Guid" => Invoke<System.Guid>(),
            "global::System.Guid?" => Invoke<System.Guid?>(),
            "global::System.DateOnly" => Invoke<System.DateOnly>(),
            "global::System.DateOnly?" => Invoke<System.DateOnly?>(),
            "global::System.TimeOnly" => Invoke<System.TimeOnly>(),
            "global::System.TimeOnly?" => Invoke<System.TimeOnly?>(),
            "global::System.DateTime" => Invoke<System.DateTime>(),
            "global::System.DateTime?" => Invoke<System.DateTime?>(),
            "global::System.DateTimeOffset" => Invoke<System.DateTimeOffset>(),
            "global::System.DateTimeOffset?" => Invoke<System.DateTimeOffset?>(),
            "global::System.TimeSpan" => Invoke<System.TimeSpan>(),
            "global::System.TimeSpan?" => Invoke<System.TimeSpan?>(),
            "global::Korda.Orm.SqlOffsetTime" => Invoke<Korda.Orm.SqlOffsetTime>(),
            "global::Korda.Orm.SqlOffsetTime?" => Invoke<Korda.Orm.SqlOffsetTime?>(),
            "string" => Invoke<string>(),
            "byte[]" => Invoke<byte[]>(),
            _ => throw new StructuralSqlOperand.Unproved(call, "ORMPC004", "The DDL operation requires a known CLR carrier.")
        };

        object? Invoke<T>() => (call.TargetMethod.Name, receiver, args) switch
        {
            (nameof(Sql.AlterDomain), null, [SqlName name, SqlTypeDescriptor type]) => Bind(Sql.AlterDomain(name, new SqlType<T>(type))),
            (nameof(Sql.AlterDomainIfExists), null, [SqlName name, SqlTypeDescriptor type]) => Bind(Sql.AlterDomainIfExists(name, new SqlType<T>(type))),
            (nameof(DdlOperations.As), DdlBuilder<D.Create, D.Domain> domain, []) => Bind(domain.As<T>()),
            (nameof(DdlOperations.As), DdlBuilder<D.Create, D.Sequence> sequence, []) =>
                Bind(DdlOperations.SetSequenceBaseType(sequence, Sql.StandardSqlType<T>().Descriptor)),
            (nameof(DdlOperations.Column), DdlBuilder<D.Create, D.Table> table, [Field<T> field, SqlTypeDescriptor type]) =>
                Bind(table.Column(field, new SqlType<T>(type))),
            (nameof(DdlOperations.Add), DdlBuilder<D.Alter, D.Table> table, [Field<T> field, SqlTypeDescriptor type]) =>
                Bind(table.Add(field, new SqlType<T>(type))),
            (nameof(DdlOperations.AddColumn), DdlBuilder<D.Alter, D.Table> table, [Field<T> field, SqlTypeDescriptor type]) =>
                Bind(table.AddColumn(field, new SqlType<T>(type))),
            (nameof(DdlOperations.AddIfNotExists), DdlBuilder<D.Alter, D.Table> table, [Field<T> field, SqlTypeDescriptor type]) =>
                Bind(table.AddIfNotExists(field, new SqlType<T>(type))),
            (nameof(DdlOperations.AddColumnIfNotExists), DdlBuilder<D.Alter, D.Table> table, [Field<T> field, SqlTypeDescriptor type]) =>
                Bind(table.AddColumnIfNotExists(field, new SqlType<T>(type))),
            (nameof(DdlOperations.Change), DdlBuilder<D.Alter, D.Table> table, [IField oldField, Field<T> newField]) => Bind(table.Change(oldField, newField)),
            (nameof(DdlOperations.ChangeColumn), DdlBuilder<D.Alter, D.Table> table, [IField oldField, Field<T> newField]) => Bind(table.ChangeColumn(oldField, newField)),
            (nameof(DdlOperations.ChangeIfExists), DdlBuilder<D.Alter, D.Table> table, [IField oldField, Field<T> newField]) => Bind(table.ChangeIfExists(oldField, newField)),
            (nameof(DdlOperations.ChangeColumnIfExists), DdlBuilder<D.Alter, D.Table> table, [IField oldField, Field<T> newField]) => Bind(table.ChangeColumnIfExists(oldField, newField)),
            (nameof(DdlOperations.Default), null, [SqlColumnDefinition column, Field<T> value]) => column.Default(value),
            (nameof(DdlOperations.GeneratedStored), null, [SqlColumnDefinition column, Field<T> value]) => column.GeneratedStored(value),
            (nameof(DdlOperations.GeneratedVirtual), null, [SqlColumnDefinition column, Field<T> value]) => column.GeneratedVirtual(value),
            (nameof(DdlOperations.SetDefault), DdlBuilder<D.Alter, D.Domain> target, [var value]) => Bind(target.SetDefault(Literal<T>(value))),
            (nameof(DdlOperations.Default), DdlBuilder<D.Create, D.Domain> target, [var value]) => Bind(target.Default(Literal<T>(value))),
            (nameof(DdlOperations.Default), DdlBuilder<D.Create, D.Domain> target, [var value, SqlTypeDescriptor type]) =>
                Bind(target.Default(Literal<T>(value), new SqlType<T>(type))),
            (nameof(DdlOperations.SetDefault), DdlBuilder<D.Alter, D.Table> target, [var value]) => Bind(target.SetDefault(Literal<T>(value))),
            (nameof(DdlOperations.SetDefault), DdlBuilder<D.Alter, D.Table> target, [var value, SqlTypeDescriptor type]) =>
                Bind(target.SetDefault(Literal<T>(value), new SqlType<T>(type))),
            (nameof(DdlOperations.Default), DdlBuilder<D.Alter, D.Table> target, [var value]) => Bind(target.Default(Literal<T>(value))),
            (nameof(DdlOperations.Default), DdlBuilder<D.Alter, D.Table> target, [var value, SqlTypeDescriptor type]) =>
                Bind(target.Default(Literal<T>(value), new SqlType<T>(type))),
            (nameof(DdlOperations.DefaultValue), DdlBuilder<D.Alter, D.Table> target, [var value]) => Bind(target.DefaultValue(Literal<T>(value))),
            (nameof(DdlOperations.DefaultValue), DdlBuilder<D.Alter, D.Table> target, [var value, SqlTypeDescriptor type]) =>
                Bind(target.DefaultValue(Literal<T>(value), new SqlType<T>(type))),
            (nameof(DdlOperations.SetGeneratedAlwaysAs), DdlBuilder<D.Alter, D.Table> target, [var value]) => Bind(target.SetGeneratedAlwaysAs(Literal<T>(value))),
            (nameof(DdlOperations.SetGeneratedAlwaysAs), DdlBuilder<D.Alter, D.Table> target, [var value, SqlTypeDescriptor type]) =>
                Bind(target.SetGeneratedAlwaysAs(Literal<T>(value), new SqlType<T>(type))),
            _ => throw new StructuralSqlOperand.Unproved(call, "ORMPC004", "The DDL operands must match the selected generic signature.")
        };

        T Literal<T>(object? value) => value is T literal ? literal : value is null && default(T) is null
            ? default! : throw new StructuralSqlOperand.Unproved(call, "ORMPC004", "The structural literal has an unexpected CLR carrier.");
    }
}
