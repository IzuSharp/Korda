"""Route database-specific fixtures and shared native entry points to their consuming checks."""

AGGREGATE_SERVERS = ("aggregates.postgres", "aggregates.mysql", "aggregates.mariadb")
_AGGREGATE_MY = AGGREGATE_SERVERS[1:]
ATOM_SERVERS = ("atoms.postgres", "atoms.mysql", "atoms.mariadb")
INSERT_SERVERS = ("insert.postgres", "insert.mysql", "insert.mariadb")
NESTED_SERVERS = ("nested.mysql", "nested.mariadb")

DECLARED_SERVERS = ("declared.postgres", "declared.mysql", "declared.mariadb")

TABLE_SERVERS = ("tables.postgres", "tables.mysql", "tables.mariadb")

SERVER_SUITES = {
    "ddl.postgres": "postgres",
    **{suite: suite.partition(".")[2] for suite in (*TABLE_SERVERS, *AGGREGATE_SERVERS, *ATOM_SERVERS, *DECLARED_SERVERS, *INSERT_SERVERS)},
    **{suite: suite.partition(".")[2] for suite in NESTED_SERVERS},
    "documents.mariadb": "mariadb",
    "documents.mysql": "mysql",
    "documents.postgres": "postgres",
    "scalar.postgres": "postgres",
    "scalar.mysql": "mysql",
    "scalar.mariadb": "mariadb",
}

_SCALAR = ("scalar.postgres", "scalar.mysql", "scalar.mariadb")
_DOCUMENTS = ("documents.mysql", "documents.mariadb")
_PG_DOC = "documents.postgres"

