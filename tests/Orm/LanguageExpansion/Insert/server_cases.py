"""Execute SQL from the shared INSERT emitter on the selected engine."""

from .verify import emitted, run_servers


def verify_server(family, client, env):
    with emitted() as sql:
        run_servers(sql, {family: (client, env)}, include_sqlite=False)
