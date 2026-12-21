# Agent harness evaluations

This directory contains Vally evaluations for repository-owned Copilot instructions, skills, agents, and prompts.

## Layout

- `instructions/<id>/eval.yaml` evaluates a repository instruction file.
- `skills/<skill-name>/eval.yaml` evaluates `.agents/skills/<skill-name>/SKILL.md`.
- `agents/<id>/eval.yaml` evaluates `.github/agents/<path>.agent.md` or `.md`.
- `prompts/<id>/eval.yaml` evaluates `.github/prompts/<path>.prompt.md`.

Component IDs and eval paths are derived from these conventions. Nested instruction, agent, or prompt paths use `--` between path segments.

MCP servers, plugins, and agentic workflows are outside behavioral-eval coverage. Prefer shared plugins over repository-owned MCP servers or skills when one owns the capability. This repository enables `dotnet`, `dotnet-test`, `dotnet-diag`, `dotnet-msbuild`, and `dotnet-nuget` from `dotnet/skills`, plus `dotnet-helix`, `dotnet-codeflow`, and `dotnet-dnceng` from `dotnet/arcade-skills`. `dotnet-msbuild` supplies binlog tooling; enabling Arcade's `dotnet-binlog` too would register a second MCP named `binlog`. The Microsoft Docs plugin supplies the Microsoft Learn MCP endpoint and its usage skills. `eng/common/AGENTS.md` is generated Arcade guidance and is also outside the inventory.

## Authoring rules

Every stimulus must:

1. Set a positive `defaults.runs`. Use a parameterized default such as `${RUNS=5}` when local `--runs` overrides should be supported.
2. Declare the evaluated customization in the eval's root `agent_environment`: use `skills` for a skill and `files` for instructions, agents, or prompts.
3. Use stimulus-level `agent_environment.files` when repository inputs are needed. `src` is relative to the eval file; `dest` is relative to the isolated workspace.
4. Add a `token-budget` grader to every stimulus. Graders are required by default; use `must_pass: false` only for advisory checks.
5. Use deterministic graders for objective requirements and one `prompt` grader with explicit judging instructions and `scoring: scale_1_5` for semantic quality. Give partial credit for useful work and reserve 5 for complete, evidence-backed work. If the control consistently reaches 5, make the task more discriminating rather than adding arbitrary grader requirements. Avoid regexes that repeat the rubric or require exact wording.
6. Present a realistic task without disclosing its solution. Prompts may name input files, proposed code, fixed artifact IDs, and required output paths, but must not state the expected diagnosis, owning symbol or stage, implementation mechanism, or regression-test design. Do not tell the agent to invoke the evaluated skill; treatment activation is runner-owned. Keep expected facts in the rubric and grade observable output that the prompt did not supply.
7. Use self-contained source and test snapshots for proposed changes, not `.diff` or `.patch` input fixtures. When comparison with prior behavior is necessary, freeze both `before/` and `proposed/` snapshots together; do not pair a frozen proposal with a live repository baseline. Generated trial workspace patches are output evidence, not eval fixtures.
8. Keep fixture context independent of repository revisions: do not cite commit IDs, commit URLs, or `git show` instructions to supply missing behavior. Include the required source in the staged snapshots. Source-path provenance is sufficient; do not maintain byte-hash tables for fixture copies. Immutable action pins in workflow code and saved trial evidence hashes serve different purposes and are not fixture provenance.

The runner passes declared input files from the evaluated commit to Vally, which validates and stages them in an isolated workspace. Inputs are optional.

Skill evals load only their target skill. Do not add `skill-invocation` graders: shared graders score both variants, while the runner separately requires the exact target skill's activation in every treatment trial. The checked-in Vally experiment clears root `skills` and `files` for the unskilled control while the treatment inherits the eval's root environment.

 Keep only the target instruction in the eval root environment; stage source inputs and other repository guidance per stimulus so the control does not inherit the treatment.

## Acceptance

Pull request, post-merge harness, and manual evaluation use `vally experiment run` to execute the configured unskilled-control and treatment trials, then use `vally compare` to judge paired trajectories. For each stimulus, the treatment's mean prompt grade must be strictly higher than the control's over matched trials. Ties fail, including ties at 5/5. Individual native pass flags and other graders are reported for diagnosis; pass `--require-pass` locally to also require every treatment trial to pass native Vally grading. Comparison judging must complete, every skill treatment trial must invoke the target skill, and `--fail-on-regression` rejects a statistically significant treatment regression.

Candidates using the older runner retain its `--require-pass` native-grading gate and legacy report format rather than requiring paired prompt grades that it does not produce.

Control trials must complete execution and grading, but may receive failing grades. Fully graded experiments proceed to comparison even when either variant has failing grades; missing trials and execution or grader errors remain errors.

### Comparison evidence

