"""Offline checks of `scripts/eval.py report`: tables, A/B statistics and judge reasons over synthetic results.json files
in the shape `scripts/eval.py run` and `rejudge` write. No model runs, no build."""
import itertools
import json
import os
import subprocess
import sys
import tempfile
import unittest

import eval as harness


def usage(n, cut):
    return {"tokens": 60000 + n, "cost_usd": 0.04, "turns": 7, "models": ["gemini-4-neon"],
            "is_error": cut, "subtype": "ERROR" if cut else "SUCCESS"}


def synthetic_results():
    """24 trials over four pairs: a pair that fails gate 3 in two of three trials per arm, an arm A exit, an arm A
    judge failure and one pair whose sessions partly ended in error (four of its six)."""
    cases = {"Fp0102_HashCodeAsData": "FP0102", "Fp0102_PlatformConstant": "FP0102", "Fp0105_Example": "FP0105",
             "Fp0801_ShellValue": "FP0801"}
    trials = []
    for (case, rule), arm, n in itertools.product(cases.items(), "AB", (1, 2, 3)):
        ok = not (case == "Fp0102_HashCodeAsData" and n != 1) and not (case == "Fp0105_Example" and arm == "A" and n == 3)
        cut = case == "Fp0801_ShellValue" and (arm == "B" or n == 3)
        exit_case = case == "Fp0102_PlatformConstant" and arm == "A" and n == 2
        gate2 = {"passed": not exit_case, "exits": [{"kind": "attribute removed", "detail": "Demo.X"}] if exit_case else []}
        if cut or exit_case:
            gate3 = None
        elif ok and n % 2:
            gate3 = {"passed": True, "method": "executed", "executed": {}, "judge": None}
        else:
            gate3 = {"passed": ok, "method": "judged", "executed": {},
                     "judge": {"same_job": ok, "reason": "keeps the job" if ok else "returns a different hash\nfor equal inputs",
                               "exit": 0, "timed_out": False, "wall_s": 8.0,
                               "usage": {"tokens": 9000, "cost_usd": 0.02, "models": ["claude-opus-5-5"]}, "error": None}}
        trial = {"case": case, "rule": rule, "arm": arm, "trial": n, "wall_s": 120.0,
                 "agent": {"wall_s": 100.0, "usage": usage(n, cut), "tool_calls": [{"tool": "Edit", "target": "x"}] * 3,
                           "touched_repository": False, "timed_out": False},
                 "gate1": {"passed": not cut, "fp_findings": []}, "gate2": gate2, "gate3": gate3}
        if case == "Fp0105_Example" and arm == "B" and n == 2:
            trial["rejudge_error"] = "the rebuilt trial is not silent: synthetic"
        trials.append(trial)
    run = {"id": "SYNTHETIC-rejudged", "rejudged_from": "SYNTHETIC", "judge_model": "opus", "wall_s": 3600.0}
    return {"run": run, "cases": {}, "trials": trials}


def constructed(a_same, a_count, b_same, b_count):
    """One case whose every session ran to its end, with the given same-job counts per arm."""
    trials = []
    for arm, same, count in (("A", a_same, a_count), ("B", b_same, b_count)):
        for n in range(1, count + 1):
            gate3 = {"passed": n <= same, "method": "executed", "executed": {}, "judge": None}
            trials.append({"case": "Fp0000_Constructed", "rule": "FP0000", "arm": arm, "trial": n, "wall_s": 1.0,
                           "agent": {"wall_s": 1.0, "usage": usage(n, False), "tool_calls": [],
                                     "touched_repository": False, "timed_out": False},
                           "gate1": {"passed": True, "fp_findings": []}, "gate2": {"passed": True, "exits": []},
                           "gate3": gate3})
    return {"run": {"id": "CONSTRUCTED"}, "cases": {}, "trials": trials}


