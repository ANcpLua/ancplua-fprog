DOTNET ?= dotnet
JQ ?= jq
JB ?= $(DOTNET) tool run jb
REF ?= $(DOTNET) tool run ref

SLN := ancplua-fprog.slnx
ANALYZER_PROJ := ANcpLua.Fprog.Analyzers/ANcpLua.Fprog.Analyzers.csproj
TEST_PROJ := ANcpLua.Fprog.Analyzers.Tests
ANALYZER_OUT := artifacts/analyzer
ANALYZER_DLL := $(ANALYZER_OUT)/ANcpLua.Fprog.Analyzers.dll
PACKAGE_OUT := artifacts/package

.DEFAULT_GOAL := help
.PHONY: help tools member-table build test test-rule inspect verify-dll check pack manifest

help: ## List the targets
	@grep -E '^[a-z-]+:.*## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*## "}; {printf "  %-12s %s\n", $$1, $$2}'

tools: ## Restore the pinned local tools (jb, ref)
	$(DOTNET) tool restore

member-table: ## Compare the member table with the candidates of the pinned SDK's reference pack
	python3 -B scripts/member_table.py

build: ## Build the solution with warnings as errors
	@mkdir -p artifacts
	$(DOTNET) build $(SLN) -c Release -warnaserror "-bl:artifacts/build-{}.binlog"

test: ## Run all tests
	@set -eu; mkdir -p artifacts; results=$$(mktemp -d artifacts/test-results.XXXXXX); \
	$(DOTNET) test --solution $(SLN) -c Release --report-trx --results-directory "$$results" "-bl:artifacts/test-{}.binlog"

# RULE=FP0302 selects the class Fp0302Tests.
RULE ?=
test-rule: ## Run the tests of one rule's test class: make test-rule RULE=FP0302
	@case '$(RULE)' in FP[0-9][0-9][0-9][0-9]) ;; *) echo "usage: make test-rule RULE=FP0302" >&2; exit 2;; esac
	$(DOTNET) test --project $(TEST_PROJ) -c Release --filter 'ClassName=ancplua_fprog.Tests.Rules.Fp$(RULE:FP%=%)Tests'

inspect: tools ## Show InspectCode suggestions and fail on warnings or errors
	@mkdir -p artifacts
	@rm -f artifacts/inspectcode.sarif
	$(JB) inspectcode $(SLN) --swea --severity=SUGGESTION --output=artifacts/inspectcode.sarif
	@$(JQ) -ersf scripts/inspectcode.jq artifacts/inspectcode.sarif

verify-dll: tools ## Check the analyzer binary with RefTrace
	@set -eu; mkdir -p $(ANALYZER_OUT); \
	$(DOTNET) build $(ANALYZER_PROJ) -c Release -warnaserror -o $(ANALYZER_OUT); \
	$(REF) check $(ANALYZER_PROJ) --forbid-package 'Microsoft.CodeAnalysis.Workspaces*'; \
	$(REF) reflection $(ANALYZER_DLL) --fail-on-findings; \
	$(REF) assembly $(ANALYZER_DLL) --json > artifacts/analyzer-assembly.json

check: member-table build test inspect verify-dll ## The done gate: everything must pass
	@echo "check passed"

pack: ## Pack the analyzer NuGet package into artifacts/package
	$(DOTNET) pack $(ANALYZER_PROJ) -c Release -warnaserror -o $(PACKAGE_OUT)

manifest: ## Record commit, SDK and tool versions for this run
	@set -eu; mkdir -p artifacts; { \
	  echo "commit: $$(git rev-parse HEAD)"; \
	  echo "sdk: $$($(DOTNET) --version)"; \
	  date -u +"utc: %Y-%m-%dT%H:%M:%SZ"; \
	  $(DOTNET) tool list --local; \
	} > artifacts/run-manifest.txt; cat artifacts/run-manifest.txt

.PHONY: playground release
playground: ## Pack and run the analyzer package's production consumer tests locally
	python3 -B scripts/release.py local

release: ## Test a committed NuGet-Release on local main and push only if it passes
	python3 -B scripts/release.py local --push

# make eval spends tokens and its result varies between runs, so make check leaves it out (docs/EVAL.md).
RULES ?=
CASES ?=
TRIALS ?= 3
ARMS ?= A,B
MODEL ?= sonnet
JUDGE_MODEL ?= $(MODEL)
MAX_COST_USD ?= 0
# On the owner's Mac every eval session runs on the Vitals key anthropic-agents-token (the Anthropic sub grant), never on the
# subscription; where that file doesn't exist (cloud sessions, other machines) the account login stays (docs/EVAL.md).
FPROG_EVAL_API_KEY_FILE ?= $(wildcard $(HOME)/.config/vitals/anthropic-agents-token)
export FPROG_EVAL_API_KEY_FILE

.PHONY: eval
eval: ## Measure the messages: headless agents fix each demo case from its findings (spends tokens)
	python3 -B scripts/eval.py run --rules '$(RULES)' --cases '$(CASES)' --trials '$(TRIALS)' --arms '$(ARMS)' \
	  --model '$(MODEL)' --judge-model '$(JUDGE_MODEL)' --max-cost-usd '$(MAX_COST_USD)'