The wrapper prepares separate `comparison-input/control/results.jsonl` and `comparison-input/treatment/results.jsonl` files before calling `vally compare`. Vally compares trajectory output, metrics, and timelines, not workspace files or patches. Its comparison CLI constructs its own judge config; stimulus `grader.config.prompt` and workspace-evidence selections do not configure that comparison. The wrapper forwards `defaults.judge_reasoning_effort` to comparison and supports `--judge-reasoning-effort`; reasoning effort does not increase evidence budgets.

Preparation includes explicit text-output requests such as `Write analysis.md`, `Create reports/review.md`, or `Save the report to report.md`, plus exact paths from `trajectory.stimulus.graders` of type `file-matches`. Paths shared by requests or graders are deduplicated and sorted. Preparation matches the result's `itemId` to saved trial `metadata.json` and reads that trial's final `workspace.patch`. Git's native, NUL-delimited `apply --numstat` output validates selected paths and each selected file section; no diff hunks are parsed by the wrapper. Only selected paths are applied in an empty temporary directory with isolated configuration. Newly created UTF-8 files are included as complete final content. An updated graded file such as a staged C# test is included as its actual unified diff when baseline contents are unavailable, explicitly labelled as a diff, NOT complete final content. Requested reports still require successful reconstruction and fail closed on baseline-dependent updates, even when also graded. Artifacts appear first in the copied trajectory's `output`, followed by the unchanged original final response. Grades, events, metrics, provenance, and original experiment files are not modified. Candidate checkout paths, trajectory `workDir`, and paths supplied in metadata are never used as evidence sources; staged inputs are not reread from mutable source checkouts.

Both runs use the same evidence policy. Reports are retained in full, not truncated to fit one judge read. Outputs over a 12,000-character single-read target are audited as requiring ranged reads; only the 1,000,000-character safety ceiling aborts preparation. If a requested or graded path has no change in the saved patch, its contents are explicitly marked unavailable: the artifact may be absent or unchanged. This preserves valid low-scoring controls without inventing evidence or rereading the candidate checkout. Missing native trial metadata or patches, unsafe paths, symlinks or junctions, submodules, binary patches, duplicate identities or sections, and malformed patches still fail preparation. Patches are limited to 8 MiB and 256 native file sections. Deletions, renames, copies, and baseline-dependent mode changes are unsupported. Exact grader paths, not globs, are required. Explicit report requests recognize `.md`, `.txt`, `.json`, `.patch`, or `.diff` filenames in write/create/save/produce/update directives. Ungraded source outputs are not inferred from links or tool calls.

`comparison-input/preparation.json` records source hashes, requested and graded paths, artifact kinds (`final-content`, `diff`, or `unavailable`), output lengths, and whether ranged reads are needed. Original results and patches remain the audit source; grades, timelines, completion, activation, regression, and conservative position-swap gates are unchanged. Preparation neither regrades nor selects favorable verdicts. It does not control the judge's read order or its 64,000-character total retrieval budget. Fewer inconsistent behavioral verdicts require a behavioral rerun to establish; unit tests verify evidence delivery and policy preservation.

**Agent Harness Coverage** runs on `pull_request` without evaluation secrets. It validates the harness and lists affected components in the job summary. Its separate notification workflow checks the current PR through the GitHub API and explains when evaluation must be triggered by a maintainer or deferred until after merge.

**Agent Harness Evaluation** uses `pull_request_target` for PR events and the `COPILOT_CLI_TOKEN` secret for Vally trials and judges. It selects components independently of coverage and runs automatically when a non-draft PR from an author with write access is opened, reopened, or marked ready for review. Pre-merge runs use the target commit's runner, SDK setup, and dependencies. Fork PRs can also be evaluated manually by an authorized user.

A contributor with write access can comment `/eval` to run all affected components or `/eval <component>` to run one. For fork PRs, include the full head SHA as shown in the reminder. To select an earlier candidate, use `/eval <full-sha>` or `/eval <component> <full-sha>`.

## Local validation

From the repository root in PowerShell:

```powershell
# Restore the repository-managed .NET SDK and build dependencies.
.\restore.cmd

# Use the repository-managed .NET SDK.
. .\activate.ps1

Set-Location eng\harness-evaluation

# Install the Vally toolchain.
npm ci

# Exercise component discovery, selection, experiment output, and timeout logic.
npm test

# Check customization coverage and strict-lint all skills and source eval specifications.
npm run lint

# Run the configured treatment and control trials, then compare quality and token use.
node src/cli.mjs eval <component-id> --workers 1 [--require-pass] [--runs 5] [--model <model-name>] [--judge-model <model-name>] [--judge-reasoning-effort medium] [--judge-timeout 10m] [--scoring-timeout 10m] [--timeout 30m]
```

Set each stimulus's `constraints.max_duration` fallback to five times its slowest observed trial, rounded up to the next five-minute boundary.

### Timeout and recovery controls

`--timeout <duration>` overrides the per-trial agent execution limit, not the duration of the whole experiment. Every stimulus parameterizes `constraints.max_duration` with `${EVAL_TIMEOUT=<existing-limit>}`. The CLI passes `EVAL_TIMEOUT` to Vally so the override replaces every stimulus limit; without it, each original fallback is preserved.

