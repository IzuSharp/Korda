"""Archive staging used by module_job for registered package manifests."""

from pathlib import Path
import signal
import tempfile
from contextlib import contextmanager
from threading import current_thread, main_thread

from orm_package_archives import (
    FIELDS,
    inspect_archive,
    published_archive,
    stage_feed,
    validate_feeds,
    write_json,
)
from orm_package_graph import Cohort, read_json
from orm_package_contexts import capture_tool_assets
from orm_package_payload import observe_publish, verify_publishes
from orm_package_restore import restore_config, verify_restores


def stage_owned_dependencies(cohort, feeds, temporary, plan, commit, command):
    records, paths = {}, {}
    for index, name in enumerate(cohort.order):
        module, number, origin = cohort.nodes[name]
        run = temporary / f"pack-{index}"
        run.mkdir()
        feed = run / "feed"
        feed.mkdir()
        archive = feed / f"{name}.{number}.nupkg"
        if origin == "published":
            published_archive(name, number, archive, run, cohort.root)
        else:
            requires = cohort.closure(cohort.edges(name))
            stage_feed(run / "dependencies", run / "dependency-manifest.json", requires, records, paths)
            env = dict(
                NW_PACKAGE=name,
                NW_MODULE=module,
                NW_VERSION=number,
                NW_INPUTS=plan["inputs"][module],
                NW_FEED=str(feed),
                NW_DEPENDENCY_FEED=str(run / "dependencies"),
                NW_DEPENDENCY_MANIFEST=str(run / "dependency-manifest.json"),
            )
            command(cohort.catalog.modules[module]["pack"], env)
        if set(feed.iterdir()) != {archive}:
            raise ValueError(f"{name} must produce exactly its own archive")
        records[name] = inspect_archive(
            archive,
            cohort,
            name,
            plan["inputs"][module],
            commit,
            metadata_only=module in plan.get("module_metadata_only", []),
        )
        paths[name] = archive
    for role, directory in feeds.items():
        members = {name for name in cohort.nodes if cohort.role(name) == role}
        manifest = directory.parent / "dependency-manifest.json" if role == "dependency" else None
        stage_feed(directory, manifest, members, records, paths)
    return records


def consumer_manifest(cohort, records):
    target_module, number, _ = cohort.nodes[cohort.target]
    return dict(
        schema_version=1,
        role="consumer-fixtures",
        target=dict(id=cohort.target, version=number, module=target_module),
        roots=cohort.roots,
        external_roots=cohort.external_roots,
        contexts=cohort.contexts,
        packages=[records[name] | {"feed": cohort.role(name)} for name in sorted(records)],
    )


def validate_consumer(path, cohort, records, feeds, fingerprints, commit):
    expected = consumer_manifest(cohort, records)
    observed = read_json(path)
    if observed != expected:
        raise ValueError("Consumer manifest differs from the reviewed roots, contexts or archives")
    verify_dependency_manifest(feeds["dependency"].parent, cohort, records)
    return validate_feeds(cohort, observed["packages"], feeds, fingerprints, commit)


def verify_dependency_manifest(folder, cohort, records):
    manifest = read_json(folder / "dependency-manifest.json")
    if manifest != dict(schema_version=1, packages=[records[name] for name in sorted(cohort.dependencies)]):
        raise ValueError("Dependency manifest differs from the tested real owned closure")


