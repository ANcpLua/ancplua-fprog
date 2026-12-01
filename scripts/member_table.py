"""Check the member table against the candidates of the pinned SDK (AGENTS.md, "Purity classes").

The table is ANcpLua.Fprog.Analyzers/Shared/MemberTable.tsv. The build compiles it into the analyzer DLL. This
script regenerates the candidates with member_candidates.py and fails, naming each member, when

- a candidate has no row, or a row has no candidate;
- a settable property has both its P: row and accessor rows, or a row for only one of its accessors;
- a row is malformed: unsorted or repeated ids, unknown classes, a precondition outside the grammar below or on a
  row without `partial`, an unknown variable in a precondition, a reported row (partial, hidden, effect) without an
  instead, a total or limit row with one.

Precondition grammar (MemberTable.cs parses the same):
    or    := and ('||' and)*
    and   := unary ('&&' unary)*
    unary := '!' unary | '(' or ')' | 'HasValue' | cmp
    cmp   := sum ('==' | '!=' | '<' | '<=' | '>' | '>=') sum
    sum   := term (('+' | '-') term)*
    term  := '-'? (variable | literal)
A variable is a parameter name of the member, `value` for a setter, or `n`: the size of the receiver of an instance
member, or of the first argument of a static member or constructor.

Usage:  python3 scripts/member_table.py           check, print the problems, exit 1 on any
"""
import re
import sys
from pathlib import Path

import member_candidates as candidates_script

ROOT = Path(__file__).resolve().parents[1]
TABLE = ROOT / "ANcpLua.Fprog.Analyzers" / "Shared" / "MemberTable.tsv"
KINDS = ("clock", "timezone", "culture", "platform", "hash", "random", "global")
REPORTED = ("partial", "hidden", "effect")
TOKEN = re.compile(r"\s*(\|\||&&|==|!=|<=|>=|<|>|!|\(|\)|\+|-|\d+(?:\.\d+)?(?:[eE][+-]?\d+)?|[A-Za-z_][A-Za-z_0-9]*)")
LITERAL = re.compile(r"\d+(?:\.\d+)?(?:[eE][+-]?\d+)?")


def read_table(path=TABLE):
    """Return [(line number, [id, classes, precondition, instead])] for the rows, skipping # lines."""
    rows = []
    for number, line in enumerate(path.read_text(encoding="utf-8").split("\n"), start=1):
        if line and not line.startswith("#"):
            rows.append((number, line.split("\t")))
    return rows


def class_problem(text):
    """None when the classes are written in their canonical form, else the reason."""
    parts = text.split(",")
    order = []
    for part in parts:
        if part.startswith("hidden(") and part.endswith(")") and part[7:-1] in KINDS:
            order.append((3, KINDS.index(part[7:-1])))
        elif part in ("total", "partial", "limit"):
            order.append((("total", "partial", "limit").index(part), 0))
        elif part == "effect":
            order.append((4, 0))
        else:
            return f"unknown class {part!r}"
    if order != sorted(set(order)):
        return "classes repeated or out of order (total, partial, limit, hidden(kind)..., effect)"
    if "total" in parts and len(parts) > 1:
        return "total stands alone"
    if "partial" in parts and "limit" in parts:
        return "partial includes the limit failures; write partial alone"
    return None


class Precondition:
    """Parses a precondition and lists the variables it names."""

    def __init__(self, text):
        self.items, self.index, self.variables = self.tokens(text), 0, set()
        self.disjunction()
        if self.peek() is not None:
            raise ValueError(f"unexpected {self.peek()!r}")

    @staticmethod
    def tokens(text):
        items, position, text = [], 0, text.strip()
        while position < len(text):
            match = TOKEN.match(text, position)
            if not match:
                raise ValueError(f"unexpected text {text[position:position + 10]!r}")
            items.append(match.group(1))
            position = match.end()
        return items

    def peek(self):
        return self.items[self.index] if self.index < len(self.items) else None

    def take(self, expected=None):
        item = self.peek()
        if item is None or expected is not None and item != expected:
            raise ValueError(f"expected {expected or 'more'}, got {item!r}")
        self.index += 1
        return item

    def disjunction(self):
        self.conjunction()
        while self.peek() == "||":
            self.take()
            self.conjunction()

    def conjunction(self):
        self.unary()
        while self.peek() == "&&":
            self.take()
            self.unary()

    def unary(self):
        if self.peek() == "!":
            self.take()
            self.unary()
        elif self.peek() == "(":
            self.take()
            self.disjunction()
            self.take(")")
        elif self.peek() == "HasValue":
            self.take()
            self.variables.add("HasValue")
        else:
            self.sum()
            if self.peek() not in ("==", "!=", "<", "<=", ">", ">="):
                raise ValueError(f"expected a comparison, got {self.peek()!r}")
            self.take()
            self.sum()

    def sum(self):
        self.term()
        while self.peek() in ("+", "-"):
            self.take()
            self.term()

    def term(self):
        if self.peek() == "-":
            self.take()
        item = self.take()
        if LITERAL.fullmatch(item):
            return
        if not re.fullmatch(r"[A-Za-z_][A-Za-z_0-9]*", item):
            raise ValueError(f"expected a variable or a literal, got {item!r}")
        self.variables.add(item)