_FIXTURES = {
    "Declared/DeclaredDdlCases.cs": DECLARED_SERVERS,
    "Declared/server_cases.py": DECLARED_SERVERS,
    "Ddl/server_cases.py": ("ddl.postgres",),
    **{"Ddl/" + name: ("ddl", "ddl.postgres") for name in (
        "Program.cs", "RenderCases.cs", "PublicProfileCases.cs", "CapabilityCases.Table.cs", "Korda.Orm.Ddl.Tests.csproj",
        "packages.linux-x64.aot.lock.json",
    )},
    "table_profile_checks.py": ("ddl", "ddl.postgres"),
    "ddl_public_profiles.py": ("ddl", "ddl.postgres"),
    **{"Tables/" + name: ("tables", *TABLE_SERVERS) for name in (
        "Program.cs", "Tables.csproj", "packages.linux-x64.aot.lock.json",
        "NarrowValuesCases.cs", "narrow_values.py",
    )},
    "Tables/server_cases.py": TABLE_SERVERS,
    **{"Aggregates/" + file: ("aggregates", *AGGREGATE_SERVERS) for file in (
        "Program.cs", "Aggregates.csproj", "packages.linux-x64.aot.lock.json", "packages.lock.json",
        "fixture.py", "ProductCases.cs", "product_cases.py", "ProfileCases.cs", "profile_cases.py",
    )},
    **{"Aggregates/" + file: _AGGREGATE_MY for file in (
        "OrderedGroupCases.cs", "ordered_group_cases.py", "CheckedConcatCases.cs", "checked_concat.py",
    )},
    "Aggregates/server_cases.py": AGGREGATE_SERVERS,
    **{"Atoms/" + file: ("atoms", *ATOM_SERVERS) for file in (
        "Atoms.csproj", "packages.linux-x64.aot.lock.json", "packages.lock.json",
        "Program.cs", "DeclarationProfiles.cs", "server_cases.py",
    )},
    **{"Nested/" + file: ("nested", *NESTED_SERVERS) for file in (
        "Program.cs", "Nested.csproj", "packages.linux-x64.aot.lock.json", "packages.lock.json", "CollectionCases.cs",
    )},
    **{"Insert/" + file: ("insert", *INSERT_SERVERS) for file in (
        "Program.cs", "Insert.csproj", "packages.linux-x64.aot.lock.json", "verify.py",
    )},
    "Insert/StoreReturning.cs": ("insert", "insert.mariadb"),
    "Insert/server_cases.py": INSERT_SERVERS,
    "Nested/DistinctMultisetCases.cs": NESTED_SERVERS,
    "Nested/server_cases.py": NESTED_SERVERS,
    "native_fixture.py": ("aggregates", "atoms", "ddl", "insert", "nested", "tables", *SERVER_SUITES),
    "verify_aggregates.py": ("aggregates", "aggregates.postgres"),
    "Documents/MariaJsonCases.cs": ("documents.mariadb",),
    "Documents/maria_json.py": ("documents.mariadb",),
    "Documents/OrderedJsonArrayCases.cs": _DOCUMENTS,
    "Documents/ordered_json_arrays.py": _DOCUMENTS,
    "Documents/MySqlDocumentPathCases.cs": _DOCUMENTS,
    "Documents/mysql_document_paths.py": (*_DOCUMENTS, _PG_DOC),
    "Documents/mysql_stored_paths.py": (*_DOCUMENTS, _PG_DOC),
    "Documents/mysql_json_query_numbers.py": (*_DOCUMENTS, _PG_DOC),
    "Documents/postgres_json_value_defaults.py": (_PG_DOC,),
    **{"Documents/" + file: ("documents", _PG_DOC) for file in (
        "verify.py", "PostgresJsonValueCases.cs", "DocumentCases.cs", "JsonModelCases.cs",
        "XmlModelCases.cs", "ArrayModelCases.cs", "DocumentInspectionCases.cs", "DocumentProfileCases.cs",
        "SqliteJsonPathCases.cs", "SqliteJsonDocumentChoiceCases.cs", "SqliteJsonDecimalCases.cs", "SqliteJsonTemporalItemCases.cs",
        "SqliteJsonRegexCases.cs", "SqliteJsonColumnPathCases.cs", "SqliteJsonScalarWireCases.cs",
        "sqlite_json_paths.py", "sqlite_json_doc_choice.py", "sqlite_json_decimal.py", "sqlite_json_regex.py",
        "sqlite_json_temporal_items.py", "SqliteJsonLiteralResultCases.cs", "SqliteJsonStoredIntegerCases.cs",
        "SqliteJsonStoredFloatCases.cs", "sqlite_json_stored_integer.py", "sqlite_json_stored_float.py", "sqlite_json_absolute_date.py",
        "sqlite_json_column_paths.py", "sqlite_json_scalar_wire.py", "sqlite_json_query_wire.py",
    )},
    "Documents/MySqlTemporalPrecisionCases.cs": _DOCUMENTS,
    "Documents/MySqlJsonQueryTemporalCases.cs": _DOCUMENTS,
    "Documents/MySqlJsonUtcLiteralCases.cs": _DOCUMENTS,
    "Documents/mysql_json_query_temporals.py": (*_DOCUMENTS, _PG_DOC),
    "Documents/mysql_json_utc_literals.py": (*_DOCUMENTS, _PG_DOC),
    "Documents/mysql_temporal_precision.py": _DOCUMENTS,
    "Documents/MySqlJsonValueCases.cs": ("documents.mysql",),
    "Documents/mysql_json_value.py": ("documents.mysql",),
    "Scalar/OffsetTimeCases.cs": ("scalar", *_SCALAR),  # TemporalGrammarRules is shared by the server emitters.
    "Scalar/ServerCases.cs": _SCALAR,
    "Scalar/server_checks.py": _SCALAR,
    "Scalar/Program.cs": ("scalar", *_SCALAR),
    "Scalar/Scalar.Tests.csproj": ("scalar", *_SCALAR),
    "Scalar/packages.linux-x64.aot.lock.json": ("scalar", *_SCALAR),
    "Documents/Program.cs": ("documents", *_DOCUMENTS, _PG_DOC),
    "Documents/Documents.csproj": ("documents", *_DOCUMENTS, _PG_DOC),
    "Documents/packages.linux-x64.aot.lock.json": ("documents", *_DOCUMENTS, _PG_DOC),
    "server_fixture.py": tuple(SERVER_SUITES),
}


def fixture_suites(path):
    prefix = "tests/Orm/LanguageExpansion/"
    if path in {
        "tests/Orm/Rendering/Program.cs", "tests/Orm/Rendering/RenderProfiles.cs",
        "tests/Orm/Rendering/Korda.Orm.Rendering.Tests.csproj", "tests/Orm/Rendering/packages.linux-x64.aot.lock.json",
    }:
        return DECLARED_SERVERS
    return _FIXTURES.get(path[len(prefix):], ()) if path.startswith(prefix) else ()


