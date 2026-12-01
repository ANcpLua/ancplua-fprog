#!/usr/bin/env python3
"""Builds the demo and counts what the compiler and ANcpLua.Fprog.Analyzers report, file by file.

Usage:  python3 count.py            build, print the table, exit 1 when a file differs from its expectation
        python3 count.py --no-build read the SARIF logs of the last build
        python3 count.py --json     print the counts as JSON
        python3 count.py --expected print only what the "// expect:" comments ask for, without building

Expectation: a line ending in "// expect: FP0302" (several IDs separated by commas) must get exactly these
diagnostics; every other line must get none. HappyPath and KnownGaps have no such comment, so they must be clean.

Severity: the demo sets no severity, so every FP finding has its rule's default severity, and every FP rule in the
SARIF log has the category, default severity and title of its latest row in release tracking
(ANcpLua.Fprog.Analyzers/AnalyzerReleases.*.md). The rules of category Functional run because of
[Fprog.FunctionalCore] and report errors; the rules of category Unions run on every union and report warnings.

A diagnostic without a source location has no line of its own. FP0901 reports a [SuppressMessage] that way, because
the attribute would suppress a finding inside the symbol it is on, and names the attribute's file, line and column in
its message: "... at /path/File.cs(12,6) ...". Such a finding counts at that line, and the line expects it with
"// expect without location: FP0901". A finding at that line with a location does not satisfy that comment, nor the
other way round.
"""
import json
import os
import re
import subprocess
import sys
from collections import Counter, defaultdict
from urllib.parse import unquote, urlparse

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECTS = ["HappyPath", "UnhappyPath", "KnownGaps"]
EXPECT = re.compile(r"//\s*expect(?P<unlocated> without location)?:\s*(?P<ids>[A-Z0-9, ]+?)\s*$")
MESSAGE_LOCATION = re.compile(r" at (?P<path>[^()]+?\.cs)\((?P<line>\d+),\d+\)")
LEVELS = {"error": "errors", "warning": "warnings", "note": "infos"}
BUILD_COUNT = re.compile(r"^(\d+) (Warning|Error)\(s\)$")


def build():
    """Builds the demo and returns its exit code and the summary lines that count warnings and errors.

    The core rules report at severity Error, so the UnhappyPath build fails by design. The exit code and the summary
    lines are compared with the SARIF logs in main(); old logs are removed first, so that a build that stops before
    the compiler runs leaves no log to read.
    """
    for project in PROJECTS:
        log = os.path.join(HERE, "artifacts", project + ".sarif")
        if os.path.exists(log):
            os.remove(log)
    command = ["dotnet", "build", os.path.join(HERE, "Demo.slnx"), "-c", "Release", "--no-incremental", "-v", "quiet", "-nologo"]
    result = subprocess.run(command, capture_output=True, text=True)
    tail = [line.strip() for line in result.stdout.splitlines() if "Warning(s)" in line or "Error(s)" in line]
    if not tail:
        sys.stderr.write(result.stdout)
        sys.stderr.write(result.stderr)
        raise SystemExit(f"dotnet build failed (exit {result.returncode}) without counting its diagnostics.")
    return result.returncode, tail


def tracking():
    """Each rule's category, default severity and title from its latest row in the release tracking tables.

    A row of "New Rules" reads Rule ID | Category | Severity | Notes, a row of "Changed Rules" reads Rule ID |
    New Category | New Severity | Old Category | Old Severity | Notes, and the notes hold the title. Unshipped comes
    after Shipped, so a change there wins. A copy of this script without the tables (the Playground) finds none.
    """
    found = {}
    for name in ("Shipped", "Unshipped"):
        table = os.path.join(HERE, "..", "ANcpLua.Fprog.Analyzers", f"AnalyzerReleases.{name}.md")
        if not os.path.exists(table):
            continue
        section = None
        with open(table, encoding="utf-8") as rows:
            for row in rows:
                if row.startswith("### "):
                    section = row[4:].strip()
                cells = [cell.strip() for cell in row.split("|")]
                if len(cells) >= 4 and re.fullmatch(r"FP\d{4}", cells[0]):
                    if section == "Removed Rules":
                        found.pop(cells[0], None)
                    else:
                        found[cells[0]] = {"category": cells[1], "severity": cells[2].lower(), "title": cells[-1]}
    return found


