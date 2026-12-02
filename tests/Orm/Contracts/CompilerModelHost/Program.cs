using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

const string source = "class A { int Value() => 17; }";
var tree = CSharpSyntaxTree.ParseText(source, path: "model.cs");
var compilation = CSharpCompilation.Create("ModelConsumer", [tree],
    [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
var semanticModel = compilation.GetSemanticModel(tree);
var literal = tree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>().Single();
var operation = semanticModel.GetOperation(literal) ?? throw new InvalidOperationException("Missing literal operation.");
var valueType = operation.Type ?? throw new InvalidOperationException("Missing literal type.");
var descriptor = new SqlTypeDescriptor(new SqlTypeId("int32"), typeof(int), SqlNullability.NonNull, new TypeFacets());

int[] preceding = [0];
var step = new EvaluationStep(1, EvaluationStepKind.Capture, literal.Span,
    ImmutableCollectionsMarshal.AsImmutableArray(preceding), valueType);
preceding[0] = 5;
Check(step.Dependencies[0] == 0, "A retained step changed after source mutation.");
Reject(() => new EvaluationStep(1, EvaluationStepKind.Capture, literal.Span, [1], valueType));
Reject(() => new GroupResult(0, "Tokens", [new GroupResultSlot(1, 0, valueType, descriptor)]));

ExplicitParameterInput Input(ExplicitInputKind kind, int element, int? count, int? token) =>
    new(0, 0, kind, 0, valueType, descriptor, operation, literal.Span, 0, operation,
        literal.Span, 1, element, count, token);
Check(Input(ExplicitInputKind.ListShape, -1, 0, null).ExpectedCount == 0, "A real zero-length list was lost.");
Reject(() => Input(ExplicitInputKind.ListShape, -1, 0, 0));
Reject(() => Input(ExplicitInputKind.ListElement, 2, 2, 0));
Reject(() => Input(ExplicitInputKind.Scalar, -1, 0, 0));

var first = new OccurrenceTokenBinding(0, 2, -1, TokenSourceKind.CaptureSlot, 3, 3);
var repeated = first with { OccurrenceOrdinal = 1 };
var layout = new BoundaryLayout(new TemplateId(new string('a', 64)), [], [first, repeated]);
Check(layout.OccurrenceTokenMap[1].ResultTokenOrdinal == 3, "Repeated occurrences lost their shared token.");
Reject(() => new BoundaryLayout(new TemplateId(new string('a', 64)), [], [repeated, first]));

string[] aliases = ["inventory"];
var reference = new ReferenceInput(new ContentFile("/local/model.dll", "model.dll", "ref-hash"),
    "Model, Version=1.0.0.0", ImmutableCollectionsMarshal.AsImmutableArray(aliases),
    EmbedInteropTypes: false, Implementation: new ContentFile("/local/impl.dll", "impl.dll", "implementation-hash"));
aliases[0] = "changed";
Check(reference.Aliases[0] == "inventory", "The C08 request retained mutable alias storage.");
Check(reference.File.Sha256 != reference.Implementation!.Sha256, "Reference and implementation identities collapsed.");

FactorySurface.Check();
Console.WriteLine("Compiler model, shared factory signatures and build protocol invariants passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Reject(Action action)
{
    try { action(); }
    catch (ArgumentException) { return; }
    throw new InvalidOperationException("An invalid compiler model was accepted.");
}
