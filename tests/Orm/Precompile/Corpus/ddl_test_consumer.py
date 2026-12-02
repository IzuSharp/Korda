"""Prepare a typed DDL consumer and its fixed profile expectations."""

import json
from pathlib import Path

import shutil


def prepare(corpus, app, groups, manifests, suite, rejections, with_error_number=False):
    rows = [
        row
        for manifest in manifests
        for row in json.loads((corpus / manifest).read_text())
        if row["group"] in groups
    ]
    for group in groups:
        source = (corpus / (group + ".cs")).read_text()
        if all(row["noSupportedProfile"] for row in rows if row["group"] == group):
            # Require admission is asserted independently in the Roslyn corpus. The installed
            # Auto site must retain the original renderer rejection on all four targets.
            source = source.replace(
                "internal static class " + group + "\n",
                "[SqlPrecompile(SqlPrecompilePolicy.Auto)]\ninternal static class "
                + group
                + "\n",
                1,
            )
        (app / (group + ".cs")).write_text(source)
    shutil.copyfile(
        Path(__file__).with_name(suite + "State.cs.txt"), app / (suite + "State.cs")
    )
    cases = []
    for row in rows:
        reasons = rejections(row["scenario"], row["operation"])
        values = [
            ("null" if reason is None else '"' + reason + '"') for reason in reasons
        ]
        cases.append(
            f'            "{row["method"]}" => ("{row["scenario"]}", new string?[] {{ '
            + ", ".join(values)
            + " }),"
        )
    calls = "\n".join(f"        {group}Controls.Run(Check);" for group in groups)
    parameter = ", Func<DbException,int> errorNumber" if with_error_number else ""
    argument = ",errorNumber" if with_error_number else ""
    template = Path(__file__).with_name("DdlConsumer.cs.txt").read_text()
    (app / (suite + "Consumer.cs")).write_text(
        template.replace("ERROR_PARAMETER", parameter)
        .replace("ERROR_ARGUMENT", argument)
        .replace("SUITE", suite)
        .replace("CASES", "\n".join(cases))
        .replace("CALLS", calls)
    )
    return rows
