"""Exact compiler rows for the advanced-types portable JSON path convenience API."""


def bindings():
    namespace = "Korda.Orm."
    path_type = namespace + "JsonPath"
    assembly = namespace + "AdvancedTypes, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null"

    def row(owner, method, parameters, result, operation, roles, receiver="None"):
        owner = namespace + owner
        signature = ",".join(arg.replace("`1<", "{").replace(">", "}") for arg in parameters)
        recipe = owner + "." + method
        return dict(Assembly=assembly, DocumentationId="M:" + recipe + ("(" + signature + ")" if parameters else ""),
                    DeclaringType=owner, MethodName=method, GenericArity=0, ParameterTypes=parameters,
                    RefKinds=["none"] * len(parameters), ReturnType=result, OperationId=operation,
                    ReceiverRole=receiver, ParameterRoles=[
                        dict(ParameterOrdinal=i, Role=role, Minimum=1, Maximum=1, StaticDomain=domain)
                        for i, (role, domain) in enumerate(roles)],
                    SemanticRecipeId=recipe, ResultRuleId="advanced.closed-json",
                    EvaluationRecipeId="evaluate-child", ReplayRecipeId=recipe, AvailabilityId=operation)

    child = ("SqlChild", None)
    for method in ("Exists", "Text", "Value"):
        for carrier in ("JsonText", "JsonbText"):
            value = namespace + carrier
            optional = "System.Nullable`1<" + value + ">"
            for argument in (value, optional):
                result = {"Exists": namespace + "Condition", "Text": namespace + "Field`1<System.String>",
                          "Value": namespace + "Field`1<" + optional + ">"}[method]
                yield row("Json", method, [namespace + "Field`1<" + argument + ">", path_type], result,
                          "advanced.json." + method.lower(), [child, child])
    for method, parameters, roles in (("get_Root", [], []),
                                     ("Property", ["System.String"], [("StructuralConstant", "advanced.json.property")]),
                                     ("Index", ["System.Int32"], [("StructuralConstant", "advanced.json.index")]),
                                     ("Then", [path_type], [child])):
        yield row("JsonPath", method, parameters, path_type, "advanced.json.path." + method.removeprefix("get_").lower(),
                  roles, "Descriptor" if method == "Then" else "None")
