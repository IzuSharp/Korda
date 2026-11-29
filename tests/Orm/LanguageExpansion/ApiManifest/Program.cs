// Build-time inspection of the actual reference surface. The shipping ORM does not load reflection metadata.
using System.Reflection;
using System.Text.Json;
using System.Runtime.CompilerServices;

if (args.Length != 1) throw new ArgumentException("Expected an output JSON path.");
var names = new[] { "Korda.Orm.Contracts", "Korda.Orm.Types", "Korda.Orm.Language", "Korda.Orm.Rendering" };
var assemblies = names.Select(name => Assembly.Load(new AssemblyName(name))).ToArray();
var methods = new List<object>();
var symbols = new HashSet<string>(StringComparer.Ordinal);
var hostMethods = new List<int>();
foreach (var assembly in assemblies)
{
    foreach (var owner in assembly.GetTypes())
    {
        if (owner.FullName is not { } qualified || qualified.Contains('<', StringComparison.Ordinal)) continue;
        symbols.Add(qualified);
        var flags = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        foreach (var property in owner.GetProperties(flags)) symbols.Add(qualified + "." + property.Name);
        foreach (var method in owner.GetMethods(flags))
        {
            symbols.Add(qualified + "." + method.Name);
            if (!method.IsPublic || !owner.IsVisible) continue;
            if (IsClrMetadata(method, owner)) hostMethods.Add(methods.Count);
            methods.Add(new
            {
                Assembly = assembly.FullName,
                DeclaringType = qualified,
                MethodName = method.Name,
                GenericArity = method.GetGenericArguments().Length,
                Parameters = method.GetParameters().Select(parameter => new
                {
                    parameter.Name,
                    Type = MetadataType(parameter.ParameterType),
                    RefKind = !parameter.ParameterType.IsByRef ? "none" : parameter.IsOut ? "out" :
                        parameter.CustomAttributes.Any(a => a.AttributeType.FullName == "System.Runtime.CompilerServices.RequiresLocationAttribute") ?
                            "ref-readonly" : parameter.IsIn ? "in" : "ref",
                    Params = parameter.IsDefined(typeof(ParamArrayAttribute)) ||
                        parameter.CustomAttributes.Any(a => a.AttributeType.FullName == "System.Runtime.CompilerServices.ParamCollectionAttribute"),
                    Optional = parameter.IsOptional
                }),
                ReturnType = MetadataType(method.ReturnType)
            });
        }
    }
}
using var file = File.Create(args[0]);
JsonSerializer.Serialize(file, new { Methods = methods, ClrMetadata = hostMethods, Symbols = symbols.Order(StringComparer.Ordinal) });

static string MetadataType(Type type)
{
    if (type.IsByRef) return MetadataType(type.GetElementType()!);
    if (type.IsArray) return MetadataType(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
    if (type.IsGenericParameter) return (type.DeclaringMethod is null ? "!" : "!!") + type.GenericParameterPosition;
    if (!type.IsGenericType) return type.FullName!;
    return type.GetGenericTypeDefinition().FullName + "<" + string.Join(",", type.GetGenericArguments().Select(MetadataType)) + ">";
}


static bool IsClrMetadata(MethodInfo method, Type owner)
{
    // A normal CLR equality/hash/formatting member cannot create a SQL expression.
    if (method.GetBaseDefinition().DeclaringType == typeof(object) &&
        method.Name is nameof(object.Equals) or nameof(object.GetHashCode) or nameof(object.ToString)) return true;
    bool valueEquality = owner.GetInterfaces().Any(i => i.IsGenericType &&
        i.GetGenericTypeDefinition() == typeof(IEquatable<>) && i.GenericTypeArguments[0] == owner);
    if (valueEquality && method.ReturnType == typeof(bool) &&
        method.Name is nameof(object.Equals) or "op_Equality" or "op_Inequality") return true;

    // Release direct auto-property load. Computed properties, even one-line expression
    // bodies, remain ordinary language methods unless their exact identity is reviewed.
    if (!method.IsSpecialName || !method.Name.StartsWith("get_", StringComparison.Ordinal) ||
        !method.IsDefined(typeof(CompilerGeneratedAttribute))) return false;
    var body = method.GetMethodBody()?.GetILAsByteArray();
    if (body is null || body.Length != (method.IsStatic ? 6 : 7) || body[^1] != 0x2a) return false;
    int load = method.IsStatic ? 0 : 1;
    if ((!method.IsStatic && body[0] != 0x02) || body[load] != (method.IsStatic ? 0x7e : 0x7b)) return false;
    var storage = owner.GetField("<" + method.Name[4..] + ">k__BackingField",
        BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly);
    return storage is not null && storage.MetadataToken == BitConverter.ToInt32(body, load + 1);
}
