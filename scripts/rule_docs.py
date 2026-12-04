"""Hold the playbook, the rule files and release tracking to one catalog (CLAUDE.md, "Rule catalog").

`make docs` runs this script. It fails, naming the file, when

- the catalog in CLAUDE.md, the files under docs/rules and release tracking do not name the same rules, or a rule's
  category, default severity or title differs between them;
- a rule's file lacks its heading, its category line, or its **Reports.** or **At.** paragraph;
- a relative link in CLAUDE.md, README.md, demo/FINDINGS.md or under docs points at a missing file or heading;
- a tracked file names a document under docs that does not exist, or cites a section of CLAUDE.md that is not there.
  The rule text moved from CLAUDE.md into docs/rules and docs/model on 2026-12-04;
- CLAUDE.md is larger than LIMIT bytes.

LIMIT: Claude Code loads CLAUDE.md into every session that starts in the repository, also one that works on something
else. agy cuts a rule file that it loads by itself at 24,000 bytes (its docs/rules.md, read on 2026-12-04), so the
limit leaves 2,000 bytes of room below that.
"""

import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIMIT = 22_000
RULES = ROOT / "docs/rules"
TRACKING = [ROOT / f"ANcpLua.Fprog.Analyzers/AnalyzerReleases.{name}.md" for name in ("Shipped", "Unshipped")]
LINKED = ["CLAUDE.md", "README.md", "demo/FINDINGS.md"]
# CHANGELOG.md records what a release said when it shipped, so it keeps its old section names.
HISTORY = {"CHANGELOG.md"}


def tracked():
    """The latest row of each rule: category, default severity and title (the notes column)."""
    rules = {}
    for path in TRACKING:
        kind = ""
        for line in path.read_text().splitlines():
            if line.startswith("### "):
                kind = line[4:].strip()
            row = re.match(r"^\s*(FP\w+)\s*\|(.*)$", line)
            if row is None:
                continue
            cells = [cell.strip() for cell in row.group(2).split("|")]
            if kind == "Removed Rules":
                rules.pop(row.group(1), None)
            else:
                rules[row.group(1)] = (cells[0], cells[1], cells[-1])
    return rules


def anchor(title):
    """The fragment GitHub gives a heading: lower case, punctuation dropped, spaces as hyphens."""
    return re.sub(r"[^a-z0-9 _-]", "", title.lower()).replace(" ", "-")


def headings(path):
    return {anchor(m.group(1)) for m in re.finditer(r"(?m)^#{1,6} (.+)$", path.read_text())}


def links(text):
    """Relative link targets outside code spans, where brackets and parentheses are code."""
    prose = re.sub(r"`[^`\n]*`", "", text)
    for target in re.findall(r"\[[^\]\n]*\]\(([^)\s]+)\)", prose):
        if not re.match(r"[a-z][a-z0-9+.-]*:", target):
            yield target


def main():
    problems = []
    playbook = (ROOT / "CLAUDE.md").read_text()
    rules = tracked()

    # One catalog: release tracking, the playbook's index and the rule files.
    index = {
        m.group(1): (m.group(2), m.group(3), m.group(4))
        for m in re.finditer(r"(?m)^\| \[(FP\w+)\]\(([^)]+)\) \| (.+?) \| (.+?) \|$", playbook)
    }
    files = {path.stem: path for path in sorted(RULES.glob("FP*.md"))}
    for name, found in (("the catalog in CLAUDE.md", index), ("docs/rules", files)):
        for rule in sorted(rules.keys() - found.keys()):
            problems.append(f"{rule} is in release tracking and missing from {name}")
        for rule in sorted(found.keys() - rules.keys()):
            problems.append(f"{rule} is in {name} and missing from release tracking")
    for rule, (category, severity, title) in sorted(rules.items()):
        kind = f"`{category}`, {severity}"
        if rule in index and index[rule] != (f"docs/rules/{rule}.md", kind, title):
            problems.append(f"CLAUDE.md: the row of {rule} differs from release tracking: "
                            f"expected docs/rules/{rule}.md, {kind}, {title}")
        if rule in files:
            text = files[rule].read_text()
            where = files[rule].relative_to(ROOT)
            if not text.startswith(f"# {rule}: {title}\n\n{kind}.\n"):
                problems.append(f"{where}: expected to start with '# {rule}: {title}' and the line '{kind}.'")
            for part in ("**Reports.** ", "**At.** "):
                if f"\n{part}" not in text:
                    problems.append(f"{where}: no paragraph that starts with {part.strip()}")

    # Every relative link resolves to a file, and its fragment to a heading there.
    documents = [ROOT / name for name in LINKED] + sorted((ROOT / "docs").rglob("*.md"))
    count = 0
    for document in documents:
        for target in links(document.read_text()):
            count += 1
            path, _, fragment = target.partition("#")
            aim = (document.parent / path).resolve() if path else document
            where = document.relative_to(ROOT)
            if not aim.exists():
                problems.append(f"{where}: the link {target} points at a missing file")
            elif fragment and aim.suffix == ".md" and fragment not in headings(aim):
                problems.append(f"{where}: the link {target} names no heading of {aim.relative_to(ROOT)}")

    # Source comments and other documents cite a document by path, and CLAUDE.md by a section it still has.
    sections = {m.group(1) for m in re.finditer(r"(?m)^#{1,6} (.+)$", playbook)}
    listed = subprocess.run(
        ["git", "ls-files", "-co", "--exclude-standard"], cwd=ROOT, capture_output=True, text=True, check=True
    ).stdout.splitlines()
    for name in listed:
        path = ROOT / name
        if name in HISTORY or not path.is_file() or path == Path(__file__).resolve():
            continue
        try:
            text = path.read_text()
        except UnicodeDecodeError:
            continue
        for cited in sorted(set(re.findall(r"\bdocs/(?:(?:rules|model)/[\w.#-]+?|[A-Z][A-Za-z.]*?)\.md\b", text))):
            if "#" not in cited and not (ROOT / cited).exists():
                problems.append(f"{name}: names {cited}, which does not exist")
        for section in sorted(set(re.findall(r'CLAUDE\.md,? "([^"]+)"', text))):
            if section not in sections:
                problems.append(f'{name}: cites CLAUDE.md, "{section}", which is not a section of CLAUDE.md')

    size = len(playbook.encode())
    if size > LIMIT:
        problems.append(f"CLAUDE.md has {size:,} bytes, more than {LIMIT:,}: move rule text into docs/rules or docs/model")

    for problem in problems:
        print(problem, file=sys.stderr)
    if problems:
        sys.exit(f"rule documents: {len(problems)} problem(s)")
    print(f"rule documents: {len(rules)} rules, {count} links, CLAUDE.md {size:,} of {LIMIT:,} bytes")


if __name__ == "__main__":
    main()
