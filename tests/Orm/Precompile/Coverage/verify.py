"""Verify the published binding ABI, package integrity and selected driver-free profile recipes."""

import argparse
import json
from pathlib import Path
import sqlite3
import subprocess
import sys
import tempfile
from xml.etree import ElementTree as XML

from document_policy_sources import verify as verify_policy_sources
from upgrade_cases import verify as verify_upgrades

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]


def verify_sqlite_rows():
    corpus = json.loads((HERE.parent / "Corpus/IntegerCaptures.json").read_text())
    values = [corpus["Left"], corpus["Right"]]
    with sqlite3.connect(":memory:") as db:
        for case in corpus["Cases"]:
            query = case["Profiles"]["sqlite"]
            args = {f"p{i}": values[n] for i, n in enumerate(query["Operands"])}
            if db.execute(query["Sql"], args).fetchall() != [(case["ExpectedRow"],)]:
                raise ValueError(f"Wrong SQLite row for {case['Operation']}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--profiles", default="postgres18,sqlite,mysql84,mariadb118")
    parser.add_argument("--configuration", default="Release")
    args = parser.parse_args()
    verify_upgrades()
    if "sqlite" in args.profiles.split(","):
        verify_sqlite_rows()
    with tempfile.TemporaryDirectory(prefix="orm-catalog-") as temp:
        catalog = Path(temp) / "catalog"
        row_fields = Path(temp) / "row-fields"
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_fields.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/foreign_key_degrees.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/value_cast_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/pattern_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/case_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/condition_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/declared_fragment_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/operator_model_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/text_function_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/routine_composite_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/array_declarations.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/xml_declarations.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/table_ddl_sources.py", row_fields], check=True)
        for family in ("D04", "D05"):
            subprocess.run([sys.executable, HERE.parent / "Corpus/index_view_sources.py", row_fields, family], check=True)
        for family in ("D08", "D09"):
            subprocess.run([sys.executable, HERE.parent / "Corpus/comment_grant_sources.py", row_fields, family], check=True)
        for script in ("sequence_sources.py", "constraint_sources.py", "implicit_key_sources.py"):
            subprocess.run([sys.executable, HERE.parent / "Corpus" / script, row_fields], check=True)
        for family in ("D02","D03"):
            subprocess.run([sys.executable, HERE.parent / "Corpus/namespace_type_sources.py", row_fields, family], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/field_metadata.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/relational_metadata.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/cte_degrees.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/cte_queries.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/select_degrees.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/seek_declaration_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/vendor_binary_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/numeric_field_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/numeric_scalar_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/order_declaration_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/page_declaration_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/compound_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/order_metadata_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/sort_key_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/with_mutation_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/grouping_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/locator_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/table_function_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/result_function_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/with_query_sources.py", row_fields, "Sqlite"], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/series_declarations.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/routine_control_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/explicit_setting_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/value_relation_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/table_alias_hint_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/sample_declarations.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/filtered_table_sources.py", row_fields, "Sqlite"], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/insert_degrees.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/join_model_sources.py", row_fields / "join-models"], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/select_filter_sources.py", row_fields / "select-filters", "Sqlite"], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/merge_degrees.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/update_row_degrees.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/returning_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/write_relations.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/insert_arbiters.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/write_limits.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/write_sets.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/insert_inputs.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/insert_models.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/write_predicates.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/merge_key_only.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/merge_models.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/merge_assignments.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/merge_predicates.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_comparisons.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_ranges.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_subqueries.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/scalar_operators.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_membership.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/variable_row_ranges.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/variable_row_comparisons.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/variable_row_membership.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/row_predicate_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/row_construction.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/document_table_sources.py", row_fields / "document-tables"], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/nested_row_mappings.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/serialized_source_values.py", row_fields / "serialized"], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/tablelike_multisets.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/select_record_bounds.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/scalar_select_predicates.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/field_predicate_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/document_operand_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/document_function_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/document_model_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/window_frame_sources.py", row_fields], check=True)
        for family in ("E00", "E10"):
            subprocess.run([sys.executable, HERE.parent / "Corpus/analytic_sources.py", row_fields, family], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/aggregate_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/aggregate_factories.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/unique_constraint_sources.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/nested_row_results.py", row_fields / "multisets"], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/scalar_operators.py", row_fields / "math", "--math-only"], check=True)
        subprocess.run([sys.executable, ROOT / "eng/orm/catalog/verify.py", "--package-output", catalog], check=True)
        verify_policy_sources(catalog)
        # Build the normal Language project with one additional public overload.
        # The product checkout and its SDK outputs stay untouched.
        control = Path(temp) / "added-overload"
        control.mkdir()
        extra = control / "AddedOverload.cs"
        extra.write_text("namespace Korda.Orm; public static partial class Sql { " +
                         "/// <summary>Returns one for the coverage fixture.</summary>\n" +
                         "public static Field<int> One(int ignored) => One(); }\n")
        targets = control / "overload.targets"
        project = XML.Element("Project")
        items = XML.SubElement(project, "ItemGroup", Condition="'$(MSBuildProjectName)' == 'Korda.Orm.Language'")
        XML.SubElement(items, "Compile", Include=str(extra))
        XML.ElementTree(project).write(targets, encoding="utf-8")
        artifacts = control / "artifacts"
        subprocess.run(["dotnet", "build", str(ROOT / "src/Orm/Language"), "-c", args.configuration, "-m:1",
                        "--artifacts-path", artifacts, "-p:RestoreLockedMode=true",
                        f"-p:CustomAfterMicrosoftCommonTargets={targets}"], cwd=ROOT, check=True)
        assembly, = (artifacts / "bin/Korda.Orm.Language").glob("*/Korda.Orm.Language.dll")
        subprocess.run(["dotnet", "run", "--project", HERE / "Korda.Orm.Precompile.Coverage.Tests.csproj",
                        "-c", args.configuration, "--", catalog, HERE.parent / "Corpus/SelectOne.json", args.profiles, row_fields, assembly],
                       cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
