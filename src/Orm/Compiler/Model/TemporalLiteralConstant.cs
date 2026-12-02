using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal static class TemporalLiteralConstant
{
    internal static Optional<object?> Read(IOperation input, int maxBytes, out bool exceedsLimit)
    {
        exceedsLimit = false;
        // Only exact, side-effect-free framework constructors with closed inputs can be folded.
        // Conversions that infer a local time zone or calendar remain in the caller.
        if (input is IFieldReferenceOperation { Instance: null, Field: { IsStatic: true } field })
        {
            if (field.Name == nameof(TimeSpan.Zero) && ScalarLiteralConstant.PlatformType(field.ContainingType, "System.TimeSpan")) return new(TimeSpan.Zero);
            if (field.Name == nameof(Guid.Empty) && ScalarLiteralConstant.PlatformType(field.ContainingType, "System.Guid")) return new(Guid.Empty);
        }
        if (input is IDefaultValueOperation { Type: { } defaultType })
        {
            if (ScalarLiteralConstant.PlatformType(defaultType, "System.DateOnly")) return new(default(DateOnly));
            if (ScalarLiteralConstant.PlatformType(defaultType, "System.TimeOnly")) return new(default(TimeOnly));
            if (ScalarLiteralConstant.PlatformType(defaultType, "System.TimeSpan")) return new(TimeSpan.Zero);
            if (ScalarLiteralConstant.PlatformType(defaultType, "System.DateTime")) return new(default(DateTime));
            if (ScalarLiteralConstant.PlatformType(defaultType, "System.DateTimeOffset")) return new(default(DateTimeOffset));
            if (ScalarLiteralConstant.PlatformType(defaultType, "System.Guid")) return new(Guid.Empty);
            if (IsOffsetTime(defaultType)) return new(default(SqlOffsetTime));
            return default;
        }
        if (input is not IObjectCreationOperation { Constructor: { } constructor, Initializer: null } creation) return default;
        var type = constructor.ContainingType;
        bool offsetTime = IsOffsetTime(type);
        if (!offsetTime && (type.Name is not ("DateOnly" or "TimeOnly" or "TimeSpan" or "DateTime" or "DateTimeOffset" or "Guid") ||
            !ScalarLiteralConstant.PlatformType(type, "System." + type.Name))) return default;
        var arguments = new object?[constructor.Parameters.Length];
        foreach (var argument in creation.Arguments)
        {
            var value = argument.Value.ConstantValue.HasValue ? argument.Value.ConstantValue : Read(argument.Value, maxBytes, out exceedsLimit);
            if (value is { HasValue: true, Value: string text } && System.Text.Encoding.UTF8.GetByteCount(text) > maxBytes)
            {
                exceedsLimit = true;
                return default;
            }
            if (!value.HasValue || value.Value is null) return default;
            var parameter = argument.Parameter!;
            arguments[parameter.Ordinal] = parameter.Type.ToDisplayString() == "System.DateTimeKind" && value.Value is int kind
                ? (object)(DateTimeKind)kind : value.Value;
        }
        try
        {
            return (type.Name, arguments) switch
            {
                ("DateOnly", [int y, int m, int d]) => new(new DateOnly(y, m, d)),
                ("TimeOnly", [long ticks]) => new(new TimeOnly(ticks)),
                ("TimeOnly", [int h, int m]) => new(new TimeOnly(h, m)),
                ("TimeOnly", [int h, int m, int s]) => new(new TimeOnly(h, m, s)),
                ("TimeOnly", [int h, int m, int s, int ms]) => new(new TimeOnly(h, m, s, ms)),
                ("TimeOnly", [int h, int m, int s, int ms, int us]) => new(new TimeOnly(h, m, s, ms, us)),
                ("TimeSpan", [int d, int h, int m, int s, int ms, int us]) => new(new TimeSpan(d, h, m, s, ms, us)),
                ("TimeSpan", [long ticks]) => new(new TimeSpan(ticks)),
                ("TimeSpan", [int h, int m, int s]) => new(new TimeSpan(h, m, s)),
                ("TimeSpan", [int d, int h, int m, int s]) => new(new TimeSpan(d, h, m, s)),
                ("TimeSpan", [int d, int h, int m, int s, int ms]) => new(new TimeSpan(d, h, m, s, ms)),
                ("DateTime", [int y, int m, int d, int h, int n, int s, int ms, int us]) => new(new DateTime(y, m, d, h, n, s, ms, us)),
                ("DateTime", [int y, int m, int d, int h, int n, int s, int ms, DateTimeKind kind]) => new(new DateTime(y, m, d, h, n, s, ms, kind)),
                ("DateTime", [int y, int m, int d, int h, int n, int s, int ms, int us, DateTimeKind kind]) => new(new DateTime(y, m, d, h, n, s, ms, us, kind)),
                ("DateTime", [long ticks]) => new(new DateTime(ticks)),
                ("DateTime", [long ticks, DateTimeKind kind]) => new(new DateTime(ticks, kind)),
                ("DateTime", [int y, int m, int d]) => new(new DateTime(y, m, d)),
                ("DateTime", [int y, int m, int d, int h, int n, int s]) => new(new DateTime(y, m, d, h, n, s)),
                ("DateTime", [int y, int m, int d, int h, int n, int s, DateTimeKind kind]) => new(new DateTime(y, m, d, h, n, s, kind)),
                ("DateTime", [int y, int m, int d, int h, int n, int s, int ms]) => new(new DateTime(y, m, d, h, n, s, ms)),
                ("DateTimeOffset", [int y, int m, int d, int h, int n, int s, int ms, int us, TimeSpan offset]) => new(new DateTimeOffset(y, m, d, h, n, s, ms, us, offset)),
                ("DateTimeOffset", [long ticks, TimeSpan offset]) => new(new DateTimeOffset(ticks, offset)),
                ("DateTimeOffset", [DateTime dt, TimeSpan offset]) when dt.Kind != DateTimeKind.Local => new(new DateTimeOffset(dt, offset)),
                ("DateTimeOffset", [int y, int m, int d, int h, int n, int s, TimeSpan offset]) => new(new DateTimeOffset(y, m, d, h, n, s, offset)),
                ("DateTimeOffset", [int y, int m, int d, int h, int n, int s, int ms, TimeSpan offset]) => new(new DateTimeOffset(y, m, d, h, n, s, ms, offset)),
                ("Guid", [string text]) when Guid.TryParse(text, out var id) => new(id),
                (nameof(SqlOffsetTime), [long ns, int offset]) when offsetTime => new(new SqlOffsetTime(ns, offset)),
                _ => default
            };
        }
        catch (Exception e) when (e is ArgumentException or OverflowException or KordaOrmException)
        {
            // The original constructor will throw at its normal source position.
            return default;
        }
    }

    private static bool IsOffsetTime(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::Korda.Orm.SqlOffsetTime" &&
        type.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlOffsetTime).Assembly.FullName;
}
