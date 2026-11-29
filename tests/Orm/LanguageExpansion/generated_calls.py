"""Resolve a catalogue constructor from the exact overload bodies in the built ORM."""
from collections import defaultdict
from functools import lru_cache
import re

from source_catalog import public_method_key


def simple(symbol):
    return re.sub(r"`[0-9]+", "", symbol)


class ConstructorCalls:
    def __init__(self, manifest):
        self.public = {public_method_key(method): ordinal
                       for method, ordinal in zip(manifest["Methods"], manifest["PublicCalls"], strict=True)}
        self.callers = defaultdict(set)
        self.named = defaultdict(set)
        for caller, (symbol, children) in enumerate(zip(manifest["CallNames"], manifest["CallChildren"], strict=True)):
            self.named[simple(symbol)].add(caller)
            for child in children:
                self.callers[child].add(caller)

    @lru_cache(maxsize=None)
    def owners(self, symbol):
        pending = list(self.named[simple(symbol)])
        seen = set(pending)
        while pending:
            for caller in self.callers[pending.pop()]:
                if caller not in seen:
                    seen.add(caller)
                    pending.append(caller)
        return seen

    def resolves(self, operation):
        constructor = operation["SemanticConstructor"]
        if not isinstance(constructor, str):
            return None
        symbol = re.match(r"Korda\.Orm\.[A-Za-z0-9_.`]+", constructor)
        if symbol is None:
            return False
        name = symbol.group().rstrip(".")
        owners = self.owners(name)
        return any(self.public[public_method_key(method)] in owners for method in operation["CSharpMethods"])