`--scoring-timeout <duration>` overrides the eval's `scoring.timeout: ${SCORING_TIMEOUT=10m}` through Vally parameters. This is the total grading budget per stimulus, covering evidence preparation and all graders, not the agent execution limit or the entire experiment.

`--judge-timeout <duration>` overrides the harness default `defaults.judge_timeout: ${JUDGE_TIMEOUT=10m}`. It limits each Copilot SDK judge call, during both grading and paired comparison. This is not a total grading budget: grading uses the smaller of this limit and the remaining `scoring.timeout` budget, and native scoring cancellation remains active. Raising only the judge timeout cannot extend a shorter scoring budget; raise both flags when needed. Paired comparison does not consume `scoring.timeout`.

All three flags accept positive durations such as `30s`, `10m`, or `1h` within Node's timer range. Vally scales its comparison and retry budgets based on the configured per-judge timeout. For example:

```powershell
node src/cli.mjs eval query-pipeline --judge-timeout 15m --scoring-timeout 20m --timeout 30m --workers 1 --require-pass
```

Retry only execution or grader infrastructure failures, never valid low grades. Offline regrading must use the original saved rubric, trajectory, inputs, and final workspace patch. A later input-file timestamp alone is not evidence of changed content: complete captured file reads can reconstruct and verify the original bytes. Preserve original results, replace only failed grader results in a separate recovery copy, retain static grades and activation/completion gates, and recompute comparisons from that copy.

The evals need no running emulator or database. Do not launch infrastructure or execute functional tests during this eval.

Behavioral runs use the Copilot SDK and require a valid local Copilot login or `COPILOT_GITHUB_TOKEN`. Results are written below `artifacts/TestResults/harness-evaluation/<component-id>/` as one timestamped experiment containing separate `control` and `treatment` variants, plus `comparison.jsonl`. They may contain prompts, model output, and tool payloads; do not commit them.

All evals default to `gpt-6.1-terra` for agent execution and `gpt-6.1-sol` with `low` reasoning effort for grading and paired comparison. Use `--model`, `--judge-model`, and `--judge-reasoning-effort` to override these defaults locally.

### Agent execution

`cli.mjs eval` produces large progress and grading reports. Agents must use their execution environment's background mode and redirect stdout and stderr to files; do not stream command output into the conversation context. A PowerShell fallback from `eng/harness-evaluation` is:

```powershell
$component = '<component-id>'
$logDirectory = '..\..\artifacts\TestResults\harness-evaluation-logs'
New-Item -ItemType Directory -Force $logDirectory | Out-Null

$process = Start-Process node -ArgumentList @(
    'src/cli.mjs', 'eval', $component,
    '--workers', '1', '--require-pass', '--runs', '5'
  ) -RedirectStandardOutput (Join-Path $logDirectory "$component.log") `
    -RedirectStandardError (Join-Path $logDirectory "$component.err.log") `
    -PassThru
$process.Id
```

Wait for process completion or a terminal completion notification; do not repeatedly poll or print the growing log. The component artifact root is `..\..\artifacts\TestResults\harness-evaluation\<component-id>`. Then inspect, in order:

1. `validation.json` for native treatment grading and skill activation.
2. `comparison.jsonl` for aggregate quality, grader flips, and token deltas.
3. The newest timestamped experiment's `control/results.jsonl` and `treatment/results.jsonl` for per-stimulus failures.
4. The redirected `.err.log`, then targeted lines from `.log`, only when the summary artifacts are missing or incomplete.

Project only the fields needed for diagnosis. Do not dump complete `results.jsonl`, `events.jsonl`, workspace patches, or redirected logs into the conversation context.

The runner defaults to one active trial per component. GitHub Actions parallelizes separate component jobs, so increasing Vally workers would multiply concurrent Copilot sessions and can cause session destruction or rate limiting.

Before accepting a new or materially changed eval, inspect both arms and `comparison.jsonl`. A control that consistently matches or beats the treatment means the eval is not discriminating enough.

Repository skills must demonstrate comparative value, not merely pass their treatment rubric. If a skill consistently fails five-run comparison evals and can't be reasonably improved, remove both the skill directory and its paired eval rather than weakening its graders. Move its paired eval stimuli to `eng\harness-evaluation\instructions\copilot-instructions\`.

## Adding components

- **Skill:** add `.agents/skills/<name>/SKILL.md` and `eng/harness-evaluation/skills/<name>/eval.yaml`.
- **Instruction, agent, or prompt:** add the customization and a same-ID eval under the corresponding `eng/harness-evaluation/` directory.
- Agentic workflows and their eval files are excluded from harness discovery and validation.

The required coverage workflow rejects missing evals for supported components and orphaned evals in supported categories. MCP, plugin, and agentic-workflow changes do not require eval coverage.
