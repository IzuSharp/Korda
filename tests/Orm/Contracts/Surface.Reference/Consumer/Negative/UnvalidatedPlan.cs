using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Compilation;

public static class UnvalidatedPlan { public static CompiledCommand<int> Create(RenderedMutationTemplate t, Func<ProviderServices, CompiledArgumentFactory<int>> factory) => new(t, factory); } // CS7036