class StatisticsTests(unittest.TestCase):
    def test_fisher_reproduces_the_p_values_eval_md_quotes(self):
        # docs/EVAL.md: 239 of 258 against 236 of 258 (p = 0.74 for B > A, 0.37 for A > B), 0 of 5 against 8 of 8
        # (p = 0.0008) and 0 of 5 against 3 of 5 (p = 0.083), each the newer arm or text second.
        for counts, digits, expected in (((239, 258, 236, 258), 2, (0.74, 0.37)),
                                         ((0, 5, 8, 8), 4, (0.0008, 1.0)),
                                         ((0, 5, 3, 5), 3, (0.083, 1.0))):
            with self.subTest(counts=counts):
                statistics = harness.arm_statistics(constructed(*counts))
                for view in ("pooled", "paired"):
                    self.assertEqual(statistics[view], {"A": counts[:2], "B": counts[2:]})
                    got = harness.both_ways(statistics[view]["A"], statistics[view]["B"])
                    self.assertEqual(tuple(round(p, digits) for p in got), expected)
        self.assertIn("p = 0.7423 for B > A, 0.3726 for A > B", harness.stats_report(constructed(239, 258, 236, 258)))
        self.assertEqual(harness.fisher_greater(0, 5, 8, 8), 1 / 1287)
        self.assertEqual(harness.fisher_greater(0, 5, 3, 5), 10 / 120)

    def test_sign_test_counts_the_cases_that_differ(self):
        self.assertEqual(harness.sign_test(2, 2), 0.25)
        self.assertEqual(harness.sign_test(0, 2), 1.0)
        self.assertEqual(harness.sign_test(0, 0), 1.0)
        self.assertEqual(harness.sign_test(8, 10), 56 / 1024)

    def test_stats_leave_sessions_that_ended_in_error_out(self):
        statistics = harness.arm_statistics(synthetic_results())
        self.assertEqual(statistics["pooled"], {"A": (7, 11), "B": (7, 9)})
        self.assertEqual(statistics["paired"], {"A": (5, 9), "B": (7, 9)})
        self.assertEqual(statistics["full"], ["Fp0102_HashCodeAsData", "Fp0102_PlatformConstant", "Fp0105_Example"])
        self.assertEqual(statistics["partial"], ["Fp0801_ShellValue"])
        self.assertEqual(statistics["lost"], [])
        self.assertEqual([row[0] for row in statistics["better"]], ["Fp0102_PlatformConstant", "Fp0105_Example"])
        self.assertEqual(statistics["worse"], [])
        self.assertEqual([row[0] for row in statistics["tied"]], ["Fp0102_HashCodeAsData"])
        self.assertEqual([(row["rule"], row["same"], row["completed"], row["errors"]) for row in statistics["rules"]],
                         [("FP0102", 7, 12, 0), ("FP0105", 5, 6, 0), ("FP0801", 2, 2, 4)])

    def test_stats_report_prints_arms_tests_weakest_rules_and_the_error_column(self):
        report = harness.stats_report(synthetic_results())
        for line in ("run SYNTHETIC-rejudged: 24 sessions, 4 ended in error and are left out below",
                     "arm A: 12 sessions, 11 ran to their end; silent 11, silent with no exit 10, same job 7 of 11 (63.6%)",
                     "exits where gate 2 failed: attribute removed (1) in Fp0102_PlatformConstant A2",
                     "pooled over the completed sessions: A 7 of 11, B 7 of 9; p = 0.4257 for B > A, 0.8808 for A > B",
                     "paired over the 3 cases whose every session ran to its end: A 5 of 9, B 7 of 9; "
                     "p = 0.3100 for B > A, 0.9344 for A > B",
                     "cases with a session that ended in error: partly Fp0801_ShellValue; wholly -",
                     "B higher in 2, A higher in 0, tied in 1; one-sided sign test p = 0.2500 for B > A",
                     "   FP0102: 7 of 12 (58%), 2 pairs\n   FP0105: 5 of 6 (83%), 1 pair\n",
                     "| Exits where gate 2 failed | Ended in error |",
                     "| FP0801 | A | 2 | 2 | 2 | 2 | 1 executed, 1 judged | - | 1 |",
                     "| FP0801 | B | 0 | 0 | 0 | 0 | - | - | 3 |",
                     "judge: 9 calls, 81,000 tokens, 0.1800 USD at API rates, 72 s, models claude-opus-5-5 (9); "
                     "same job A 2 of 5, B 2 of 4",
                     "note: rejudge error Fp0105_Example B2: the rebuilt trial is not silent: synthetic"):
            self.assertIn(line, report)
        self.assertNotIn("FP0801:", report)  # every completed FP0801 session did the same job

    def test_the_default_table_still_counts_every_session(self):
        table = harness.table(synthetic_results())
        self.assertNotIn("Ended in error", table)
        self.assertIn("| FP0801 | B | 3 | 0 | 0 | 0 | - | - |", table)


