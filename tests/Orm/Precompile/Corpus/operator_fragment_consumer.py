"""Run original and static X01/A00 cases against their selected provider and inspect physical effects."""

import json


def prepare(corpus, app, groups=None):
    rows = [row for name in ('operator-model-sources', 'declared-fragment-sources')
            for row in json.loads((corpus/(name+'.json')).read_bytes())
            if groups is None or row['group'] in groups]
    selected = sorted({row['group'] for row in rows})
    if groups is not None:
        assert set(selected) == set(groups)
    for group in selected:
        source = (corpus/(group+'.cs')).read_text()
        if any(row.get('expectedDiagnostic') for row in rows if row['group']==group):
            section, sep, rest = source.partition('[SqlPrecompile(SqlPrecompilePolicy.Off')
            assert sep and all(row.get('expectedDiagnostic') for row in rows if row['group']==group)
            section = section.replace('internal static class '+group+'\n',
                                      '[SqlPrecompile(SqlPrecompilePolicy.Auto)]\ninternal static class '+group+'\n', 1)
            source = section+sep+rest
        (app/(group+'.cs')).write_text(source)
    fragments = [row for row in rows if 'provider' in row]
    by_case = '\n'.join(f'                "{row["method"]}" => ("{row["provider"]}","{row["scenario"]}"),'
                        for row in fragments)
    calls = '\n'.join(f'        {group}Controls.Run(Check);' for group in selected)
    template = """using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class OperatorFragmentSourceChecks
{
    internal static void Run(DbConnection connection, OrmSession session, DatabaseFamily family, bool changedProfile)
    {
        void Execute(string sql) { using var c=connection.CreateCommand(); c.CommandText=sql; c.ExecuteNonQuery(); }
        object? Scalar(string sql) { using var c=connection.CreateCommand(); c.CommandText=sql; return c.ExecuteScalar(); }
        Execute("CREATE TEMPORARY TABLE IF NOT EXISTS operator_sample_a(n INTEGER NOT NULL)");
        Execute("CREATE TEMPORARY TABLE IF NOT EXISTS operator_sample_b(n INTEGER NOT NULL)");
        Execute("DELETE FROM operator_sample_a"); Execute("INSERT INTO operator_sample_a VALUES(3)");
        Execute("DELETE FROM operator_sample_b"); Execute("INSERT INTO operator_sample_b VALUES(5),(8)");
        Execute("CREATE TEMPORARY TABLE IF NOT EXISTS declared_frag_input(n INTEGER NOT NULL, value INTEGER NOT NULL, tag VARCHAR(10) NOT NULL)");
        Execute("DELETE FROM declared_frag_input"); Execute("INSERT INTO declared_frag_input VALUES(2,12,'{9}?'),(7,22,'other')");
        var failures = new List<Exception>();
        void Check(string method, int expected, bool unused, Func<OrmSession,int> compiled, Func<OrmSession,int> original)
        {
            (string? selected, string scenario) = method switch
            {
CASES
                _ => ((string?)null,"Operator")
            };
            bool mismatch=selected != null && (family.ToString()!=selected || changedProfile);
            foreach (var (mode,call) in new[]{("ordinary",original),("compiled",compiled)})
            {
                if(scenario=="Storage") Execute("DROP TABLE IF EXISTS fragment_storage");
                if(scenario=="Command") Execute("UPDATE declared_frag_input SET value=12 WHERE n=2");
                try
                {
                    var result=call(session);
                    if(mismatch || scenario is "InvalidStorage" or "InvalidWitness" || result!=expected)
                        throw new InvalidDataException($"Unexpected {scenario} result {result} for {family} (declared {selected}).");
                    if(scenario=="Command" && Convert.ToInt32(Scalar("SELECT value FROM declared_frag_input WHERE n=2"))!=7)
                        throw new InvalidDataException("The command changed a different row or lost a template binding.");
                    if(scenario=="Storage")
                    {
                        Execute("INSERT INTO fragment_storage(n) VALUES(31)");
                        if(Convert.ToInt32(Scalar("SELECT n FROM fragment_storage"))!=31)
                            throw new InvalidDataException("The storage clause did not create a usable table.");
                    }
                }
                catch(KordaOrmException e) when (scenario=="InvalidWitness" && e.Code=="KORM-QUERY-002" && e.Operation=="SqlFragment.AsField") { }
                catch(KordaOrmException e) when (scenario=="InvalidStorage" && e.Code=="KORM-DIALECT-004" && e.Operation=="CreateTable.Storage") { }
                catch(KordaOrmException e) when (mismatch && e.Code=="KORM-DIALECT-001" && e.Operation=="Sql.Fragment") { }
                catch(Exception e) { failures.Add(new InvalidOperationException(method+" "+mode,e)); }
                if(scenario=="Command")
                {
                    int physical=Convert.ToInt32(Scalar("SELECT value FROM declared_frag_input WHERE n=2"));
                    if(physical!=(mismatch?12:7) || Convert.ToInt32(Scalar("SELECT value FROM declared_frag_input WHERE n=7"))!=22)
                        failures.Add(new InvalidDataException(method+" changed an unexpected physical row."));
                    Execute("UPDATE declared_frag_input SET value=12 WHERE n=2");
                }
                if(scenario=="Storage") Execute("DROP TABLE IF EXISTS fragment_storage");
            }
        }
CALLS
        if(failures.Count!=0) throw new AggregateException(failures);
    }
}
"""
    (app/'OperatorFragmentSourceChecks.cs').write_text(template.replace('CASES',by_case).replace('CALLS',calls))
    return rows