def accessor_ids(member):
    """The documentation-comment ids Roslyn gives the getter and setter of a property."""
    owner, name = member.id[2:].split("(", 1)[0].rsplit(".", 1)
    types = [kind for _, kind in member.parameters]
    getter = f"M:{owner}.get_{name}" + (f"({','.join(types)})" if types else "")
    setter = f"M:{owner}.set_{name}({','.join(types + [member.returns])})"
    return getter, setter


def check(rows, candidate_ids, members):
    """Return the problems, each naming the member."""
    problems = []
    ids = [columns[0] for _, columns in rows]
    if ids != sorted(ids):
        problems += [f"line {number}: {columns[0]}: rows are not sorted by id in ordinal order"
                     for (number, columns), previous in zip(rows[1:], ids) if columns[0] < previous]
    seen = set()
    for number, columns in rows:
        if columns[0] in seen:
            problems.append(f"line {number}: {columns[0]}: second row for the same id")
        seen.add(columns[0])

    # Which candidate each row belongs to, and which parameter names its precondition may use.
    names_of = {}
    for member_id in candidate_ids:
        member = members[member_id]
        names = [name for name, _ in member.parameters]
        names_of[member_id] = names
        if member_id.startswith("P:") and member.detail in ("set", "init"):
            getter, setter = accessor_ids(member)
            names_of[getter] = names
            names_of[setter] = names + ["value"]
            accessors = [accessor for accessor in (getter, setter) if accessor in seen]
            if member_id in seen and accessors:
                problems.append(f"{member_id}: both its P: row and accessor rows ({', '.join(accessors)}); keep one form")
            elif len(accessors) == 1:
                problems.append(f"{member_id}: a row for {accessors[0]} but none for the other accessor")
            elif member_id not in seen and not accessors:
                problems.append(f"{member_id}: candidate without a row in the member table")
        elif member_id not in seen:
            problems.append(f"{member_id}: candidate without a row in the member table")

    for number, columns in rows:
        member_id = columns[0]
        where = f"line {number}: {member_id}"
        if member_id not in names_of:
            problems.append(f"{where}: row without a candidate (no Pure member of the pinned SDK has this id, or it lost every signal)")
            continue
        if len(columns) != 4:
            problems.append(f"{where}: {len(columns)} columns, the table has 4 (id, classes, precondition, instead)")
            continue
        _, classes, precondition, instead = columns
        reason = class_problem(classes)
        if reason:
            problems.append(f"{where}: {reason}")
            continue
        reported = any(kind in classes for kind in REPORTED)
        if reported and not instead:
            problems.append(f"{where}: a reported row ({classes}) without an instead")
        if not reported and instead:
            problems.append(f"{where}: an instead on a row that nothing reports ({classes})")
        if '"""' in instead or '"""' in precondition:
            problems.append(f'{where}: """ ends the u8 literal the build writes')
        if precondition:
            if "partial" not in classes.split(","):
                problems.append(f"{where}: a precondition on a row without partial")
                continue
            try:
                variables = Precondition(precondition).variables
            except ValueError as error:
                problems.append(f"{where}: precondition outside the grammar ({error}): {precondition}")
                continue
            unknown = variables - set(names_of[member_id]) - {"n", "HasValue"}
            if unknown:
                problems.append(f"{where}: precondition names {', '.join(sorted(unknown))}, no parameter of the member")
            if "HasValue" in variables and precondition.strip() != "HasValue":
                problems.append(f"{where}: HasValue stands alone in a precondition")
    return problems


def main():
    pack = candidates_script.reference_pack()
    members = candidates_script.pure_members(candidates_script.public_members(pack))
    found = candidates_script.candidates(members, candidates_script.documented_exceptions(pack),
                                         candidates_script.hand_rows())
    candidate_ids = sorted(member.id for member, _, _ in found)
    rows = read_table()
    problems = check(rows, candidate_ids, members)
    for problem in problems:
        print(problem)
    if problems:
        print(f"member table: {len(problems)} problem(s) in {TABLE.relative_to(ROOT)} against {len(candidate_ids)} "
              f"candidates of {pack}")
        return 1
    print(f"member table: {len(rows)} rows cover the {len(candidate_ids)} candidates of {pack}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