# These producers and writers occur in SQL executed by the dedicated fixtures.
# The regular CPU suite still checks rendering, validation and SQLite cases.
_RENDER = "src/Orm/Rendering/Expansion/"
_LANG = "src/Orm/Language/Extended/"
_SOURCES = {
    **{_LANG + "Templates/" + file: DECLARED_SERVERS for file in (
        "DeclaredSql.cs", "Sql.Fragment.cs", "SqlFragmentQuery.cs", "SqlFragmentCommand.cs", "SqlParts.cs",
        "SqlFragmentLexer.cs", "SqlFragmentLexer.Command.cs", "SqlFragmentLexer.Select.cs", "TableStorage.cs",
    )},
    _RENDER + "SqlFragmentWriter.cs": DECLARED_SERVERS,
    "src/Orm/Rendering/SqlRenderer.cs": DECLARED_SERVERS,
    "src/Orm/Rendering/RenderContext.cs": DECLARED_SERVERS,
    "src/Orm/Rendering/CoreSqlWriter.cs": DECLARED_SERVERS,
    _RENDER + "DdlStatementRenderer.cs": ("ddl.postgres", *DECLARED_SERVERS),
    _RENDER + "DdlStatementRenderer.Tables.cs": ("ddl.postgres", *DECLARED_SERVERS),
    **{_RENDER + file: ("ddl.postgres",) for file in (
        "DdlStatementRenderer.Block.cs", "DdlStatementRenderer.TableBlocks.cs",
    )},
    _LANG + "Sql.Values.cs": TABLE_SERVERS,
    _RENDER + "ValuesSqlWriter.cs": TABLE_SERVERS,
    _RENDER + "ExpansionSqlWriter.cs": tuple(suite for suite in SERVER_SUITES if suite not in INSERT_SERVERS),
    _RENDER + "InsertStatementRenderer.cs": INSERT_SERVERS,
    "src/Orm/Language/Dml/PostgreSqlDmlNames.cs": ("insert.postgres",),
    _RENDER + "MutationStatementRenderer.cs": ("insert.mariadb",),
    **{_LANG + name: INSERT_SERVERS for name in ("InsertConflict.cs", "InsertSet.cs", "InsertSetOperations.cs")},
    **{"src/Orm/Language/Dml/" + name: INSERT_SERVERS for name in (
        "DmlProfiles.cs", "DmlColumnNames.cs", "ConflictExcludedKeys.cs", "InsertBuilder.cs", "ConflictClause.cs", "InsertValues.cs",
    )},
    "src/Orm/Language/Expressions/ExpressionValidator.cs": TABLE_SERVERS,
    **{_LANG + "Atoms/" + file: ATOM_SERVERS for file in (
        "Sql.CaseFunctions.cs", "Sql.TypeWitnesses.cs", "Sql.Conditions.cs",
    )},
    **{_RENDER + "Atoms/" + file: ATOM_SERVERS for file in ("AtomFunctions.cs", "AtomSqlWriter.cs")},
    **{_RENDER + file: AGGREGATE_SERVERS for file in (
        "AggregateFilterLowering.cs", "AggregateSqlWriter.cs", "BitAggregateSqlWriter.cs",
        "DecimalProductFold.cs", "HypotheticalRankWriter.cs", "ProductSqlWriter.cs",
    )},
    **{_RENDER + file: _AGGREGATE_MY for file in (
        "IntegralRegressionWriter.cs", "MySqlOrderedAggregateWriter.cs", "RegressionSqlWriter.cs",
    )},
    **{_RENDER + file: (*_AGGREGATE_MY, *_DOCUMENTS) for file in ("CheckedGroupConcat.cs", "StoredAggregateInputs.cs")},
    **{_RENDER + file: ("aggregates.mariadb",) for file in ("MariaProductFrames.cs", "MariaProductWriter.cs")},
    **{_LANG + file: AGGREGATE_SERVERS for file in (
        "AggregateModifierOperations.cs", "Sql.Aggregates.cs", "OrderedMode.cs", "WindowValueOperations.cs",
        "WindowedAggregateOperations.cs", "WindowFrames.cs", "CollectionAggregates.cs",
    )},
    **{_RENDER + "Scalar/" + file: _SCALAR for file in (
        "ArithmeticScalarWriter.cs", "PortableScalarWriter.cs", "ScalarFunctionWriter.cs",
        "TemporalExtractWriter.cs", "TemporalPartWriter.cs", "TemporalScalarWriter.cs",
    )},
    "tests/Orm/LanguageExpansion/ExpansionFixtureProfiles.cs": ("documents.mysql", *NESTED_SERVERS, *DECLARED_SERVERS),
    **{_RENDER + "Nested/" + file: NESTED_SERVERS for file in (
        "MultisetDistinctLowering.cs", "MultisetAggregateWriter.cs", "MultisetQueryWriter.cs",
    )},
    _RENDER + "ExpansionLowering.cs": NESTED_SERVERS,
    _LANG + "Nested/MultisetOperations.cs": NESTED_SERVERS,
    _LANG + "Nested/MultisetDegrees.cs": NESTED_SERVERS,
    "src/Orm/Language/Relational/Windows.cs": AGGREGATE_SERVERS,
    "src/Orm/Language/Relational/WindowResolver.cs": AGGREGATE_SERVERS,
    _RENDER + "Scalar/ServerTranslateWriter.cs": ("scalar.mysql", "scalar.mariadb"),
    **{_LANG + f"Scalar/Sql.E{i:02}.cs": _SCALAR for i in range(1, 7)},
    **{_LANG + "Scalar/" + file: _SCALAR for file in (
        "DatePartNames.cs", "ScalarFunctions.cs", "TemporalParts.cs", "TemporalText.cs",
    )},
    _LANG + "Scalar/OffsetTimeOperand.cs": ("scalar.postgres",),
    **{_LANG + "Model/" + file: _SCALAR for file in (
        "CommutativeOperators.cs", "ScalarOperatorModels.g.cs", "SqlOperatorModel.cs", "SqlOperatorPositions.g.cs",
    )},
    _RENDER + "Documents/MariaJsonAggregateWriter.cs": (*_DOCUMENTS, "aggregates.mariadb"),
    _RENDER + "Documents/JsonArrayQueryWriter.cs": ("documents.mariadb",),
    _RENDER + "Documents/DocumentAggregateWriter.cs": (*_DOCUMENTS, _PG_DOC),
    _RENDER + "Documents/SqliteJsonTemporalLiteral.cs": (*_DOCUMENTS, _PG_DOC),
    _RENDER + "Documents/MySqlJsonPacket.cs": _DOCUMENTS,
    _RENDER + "Documents/MySqlDocumentPathWriter.cs": _DOCUMENTS,
    **{_RENDER + "Documents/" + file: _DOCUMENTS for file in (
        "MySqlJsonPathDefaults.cs", "MySqlJsonScalarScope.cs", "MySqlJsonMemberChain.cs",
        "MySqlJsonExactNumberResult.cs", "MySqlJsonNumericDocument.cs", "MySqlJsonNumericValueInput.cs",
        "MySqlJsonNumericRadixLimit.cs",
        "MySqlJsonMemberWriter.cs", "MySqlJsonSubscriptWriter.cs", "MySqlJsonObjectWildcard.cs",
        "SqlJsonSubscripts.cs", "SingleTargetJsonPath.cs", "MySqlBoundJsonPath.cs",
        "MySqlJsonConstructedResult.cs", "MySqlJsonExactLiteral.cs", "MySqlJsonExactNumberResult.cs",
        "MySqlJsonNumericDocument.cs", "MySqlJsonNumericValueInput.cs", "MySqlJsonQueryNumberWriter.cs",
        "MySqlJsonQueryTemporal.cs", "MySqlJsonScalarText.cs",
    )},
    _RENDER + "Documents/MariaJsonColumnMembers.cs": ("documents.mariadb",),
    _RENDER + "Documents/MySqlJsonValueWriter.cs": ("documents.mysql",),
    _RENDER + "Documents/MySqlJsonScalarOutcomeWriter.cs": ("documents.mysql",),
    _RENDER + "Documents/MySqlJsonTemporal.cs": _DOCUMENTS,
    _RENDER + "Documents/MySqlJsonOutcome.cs": _DOCUMENTS,
    _RENDER + "Documents/MySqlJsonQueryTemporalWriter.cs": _DOCUMENTS,
    _RENDER + "Documents/MySqlJsonUtcResult.cs": _DOCUMENTS,
    _RENDER + "Documents/SqliteJsonLiteralInput.cs": (*_DOCUMENTS, _PG_DOC),
    _RENDER + "Documents/SqliteJsonFixedInput.cs": (*_DOCUMENTS, _PG_DOC),
    _RENDER + "Documents/MariaJsonTemporalWriter.cs": ("documents.mariadb",),
    _RENDER + "Documents/MariaJsonNumberWriter.cs": ("documents.mariadb",),
    _RENDER + "Documents/JsonNumberTarget.cs": _DOCUMENTS,
    _RENDER + "Documents/JsonNumberDigits.cs": _DOCUMENTS,
    **{_RENDER + "Documents/" + file: (_PG_DOC,) for file in (
        "SqliteJsonInputDomain.cs", "SqliteJsonStoredFloat.cs", "SqliteJsonStoredInteger.cs", "SqliteJsonFloatingNumber.cs", "SqliteJsonFloatingResult.cs",
        "SqliteJsonIntegerWriter.cs", "SqliteJsonTemporalReturning.cs", "SqliteJsonNumericStep.cs", "SqliteJsonFilter.cs",
        "SqliteJsonAbsoluteDate.cs", "SqliteJsonObjectMembers.cs", "SqliteJsonOrderedComparison.cs",
        "SqliteJsonPathWriter.cs",
    )},
    _RENDER + "Documents/PostgresJsonPathDefaults.cs": (_PG_DOC,),
    _RENDER + "Documents/JsonFunctionWriter.cs": (*_DOCUMENTS, _PG_DOC),
    _LANG + "Documents/DocumentFunctions.cs": (*_DOCUMENTS, _PG_DOC),
    _LANG + "Documents/Sql.DocumentFunctions.cs": (*_DOCUMENTS, _PG_DOC),
    _LANG + "Documents/Sql.JsonConstructors.cs": (*_DOCUMENTS, _PG_DOC),
}


def source_servers(path):
    return _SOURCES.get(path, ())
