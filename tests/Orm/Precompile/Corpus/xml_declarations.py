"""Check published SQL/XML signatures using lexical values, XPath and observable XML fragments."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id

StrictNull=object()
TYPE="SqlXml.Type"
NULLABLE="SqlTypes.NullableReference(SqlXml.Type)"
DOC='Sql.XmlElement("r",SqlXml.Type,Sql.One())'
RAW='SqlXml.ValueOf("<r>1</r>")'
PATH='Sql.Literal("/r")'


def serialize(expr):
    return "Sql.XmlSerializeContent("+expr+",SqlTypes.Text)"


def expressions(row,b):
    name=b["MethodName"];args=[p["Type"] for p in b["Parameters"]];source=row["Signature"]
    field=lambda v: "Sql.Literal("+json.dumps(v)+")"
    if name in ("get_Data","ValueOf","ToString"):
        value="SqlXml.ValueOf((string?)null)" if name=="ToString" else RAW
        return [("Sql.Literal("+value+("."+name+"()" if name=="ToString" else ".Data")+")","null" if name=="ToString" else "<r>1</r>")]
    if name=="OrNull":
        return [("Sql.Literal(SqlXml.OrNull(null) is null)",True),('Sql.Literal(SqlXml.OrNull("<x/>")!.Data)',"<x/>")]
    if name=="Equals":
        return [(f'Sql.Literal({RAW}.Equals((object)SqlXml.ValueOf("{v}")))',v=="<r>1</r>") for v in ("<r>1</r>","<r>2</r>")]
    if name=="GetHashCode":
        return [(f"Sql.Value({RAW}.GetHashCode())",Ellipsis)]
    if name in ("IsDocument","IsNotDocument"):
        return [(f"Sql.Field({DOC}.{name}())",name=="IsDocument"),
                (f"Sql.Field(Sql.XmlParseContent({field('<r/><s/>')},{TYPE}).{name}())",name=="IsNotDocument")]
    if name in ("XmlExists","XmlQuery","Passing","PassingByValue","PassingByRef"):
        is_exists = "Exists" in row["DeclaringType"] or name=="XmlExists"
        method="XmlExists" if is_exists else "XmlQuery"
        stage=name if name.startswith("Passing") else "Passing"
        lexical=name.startswith("Passing") and args[0]=="Korda.Orm.SqlXml"
        g=[]
        for xpath,present in (("/r",True),("/s",False)):
            path=json.dumps(xpath) if name==method and args[0]=="System.String" else field(xpath)
            xml=RAW if lexical else DOC
            passing=xml if lexical or is_exists else xml+","+NULLABLE
            x=f"Sql.{method}({path}).{stage}({passing})"
            if is_exists:g.append(("Sql.Field("+x+")",present))
            else:
                g.append((f"Sql.XmlSerializeContent({x},SqlTypes.NullableText)","<r>1</r>" if present else None))
                if not present:
                    g.append((serialize(x),StrictNull))
        return g
    if name in ("XmlSerializeContent","XmlSerializeDocument"):
        x=RAW if args[0]=="Korda.Orm.SqlXml" else DOC
        return [(f"Sql.{name}({x},SqlTypes.Text)","<r>1</r>")]
    if name in ("XmlParseContent","XmlParseDocument","XmlComment"):
        value="hello" if name=="XmlComment" else "<a n='x'/>"
        x=field(value) if "Field" in args[0] else json.dumps(value)
        return [(serialize(f"Sql.{name}({x},{TYPE})"),"<!--hello-->" if name=="XmlComment" else value)]
    if name in ("XmlAttributes","XmlForest","XmlConcat","XmlElement"):
        enumerable="Collection" in source
        if name=="XmlConcat":
            vals=DOC+","+DOC
            if enumerable:vals="(System.Collections.Generic.IEnumerable<Field<SqlXml>>)[" + vals + "]"
            return [(serialize(f"Sql.XmlConcat({TYPE},{vals})"),"<r>1</r><r>1</r>")]
        if name=="XmlElement":
            el='"r"' if args[0]=="System.String" else 'Sql.UnquotedName("r")'
            attrs=',Sql.XmlAttributes(Sql.Two().As("code"))' if "XMLAttributes" in source else ""
            children='Sql.Literal("a&b")'
            if enumerable:children="(System.Collections.Generic.IEnumerable<IField>)["+children+"]"
            return [(serialize(f"Sql.XmlElement({el}{attrs},{TYPE},{children})"),'<r'+(' code="2"' if attrs else '')+'>a&amp;b</r>')]
        children='Sql.One().As("a"),Sql.Two().As("b")'
        if enumerable:children="(System.Collections.Generic.IEnumerable<IField>)["+children+"]"
        if name=="XmlAttributes":
            return [(serialize(f'Sql.XmlElement("r",Sql.XmlAttributes({children}),{TYPE},Sql.Literal("v"))'),'<r a="1" b="2">v</r>')]
        return [(serialize(f"Sql.XmlForest({TYPE},{children})"),"<a>1</a><b>2</b>")]
    if name in ("XmlAgg","OrderBy"):
        x=f"Sql.XmlAgg({DOC},{NULLABLE})"
        if name=="OrderBy":
            sort="Sql.Two().Desc()" if "Collection" not in source else "(System.Collections.Generic.IEnumerable<SortField>)[Sql.Two().Desc()]"
            x+=f".OrderBy({sort})"
        return [(serialize(x),"<r>1</r>")]
    if name=="XmlPi":
        typed= args[0]=="Korda.Orm.SqlName";target='Sql.UnquotedName("go")' if typed else '"go"'
        content=',(IField)Sql.One()' if "Field<?> content" in source else ""
        return [(serialize(f"Sql.XmlPi({target},{TYPE}{content})"),"<?go"+(" 1" if content else "")+"?>")]
    if name in ("GetXmlDocumentField","WithXmlDocumentField"):
        pred=row["DeclaringType"].split(".")[-1]
        x=f"{DOC}.{pred}()"
        if name.startswith("With"):x+=f'.{name}(Sql.XmlElement("s",{TYPE},Sql.Two()))'
        return [(serialize(x+".GetXmlDocumentField().AsField("+TYPE+")"),"<s>2</s>" if name.startswith("With") else "<r>1</r>")]
    pi=f'Sql.XmlPi("go",{TYPE},Sql.One())'
    forest=f'Sql.XmlForest({TYPE},Sql.One().As("a"))'
    agg=f'Sql.XmlAgg({DOC},{NULLABLE})'
    parse=f'Sql.XmlParseDocument({field("<r/>")},{TYPE})'
    xml=f'Sql.XmlQuery({PATH}).PassingByRef({DOC},{NULLABLE})'
    exists=f'Sql.XmlExists({PATH}).PassingByValue({DOC})'
    serialized=f'Sql.XmlSerializeDocument({DOC},SqlTypes.Text)'
    alt=f'Sql.XmlElement("s",{TYPE},Sql.Two())'
    comment=f'Sql.XmlComment({field("first")},{TYPE})'
    models={
        "GetAttributes":('Sql.Literal(Sql.XmlAttributes(Sql.One().As("a"),Sql.Two().As("b")).GetAttributes().Length)',2),
        "GetXmlAggField":(serialize(agg+".GetXmlAggField().AsField("+TYPE+")"),"<r>1</r>"),
        "WithXmlAggField":(serialize(agg+".WithXmlAggField("+alt+").GetXmlAggField().AsField("+TYPE+")"),"<s>2</s>"),
        "GetXmlCommentText":(comment+".GetXmlCommentText().AsField(SqlTypes.Text)","first"),
        "WithXmlCommentText":(comment+'.WithXmlCommentText(Sql.Literal("second")).GetXmlCommentText().AsField(SqlTypes.Text)',"second"),
        "GetXmlElementAttributes":(serialize(f'Sql.XmlElement("z",Sql.XmlElement("r",Sql.XmlAttributes(Sql.One().As("k")),{TYPE}).GetXmlElementAttributes(),{TYPE},Sql.Two())'),'<z k="1">2</z>'),
        "GetXmlElementName":(serialize(f'Sql.XmlElement({DOC}.GetXmlElementName(),{TYPE},Sql.Two())'),"<r>2</r>"),
        "GetXmlElementContent":(f"Sql.Literal({DOC}.GetXmlElementContent().Length)",1),
        "GetXmlForestFields":(f"Sql.Literal({forest}.GetXmlForestFields().Length)",1),
        "WithXmlForestFields":(serialize(f'{forest}.WithXmlForestFields(new IField[] {{Sql.Two().As("b")}})'),"<b>2</b>"),
        "GetXmlParseContent":(parse+".GetXmlParseContent().AsField(SqlTypes.Text)","<r/>"),
        "GetXmlParseIsContent":("Sql.Literal("+parse+".GetXmlParseIsContent())",False),
        "GetXmlPiContent":(pi+".GetXmlPiContent()!.AsField(SqlTypes.Int32)",1),
        "WithXmlPiContent":(pi+".WithXmlPiContent(Sql.Two()).GetXmlPiContent()!.AsField(SqlTypes.Int32)",2),
        "GetXmlPiTarget":(serialize(f'Sql.XmlPi({pi}.GetXmlPiTarget(),{TYPE},Sql.Literal("v"))'),"<?go v?>"),
        "WithXmlPiTarget":(serialize(pi+'.WithXmlPiTarget(Sql.UnquotedName("newtarget"))'),"<?newtarget 1?>"),
        "GetXmlExistsPath":(exists+".GetXmlExistsPath().AsField(SqlTypes.Text)","/r"),
        "GetXmlExistsPassingMode":(f"Sql.Literal((int){exists}.GetXmlExistsPassingMode())",1),
        "GetXmlExistsPassing":(serialize(exists+".GetXmlExistsPassing().AsField("+TYPE+")"),"<r>1</r>"),
        "GetXmlQueryPath":(xml+".GetXmlQueryPath().AsField(SqlTypes.Text)","/r"),
        "GetXmlQueryPassingMode":(f"Sql.Literal((int){xml}.GetXmlQueryPassingMode())",2),
        "GetXmlQueryPassing":(serialize(xml+".GetXmlQueryPassing().AsField("+TYPE+")"),"<r>1</r>"),
        "GetXmlSerializeIsContent":("Sql.Literal("+serialized+".GetXmlSerializeIsContent())",False),
        "WithXmlSerializeIsContent":("Sql.Literal("+serialized+".WithXmlSerializeIsContent(true).GetXmlSerializeIsContent())",True),
        "GetXmlSerializeType":(f"Sql.XmlSerializeContent({DOC},{serialized}.GetXmlSerializeType())","<r>1</r>"),
        "WithXmlSerializeType":(serialized+".WithXmlSerializeType(SqlTypes.NullableText)","<r>1</r>"),
        "GetXmlSerializeValue":(serialize(serialized+".GetXmlSerializeValue().AsField("+TYPE+")"),"<r>1</r>"),
        "WithXmlSerializeValue":(serialize(serialized+".WithXmlSerializeValue("+alt+").GetXmlSerializeValue().AsField("+TYPE+")"),"<s>2</s>")}
    return [models[name]]


def write(directory, only=None):
    directory.mkdir(parents=True,exist_ok=True)
    path=Path(__file__).resolve().parents[4]/"src/Orm/Language/Catalog/operations/E14.json"
    records=[];groups=defaultdict(list)
    for row in json.loads(path.read_bytes())["Signatures"]:
        if not row["CSharpMethods"] or row["Disposition"] in ("non-language","unsupported-mode","source-unavailable") or only is not None and row["Id"] not in only:continue
        for n,b in enumerate(row["CSharpMethods"]):
            for i,(expr,expected) in enumerate(expressions(row,b)):
                want='StringComparer.Ordinal.GetHashCode("<r>1</r>")' if expected is Ellipsis else "null" if expected is StrictNull else json.dumps(expected)
                code=f'{{ var result = Sql.Select({expr}).Single(session); return result == {want} ? 1 : 0; }}'.replace("StringComparer.","System.StringComparer.")
                name="Verify"+row["DeclaringType"].split(".")[-1]+row["Id"].rsplit(".",1)[-1]+f"m{n}c{i}"
                group=f"XmlDeclaration{len(records)//18:02}";groups[group].append((name,code,1,False))
                records.append(dict(group=group,method=name,source=row["Id"],symbol=documentation_id(b),
                    nonPostgres="xml.is-document" if b["MethodName"] in ("IsDocument","IsNotDocument") else
                    "XML" if expr.startswith(("Sql.XmlSerialize","Sql.Field(")) else None,
                    strictNull=expected is StrictNull))
    write_groups(directory,groups,"Check original XML construction, model recovery and serialization on this provider.")
    (directory/"xml-declarations.json").write_text(json.dumps(records,indent=2)+"\n")


if __name__=="__main__":
    write(Path(sys.argv[1]))