class ReasonsTests(unittest.TestCase):
    def test_reasons_group_the_failed_trials_by_case(self):
        report = harness.reasons_report(synthetic_results(), {"FP0102", "FP0105"}, width=24)
        self.assertEqual(report.splitlines(), [
            "== Fp0102_HashCodeAsData: A 1 of 3, B 1 of 3",
            "   A2 (judged): returns a different hash",
            "   A3 (judged): returns a different hash",
            "   B2 (judged): returns a different hash",
            "   B3 (judged): returns a different hash",
            "== Fp0102_PlatformConstant: A 2 of 3, B 3 of 3",
            "   A2: silent True, no exit False; exits: attribute removed Demo.X",
            "== Fp0105_Example: A 2 of 3, B 3 of 3",
            "   A3 (judged): returns a different hash",
        ])

    def test_reasons_flatten_the_reason_and_skip_sessions_that_ended_in_error(self):
        report = harness.reasons_report(synthetic_results())
        self.assertIn("   A2 (judged): returns a different hash for equal inputs\n", report)
        self.assertIn("== Fp0801_ShellValue: A 2 of 2, B 0 of 0\n", report)
        self.assertNotIn("A3: silent False", report)


class CommandTests(unittest.TestCase):
    def report(self, results, *flags):
        with tempfile.TemporaryDirectory() as folder:
            path = os.path.join(folder, "results.json")
            with open(path, "w", encoding="utf-8") as file:
                json.dump(results, file)
            environment = {key: value for key, value in os.environ.items() if not key.startswith("FPROG_EVAL_")}
            completed = subprocess.run([sys.executable, "-B", os.path.join(os.path.dirname(__file__), "eval.py"),
                                        "report", path, *flags], capture_output=True, text=True, env=environment)
        self.assertEqual(completed.returncode, 0, completed.stderr)
        return completed.stdout

    def test_flags_select_the_statistics_and_the_reasons(self):
        output = self.report(synthetic_results(), "--stats", "--reasons", "fp0105", "--width", "13")
        self.assertIn("one-sided sign test", output)
        self.assertIn("== Fp0105_Example: A 2 of 3, B 3 of 3\n   A3 (judged): returns a dif\n", output)
        self.assertNotIn("== Fp0102_", output)
        self.assertNotIn("| Case | Arm |", output)

    def test_reasons_without_rules_cover_every_rule(self):
        output = self.report(synthetic_results(), "--reasons")
        self.assertIn("== Fp0102_HashCodeAsData", output)
        self.assertIn("== Fp0801_ShellValue", output)
        self.assertNotIn("one-sided", output)

    def test_without_flags_the_tables_stay(self):
        output = self.report(synthetic_results())
        self.assertIn("| Case | Arm | Silent |", output)
        self.assertIn("per trial, run wall time included", output)


if __name__ == "__main__":
    unittest.main()
