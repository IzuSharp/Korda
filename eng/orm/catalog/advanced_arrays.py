"""Exact compiler signatures for scalar membership and one-based array positions."""


def bindings():
    namespace = "Korda.Orm."
    owner = namespace + "Arrays"
    optional = "System.Nullable`1<{}>".format
    array = (namespace + "SqlArray`1<{}>").format
    field = (namespace + "Field`1<{}>").format
    sql_type = (namespace + "SqlType`1<{}>").format

    def row(name, arity, parameters, roles, result, operation, rule):
        method = owner + "." + name
        signature = ",".join(p.replace("`1<", "{").replace(">", "}").replace("!!", "``") for p in parameters)
        return dict(Assembly=namespace + "AdvancedTypes, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null",
                    DocumentationId=f"M:{method}``{arity}({signature})", DeclaringType=owner, MethodName=name,
                    GenericArity=arity, ParameterTypes=parameters, RefKinds=["none"] * len(parameters),
                    ReturnType=result, OperationId=operation, ReceiverRole="None",
                    ParameterRoles=[dict(ParameterOrdinal=i, Role=role, Minimum=1, Maximum=1, StaticDomain=None)
                                    for i, role in enumerate(roles)], SemanticRecipeId=method, ResultRuleId=rule,
                    EvaluationRecipeId="evaluate-child", ReplayRecipeId=method, AvailabilityId=operation)

    for element, member in (("!!0", "!!0"), (optional("!!0"), "!!0"), ("!!0", optional("!!0"))):
        for source in (array(element), optional(array(element))):
            yield row("Contains", 1, [field(source), field(member)], ["SqlChild", "SqlChild"], namespace + "Condition",
                      "advanced.array.contains", "advanced.array-membership")

    for element in ("!!0", optional("!!0")):
        for source in (array(element), optional(array(element))):
            args = [field(source), "System.Int32"]
            roles = ["SqlChild", "RuntimeValue"]
            yield row("Element", 1, args, roles, field(optional("!!0")), "advanced.array.element", "advanced.array-position")
            if element == "!!0":
                for arity, result in ((1, "!!0"), (2, "!!1")):
                    yield row("Element", arity, [*args, sql_type(result)], [*roles, "SqlTypeReference"], field(result),
                              "advanced.array.element", "advanced.array-position")