def rule_mismatches(sarif, tracked):
    """Each FP rule in the log whose category, default severity or title differs from release tracking."""
    mismatches = []
    for run in sarif.get("runs", []):
        for rule in run.get("tool", {}).get("driver", {}).get("rules", []):
            if not rule.get("id", "").startswith("FP"):
                continue
            want = tracked.get(rule["id"])
            if want is None:
                mismatches.append(f"{rule['id']} has no row in release tracking")
                continue
            got = {"category": rule.get("properties", {}).get("category", ""),
                   "severity": rule.get("defaultConfiguration", {}).get("level", "warning"),
                   "title": rule.get("shortDescription", {}).get("text", "")}
            for field in ("category", "severity", "title"):
                if got[field] != want[field]:
                    mismatches.append(f"{rule['id']} {field} is '{got[field]}', release tracking says '{want[field]}'")
    return mismatches


def expected(project):
    marks = defaultdict(Counter)
    folder = os.path.join(HERE, project)
    for name in sorted(os.listdir(folder)):
        if not name.endswith(".cs"):
            continue
        marks[name]  # every file gets a row
        with open(os.path.join(folder, name), encoding="utf-8") as source:
            for number, line in enumerate(source, start=1):
                match = EXPECT.search(line)
                if match:
                    for rule in match["ids"].replace(" ", "").split(","):
                        marks[name][(number, rule, not match["unlocated"])] += 1
    return marks


def message_location(message):
    """The file and line that the message of a diagnostic without a source location names, or None."""
    match = MESSAGE_LOCATION.search(message)
    return (match["path"], int(match["line"])) if match else None


def describe(line, rule, located):
    return f"{rule} line {line}" + ("" if located else " (without location)")


def reported(project, tracked):
    """The findings of a project's SARIF log by file, their levels, their levels by category, the findings whose
    level differs from their rule's severity in release tracking, and the rules whose descriptor differs from it."""
    path = os.path.join(HERE, "artifacts", project + ".sarif")
    found = defaultdict(Counter)
    levels = defaultdict(Counter)
    categories = defaultdict(Counter)
    wrong_levels = defaultdict(list)
    if not os.path.exists(path):
        raise SystemExit(f"{path} is missing: build the demo first (run without --no-build).")
    with open(path, encoding="utf-8") as log:
        sarif = json.load(log)
    for run in sarif.get("runs", []):
        rules = run.get("tool", {}).get("driver", {}).get("rules", [])
        for result in run.get("results", []):
            if result.get("suppressions"):
                continue
            locations = result.get("locations") or []
            if locations:
                physical = locations[0].get("physicalLocation", {})
                uri = physical.get("artifactLocation", {}).get("uri", "")
                file_path = unquote(urlparse(uri).path) if uri.startswith("file:") else uri
                line = physical.get("region", {}).get("startLine", 0)
            else:
                place = message_location(result.get("message", {}).get("text", ""))
                if place is None:
                    continue
                file_path, line = place
            if os.path.basename(os.path.dirname(file_path)) != project:
                continue
            name = os.path.basename(file_path)
            rule = result.get("ruleId", "?")
            level = result.get("level", "warning")
            found[name][(line, rule, bool(locations))] += 1
            levels[name][LEVELS.get(level, "warnings")] += 1
            index = result.get("ruleIndex", -1)
            category = rules[index].get("properties", {}).get("category", "?") if 0 <= index < len(rules) else "?"
            categories[category][LEVELS.get(level, "warnings")] += 1
            want = tracked.get(rule, {}).get("severity")
            if rule.startswith("FP") and level != want:
                wrong_levels[name].append(f"{describe(line, rule, bool(locations))} is {level}, release tracking says {want}")
    return found, levels, categories, wrong_levels, rule_mismatches(sarif, tracked)


def split(counts):
    """'Functional: 3 errors; Unions: 2 warnings' for the levels by category of a project."""
    parts = []
    for category, number in sorted(counts.items()):
        listed = ", ".join(f"{number[level]} {level if number[level] > 1 else level[:-1]}"
                           for level in ("errors", "warnings", "infos") if number.get(level, 0))
        parts.append(f"{category}: {listed}")
    return "; ".join(parts) or "nothing"


