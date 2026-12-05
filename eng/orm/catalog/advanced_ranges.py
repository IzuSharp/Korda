"""Exact overloads of PostgreSQL range membership exposed by the advanced types API."""


def bindings():
    method = "Korda.Orm.Ranges.Contains"
    element = "!!0"
    required = f"Korda.Orm.SqlRange`1<{element}>"
    nullable = "System.Nullable`1<{}>".format
    for source in (required, nullable(required)):
        for item in (element, nullable(element)):
            parameters = [f"Korda.Orm.Field`1<{t}>" for t in (source, item)]
            args = ",".join(t.replace("`1<", "{").replace(">", "}").replace("!!", "``") for t in parameters)
            yield dict(Assembly="Korda.Orm.AdvancedTypes, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null",
                       DocumentationId=f"M:{method}``1({args})", DeclaringType="Korda.Orm.Ranges", MethodName="Contains",
                       GenericArity=1, ParameterTypes=parameters, RefKinds=["none", "none"], ReturnType="Korda.Orm.Condition",
                       OperationId="advanced.range.contains", ReceiverRole="None",
                       ParameterRoles=[dict(ParameterOrdinal=i, Role="SqlChild", Minimum=1, Maximum=1, StaticDomain=None)
                                       for i in range(2)], SemanticRecipeId=method, ResultRuleId="advanced.range-membership",
                       EvaluationRecipeId="evaluate-child", ReplayRecipeId=method, AvailabilityId="advanced.range.contains")
