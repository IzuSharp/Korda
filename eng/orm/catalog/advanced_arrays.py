"""Exact compiler signatures for scalar membership of PostgreSQL sequences."""


def bindings():
    namespace = "Korda.Orm."
    owner = namespace + "Arrays"
    method = owner + ".Contains"
    optional = "System.Nullable`1<{}>".format
    array = (namespace + "SqlArray`1<{}>").format
    field = (namespace + "Field`1<{}>").format
    for element, member in (("!!0", "!!0"), (optional("!!0"), "!!0"), ("!!0", optional("!!0"))):
        for source in (array(element), optional(array(element))):
            parameters = [field(source), field(member)]
            signature = ",".join(p.replace("`1<", "{").replace(">", "}").replace("!!", "``") for p in parameters)
            yield dict(Assembly=namespace + "AdvancedTypes, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null",
                       DocumentationId="M:" + method + "``1(" + signature + ")", DeclaringType=owner,
                       MethodName="Contains", GenericArity=1, ParameterTypes=parameters, RefKinds=["none", "none"],
                       ReturnType=namespace + "Condition", OperationId="advanced.array.contains", ReceiverRole="None",
                       ParameterRoles=[dict(ParameterOrdinal=i, Role="SqlChild", Minimum=1, Maximum=1, StaticDomain=None)
                                       for i in range(2)], SemanticRecipeId=method, ResultRuleId="advanced.array-membership",
                       EvaluationRecipeId="evaluate-child", ReplayRecipeId=method, AvailabilityId="advanced.array.contains")
