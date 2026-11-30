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
            # Unqualified families cover every degree. A CLR name with an explicit
            # arity must reach that particular declaring type.
            self.named[symbol].add(caller)
            family = simple(symbol)
            if family != symbol:
                self.named[family].add(caller)
            for child in children:
                self.callers[child].add(caller)

    @lru_cache(maxsize=None)
    def owners(self, symbol):
        pending = list(self.named[symbol])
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

    def mismatches(self, operation, *, source_ids):
        constructor = operation["SemanticConstructor"]
        if not isinstance(constructor, str):
            return []
        symbols = [name.rstrip(".") for name in re.findall(r"Korda\.Orm\.[A-Za-z0-9_.`]+", constructor)]
        public = [(m, self.public[public_method_key(m)]) for m in operation["CSharpMethods"]]
        if not public:
            # The closed optional row is constructed by ORM-NESTED's separately
            # specified carrier. This operation has no jOOQ public source declaration.
            if (operation["OperationId"] == "nested.optional-row" and not source_ids and
                    symbols == ["Korda.Orm.SqlSemanticBuilder.OptionalRow"] and self.named[symbols[0]]):
                return []
            return ["no callable construction entry"]
        owners = [(name, self.owners(name)) for name in symbols]
        failures = [f"unused factory {name}" for name, callers in owners if not any(i in callers for _, i in public)]
        for method, ordinal in public:
            if not any(ordinal in callers for _, callers in owners):
                failures.append(str(public_method_key(method)))
        return failures