def print_expected():
    """Prints what the comments ask for. A rule counts at its default severity; other IDs count as warnings."""
    tracked = tracking()
    totals = Counter()
    for project in PROJECTS:
        marks = expected(project)
        counts = Counter()
        rows = []
        for name, file_marks in sorted(marks.items()):
            ids = Counter(rule for (_, rule, _), number in file_marks.items() for _ in range(number))
            errors = sum(number for rule, number in ids.items() if tracked.get(rule, {}).get("severity") == "error")
            counts.update(errors=errors, warnings=sum(ids.values()) - errors)
            listed = ", ".join(f"{rule} x{number}" for rule, number in sorted(ids.items())) or "-"
            rows.append(f"  {name:<48} E{errors} W{sum(ids.values()) - errors}  {listed}")
        totals.update(counts)
        print(f"{project}: {counts['errors']} errors, {counts['warnings']} warnings, 0 infos expected")
        print("\n".join(rows))
    print(f"\nExpected lines of `dotnet build Demo.slnx`: {totals['warnings']} Warning(s), {totals['errors']} Error(s)")


def main():
    arguments = set(sys.argv[1:])
    if "--expected" in arguments:
        print_expected()
        return 0
    exit_code, build_lines = None, []
    if "--no-build" not in arguments:
        exit_code, build_lines = build()

    summary = {"build": build_lines, "exit": exit_code, "projects": {}}
    all_as_expected = True
    tracked = tracking()
    descriptor_mismatches = set()
    for project in PROJECTS:
        marks = expected(project)
        found, levels, categories, wrong_levels, mismatches = reported(project, tracked)
        descriptor_mismatches.update(mismatches)
        rows = []
        for name in sorted(set(marks) | set(found)):
            want, got = marks.get(name, Counter()), found.get(name, Counter())
            missing = sorted((want - got).elements())
            unexpected = sorted((got - want).elements())
            rows.append({
                "file": name,
                "errors": levels[name]["errors"],
                "warnings": levels[name]["warnings"],
                "infos": levels[name]["infos"],
                "ids": dict(sorted(Counter(rule for (_, rule, _), count in got.items() for _ in range(count)).items())),
                "missing": [describe(*key) for key in missing],
                "unexpected": [describe(*key) for key in unexpected],
                "wrong_level": wrong_levels[name],
                "as_expected": not missing and not unexpected and not wrong_levels[name],
            })
            all_as_expected &= rows[-1]["as_expected"]
        summary["projects"][project] = {
            "errors": sum(row["errors"] for row in rows),
            "warnings": sum(row["warnings"] for row in rows),
            "infos": sum(row["infos"] for row in rows),
            "by_category": {category: dict(number) for category, number in sorted(categories.items())},
            "files": rows,
        }
    build_mismatches = []
    for line in build_lines:
        match = BUILD_COUNT.fullmatch(line)
        if match:
            level = match[2].lower() + "s"
            displayed = sum(project[level] for project in summary["projects"].values())
            if displayed != int(match[1]):
                build_mismatches.append(f"Build reports {match[1]} {level}. The demo files account for {displayed}.")
    errors = sum(project["errors"] for project in summary["projects"].values())
    if exit_code is not None and exit_code != (1 if errors else 0):
        build_mismatches.append(f"Build exits {exit_code} with {errors} errors in the demo files.")

    build_mismatches += sorted(descriptor_mismatches)
    all_as_expected &= not build_mismatches
    summary["build_mismatches"] = build_mismatches
    summary["as_expected"] = all_as_expected

    if "--json" in arguments:
        print(json.dumps(summary, indent=2))
    else:
        if exit_code is not None:
            print("dotnet build: exit", exit_code)
        for line in build_lines:
            print("dotnet build:", line)
        for mismatch in build_mismatches:
            print(mismatch)
        for project, data in summary["projects"].items():
            print(f"\n{project}: {data['errors']} errors, {data['warnings']} warnings, {data['infos']} infos"
                  f" ({split(data['by_category'])})")
            for row in data["files"]:
                ids = ", ".join(f"{rule} x{count}" for rule, count in row["ids"].items()) or "-"
                state = "ok      " if row["as_expected"] else "MISMATCH"
                print(f"  {state} {row['file']:<48} E{row['errors']} W{row['warnings']} I{row['infos']}  {ids}")
                for item in row["missing"]:
                    print(f"           expected but not reported: {item}")
                for item in row["unexpected"]:
                    print(f"           reported but not expected: {item}")
                for item in row["wrong_level"]:
                    print(f"           reported at another level: {item}")
        print("\nRESULT:", "everything as expected" if all_as_expected else "MISMATCH, see above")
    return 0 if all_as_expected else 1


if __name__ == "__main__":
    sys.exit(main())
