using Korda.Orm;
using Korda.Orm.Execution;
using System.Runtime.CompilerServices;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Requires Native AOT.");
RawParameterBuilder? retained = null;
RawParameters.Build(b => { retained = b; b.Add("one", SqlTypes.Int32, 1); });
try { retained!.Add("two", SqlTypes.Text, "later"); throw new Exception("Builder still open."); }
catch (InvalidOperationException) { }
Check("KORM-RAW-002", () => RawParameters.Empty.With("@bad", SqlTypes.Int32, 1));
Check("KORM-RAW-002", () => RawParameters.Empty.With("id", SqlTypes.Int32, 1).With("id", SqlTypes.Int32, 2));
Check("KORM-RAW-004", () => RawParameters.Build(b => b.AddPosition(2, SqlTypes.Int32, 1)));
Check("KORM-RAW-004", () => RawParameters.Empty.With("id", SqlTypes.Int32, 1).WithPosition(1, SqlTypes.Int32, 1));
var slot = new OutputValue<int>();
Check("KORM-EXEC-OUTPUT", () => RawParameters.Empty.WithOutput("a", SqlTypes.Int32, slot).WithOutput("b", SqlTypes.Int32, slot));
var hash = new string('a', 64);
RawParameterBindings.RegisterGenerated<int>(hash, Witness, Binder);
RawParameterBindings.RegisterGenerated<int>(hash, Witness, Binder);
Check("KORM-RAW-003", () => RawParameterBindings.RegisterGenerated<int>(new string('b',64), Witness, Binder));

#if INVALID_BAG
RawParameters.Empty.With("id", SqlTypes.Int32, "wrong CLR type");
#endif

static int Witness() => throw new Exception("Registration invoked a witness.");
static RawParameters Binder(int value) => throw new Exception("Registration invoked a binder.");
static void Check(string code, Action act)
{
    try { act(); }
    catch (KordaOrmException e) when (e.Code == code) { return; }
    throw new Exception("Expected " + code);
}