def run_job(
    directory, temporary, catalog, root, module, plan, number, commit, tree, command, *, published=False
):
    metadata_only = not published and module in plan.get("module_metadata_only", [])
    cohort = Cohort(root, catalog, module, number, published=published, fixtures=not metadata_only)
    feeds = {"target": directory / "feed", "dependency": directory / "dependencies"}
    if not metadata_only:
        feeds["consumer"] = temporary / "fixtures"
    records = stage_owned_dependencies(cohort, feeds, temporary, plan, commit, command)
    if not metadata_only:
        path = temporary / "consumer-manifest.json"
        write_json(path, consumer_manifest(cohort, records))
        path.chmod(0o444)
        paths = validate_consumer(path, cohort, records, feeds, plan["inputs"], commit)
        cache, receipts = temporary / "packages", temporary / "restore-contexts"
        cache.mkdir()
        receipts.mkdir()
        tool_root = temporary / "tool-installs"
        tool_root.mkdir()
        config = temporary / "NuGet.Config"
        restore_config(config, cohort, feeds, cache)
        config.chmod(0o444)
        env = dict(
            NW_MODULE=module,
            NW_PACKAGE=cohort.target,
            NW_VERSION=number,
            NW_INPUTS=plan["inputs"][module],
            NW_FEED=str(feeds["target"]),
            NW_DEPENDENCY_FEED=str(feeds["dependency"]),
            NW_DEPENDENCY_MANIFEST=str(directory / "dependency-manifest.json"),
            NW_CONSUMER_FEED=str(feeds["consumer"]),
            NW_CONSUMER_MANIFEST=str(path),
            NW_RESTORE_CONFIG=str(config),
            NW_CONTEXT_ASSETS=str(receipts),
            NW_CONTEXT_TOOL_DIRECTORY=str(tool_root),
            NUGET_PACKAGES=str(cache),
            RestoreConfigFile=str(config),
            DisableImplicitLibraryPacksFolder="true",
            DisableImplicitNuGetFallbackFolder="true",
        )
        env.update(observe_publish(temporary))
        command(catalog.modules[module]["consume"], env)
        validate_consumer(path, cohort, records, feeds, plan["inputs"], commit)
        stores = capture_tool_assets(cohort, tool_root, receipts)
        verify_restores(receipts, cohort, paths, cache, feeds, records, stores)
        verify_publishes(Path(env["NW_PUBLISH_TRACES"]), receipts, cohort.contexts, records, cache)
    real = sorted({cohort.target} | cohort.dependencies)
    release = dict(
        schema_version=1,
        source_tree=tree,
        source_commit=commit,
        source_dirty=False,
        inputs=plan["inputs"],
        packages=[records[name] for name in real],
    )
    write_json(directory / "release.json", release)
    return release


def validate_release(folder, catalog, root, module, plan, number, head):
    record = read_json(folder / "release.json")
    cohort = Cohort(root, catalog, module, number, fixtures=False)
    records = record["packages"]
    if record.get("schema_version") != 1:
        raise ValueError("Unknown release record version")
    if any(item.keys() != FIELDS for item in records):
        raise ValueError("Unexpected release package fields")
    by_name = {item["id"]: item for item in records}
    if by_name.keys() != cohort.nodes.keys() or len(by_name) != len(records):
        raise ValueError("Public artifact contains extra or missing owned archives")
    verify_dependency_manifest(folder, cohort, by_name)
    paths = validate_feeds(
        cohort,
        records,
        {"target": folder / "feed", "dependency": folder / "dependencies"},
        plan["inputs"],
        head,
        metadata_only=module in plan.get("module_metadata_only", []),
    )
    return {cohort.target: paths[cohort.target]}


@contextmanager
def cleanup_on_termination():
    if current_thread() is not main_thread():
        yield
        return

    def stop(signum, frame):
        raise SystemExit(128 + signum)

    previous = signal.signal(signal.SIGTERM, stop)
    try:
        yield
    finally:
        signal.signal(signal.SIGTERM, previous)


def execute(out, action, catalog, root, module, plan, number, git, command):
    if module not in plan["module_packages"]:
        raise ValueError(f"Package not selected: {module}")
    out.parent.mkdir(parents=True, exist_ok=True)
    commit = git("rev-parse", "HEAD").decode().strip()
    tree = git("rev-parse", "HEAD^{tree}").decode().strip()
    with (
        cleanup_on_termination(),
        tempfile.TemporaryDirectory(prefix="korda-module-", dir=out.parent) as tempdir,
    ):
        temporary = Path(tempdir)
        candidate = temporary / "public"
        candidate.mkdir()
        published = action == "public"
        run_job(
            candidate,
            temporary,
            catalog,
            root,
            module,
            plan,
            number,
            commit,
            tree,
            command,
            published=published,
        )
        if git("status", "--porcelain").strip():
            raise ValueError("Package command changed the source tree")
        if not published:
            try:
                candidate.rename(out)
            except OSError:
                if not out.is_dir() or not (out / "release.json").is_file():
                    raise
                if read_json(candidate / "release.json") != read_json(out / "release.json"):
                    raise ValueError(f"Different release already exists at {out}")
                validate_release(out, catalog, root, module, plan, number, commit)
