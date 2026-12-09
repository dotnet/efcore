import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtemp, mkdir, readFile, rm, symlink, writeFile } from 'node:fs/promises';
import { createRequire } from 'node:module';
import { dirname, join, parse as parsePath } from 'node:path';
import { tmpdir } from 'node:os';
import { fileURLToPath, pathToFileURL } from 'node:url';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { createGraderRegistry, gradeTrajectory, hasGraderError, loadEvalWithParams, resolveGradingTimeoutMs } from '@microsoft/vally';
import { parse } from 'yaml';
import { prepareComparison } from '../src/comparison.mjs';
import { judgeTimeoutLimits, withJudgeTimeout } from '../src/judge-timeout.mjs';
import { initialize as initializeJudgeLoader, load as loadJudgeModule } from '../src/judge-timeout-loader.mjs';
import {
  defaultRepoRoot,
  discoverComponents,
  findExperimentRunDirectory,
  runVally,
  timeoutMilliseconds,
  validateComponentId,
  validateEval,
  validateInventory,
  validateOutputRoot,
  variantCompleted,
  variantInvokedSkill,
  variantPassed,
} from '../src/harness.mjs';

const workflow = parse(await readFile(new URL('../../../.github/workflows/agent-harness-evaluation.yml', import.meta.url), 'utf8'));
const coverageWorkflow = parse(await readFile(new URL('../../../.github/workflows/agent-harness-coverage.yml', import.meta.url), 'utf8'));
const metadataStep = workflow.jobs.discover.steps.find((step) => step.name === 'Update pull request metadata');

test('eval comments dispatch an optional full SHA after the command or component', async () => {
  const commandWorkflow = parse(await readFile(new URL('../../../.github/workflows/pr-comment-command.yml', import.meta.url), 'utf8'));
  const { script } = commandWorkflow.jobs.dispatch.steps[0].with;
  const sha = 'A'.repeat(40);
  const longSha = 'B'.repeat(64);
  for (const [body, commitSha, component, permission = 'write'] of [
    ['/eval', '', ''],
    ['/eval example', '', 'example'],
    [`/eval ${sha}`, sha.toLowerCase(), ''],
    [`/eval example ${longSha}`, longSha.toLowerCase(), 'example'],
    ['/eval example abc123'],
    [`/eval example ${sha} extra`],
    [`/eval ${sha}`, undefined, undefined, 'read'],
  ]) {
    const dispatches = [];
    const run = runInNewContext(`(async () => {\n${script}\n})()`, {
      context: {
        repo: { owner: 'dotnet', repo: 'efcore' },
        issue: { number: 123 },
        payload: { comment: { body, user: { login: 'commenter' } }, repository: { default_branch: 'main' } },
      },
      github: { rest: {
        repos: { getCollaboratorPermissionLevel: async () => ({ data: { permission } }) },
        actions: { createWorkflowDispatch: async ({ ref, inputs }) => dispatches.push({ ref, ...inputs }) },
      } },
    });
    if (permission === 'read') {
      await assert.rejects(run, /does not have permission/);
    } else {
      await run;
    }
    assert.deepEqual(dispatches, commitSha === undefined
      ? []
      : [{ ref: 'main', pull_request: '123', commit_sha: commitSha, component }], body);
  }
});

test('workflow leaves judge model selection to the eval defaults', () => {
  const evaluationStep = workflow.jobs.evaluate.steps.find((step) => step.name === 'Run treatment, unskilled control, and comparison');
  assert.doesNotMatch(evaluationStep.run, /--judge-model/);
});

const evalYaml = (
  name,
  grader = `      - type: output-contains\n        config:\n          substring: Anchor`,
  targetEnvironment = `agent_environment:\n  skills:\n    - ../../../../.agents/skills/example\n`,
) => `name: ${name}\ndefaults:\n  runs: \${RUNS=5}\n  judge_timeout: \${JUDGE_TIMEOUT=10m}\n  executor: mock\n${targetEnvironment}stimuli:\n  - name: inspect-anchor\n    prompt: Inspect src/EFCore/Anchor.cs and explain it.\n    constraints:\n      max_turns: 10\n      max_tokens: 5000\n      max_duration: \${EVAL_TIMEOUT=1m}\n    agent_environment:\n      files:\n        - src: src/EFCore/Anchor.cs\n          dest: src/EFCore/Anchor.cs\n    graders:\n${grader}\n      - type: token-budget\n        config:\n          max: 5000\nscoring:\n  timeout: \${SCORING_TIMEOUT=10m}\n  weights:\n    token-budget: 0.1\n    output-contains: 0.9\n  threshold: 0.75\n`;

async function makeRepo() {
  const root = await mkdtemp(join(tmpdir(), 'efcore-agent-eval-'));
  await mkdir(join(root, '.agents/skills/example'), { recursive: true });
  await mkdir(join(root, '.github/agents'), { recursive: true });
  await mkdir(join(root, '.github/workflows'), { recursive: true });
  await mkdir(join(root, 'src/EFCore'), { recursive: true });
  await mkdir(join(root, 'eng/harness-evaluation/skills/example'), { recursive: true });
  await mkdir(join(root, 'eng/harness-evaluation/instructions/copilot-instructions'), { recursive: true });

  await writeFile(join(root, '.agents/skills/example/SKILL.md'), '---\nname: example\ndescription: Example skill\n---\n');
  await writeFile(join(root, '.github/copilot-instructions.md'), '# Instructions\n');
  await writeFile(join(root, 'src/EFCore/Anchor.cs'), 'class Anchor {}\n');

  await writeFile(join(root, 'eng/harness-evaluation/skills/example/eval.yaml'), evalYaml('example'));
  await writeFile(
    join(root, 'eng/harness-evaluation/instructions/copilot-instructions/eval.yaml'),
    evalYaml('copilot-instructions', undefined, `agent_environment:\n  files:\n    - src: ../../../../.github/copilot-instructions.md\n      dest: .github/copilot-instructions.md\n`),
  );

  return root;
}

test('native Vally reports preserve the experiment and comparison contract', async () => {
  const root = await makeRepo();
  try {
    await writeFile(join(root, 'eng/harness-evaluation/skills/example/eval.yaml'),
      evalYaml('example').replace('  executor: mock', '  model: mock\n  executor: mock')
        .replace('src: src/EFCore/Anchor.cs', 'src: ../../../../src/EFCore/Anchor.cs'));
    const experimentPath = join(root, 'experiment.yaml');
    await writeFile(experimentPath, `name: report-contract
evals: ['eng/harness-evaluation/skills/example/eval.yaml']
vary: [/environment/skills]
baseline: control
variants:
  control:
    environment:
      skills: []
  treatment: {}
`);
    const outputRoot = join(root, 'artifacts/results');
    const execution = runVally(['experiment', 'run', experimentPath, '--output-dir', outputRoot,
      '--param', 'RUNS=1', '--workers', '1'], { cwd: root, judgeTimeout: '10m' });
    assert.equal(execution.status, 0, execution.stderr + execution.stdout);
    const experimentDirectory = await findExperimentRunDirectory(outputRoot);
    const planPath = join(experimentDirectory, 'plan-snapshot.json');
    const plan = JSON.parse(await readFile(planPath, 'utf8'));
    assert.equal(plan.type, 'experiment-plan-snapshot');
    assert.deepEqual(plan.evals.map((evalPlan) => evalPlan.variant).sort(), ['control', 'treatment']);
    assert.ok(plan.evals.every((evalPlan) => !evalPlan.failure), JSON.stringify(plan));
    for (const variant of ['control', 'treatment']) {
      const resultsPath = join(experimentDirectory, variant, 'results.jsonl');
      assert.equal(await variantCompleted(resultsPath, planPath, variant), true, await readFile(resultsPath, 'utf8'));
      assert.equal(await variantPassed(resultsPath,
        join(root, 'eng/harness-evaluation/skills/example/eval.yaml'), planPath, variant), true);
      const records = (await readFile(resultsPath, 'utf8')).split(/\r?\n/).filter(Boolean).map(JSON.parse);
      const trials = records.filter((record) => record.type === 'trial-result');
      assert.equal(trials.length, 1);
      const trial = trials[0];
      assert.equal(trial.status, 'success');
      assert.equal(trial.stimulus, 'inspect-anchor');
      assert.equal(trial.trialIndex ?? 0, 0);
      assert.equal(trial.experiment.variant, variant);
      assert.equal(typeof trial.trajectory.output, 'string');
      assert.ok(Number.isFinite(trial.trajectory.metrics.tokenUsage.totalTokens));
      assert.ok(Number.isFinite(trial.gradeResult.score));
      assert.ok(Array.isArray(trial.gradeResult.details));
    }
    const clientUrl = new URL('./graders/llm/llm-client.js', import.meta.resolve('@microsoft/vally')).href;
    const loaderPath = join(root, 'judge-loader.mjs');
    const fakeClientSource = `export async function createCopilotLlmClient() {
      return { supportsWorkspaceDelivery: true, shutdown() {}, judge: async (options) => {
        const timeoutMs = options.timeoutMs ?? 600_000;
        if (timeoutMs !== 600000) throw new Error('The comparison did not receive the extended judge timeout.');
        return { latencyMs: 0, args: {
          rubric_results: [{ criterion: 'Inspect the anchor.', winner: 'B', magnitude: 'much-better', reasoning: 'Contract probe.' }],
          overall_winner: 'B', overall_magnitude: 'much-better', overall_reasoning: 'Contract probe.'
        } };
      } };
    }`;
    await writeFile(loaderPath, `export async function load(url, context, nextLoad) {
      if (new URL(url).pathname === new URL(${JSON.stringify(clientUrl)}).pathname) {
        return { format: 'module', source: ${JSON.stringify(fakeClientSource)}, shortCircuit: true };
      }
      return nextLoad(url, context);
    }`);
    const preloadPath = join(root, 'preload.mjs');
    await writeFile(preloadPath, `import { register } from 'node:module';
      register(${JSON.stringify(pathToFileURL(loaderPath).href)}, import.meta.url);`);
    const comparisonPath = join(outputRoot, 'comparison.jsonl');
    const comparisonDirectory = await prepareComparison(experimentDirectory, join(outputRoot, 'comparison-input'));
    const comparisonResult = runVally(['compare', comparisonDirectory, '--output', comparisonPath], {
      cwd: root,
      judgeTimeout: '10m',
      env: { NODE_OPTIONS: `--import=${pathToFileURL(preloadPath).href}` },
    });
    assert.equal(comparisonResult.status, 0, comparisonResult.stderr + comparisonResult.stdout);
    const comparisons = (await readFile(comparisonPath, 'utf8')).split(/\r?\n/).filter(Boolean).map(JSON.parse);
    assert.equal(comparisons.length, 1);
    const comparison = comparisons[0];
    assert.equal(comparison.type, 'comparison');
    assert.equal(comparison.baseline, 'control');
    assert.equal(comparison.treatment, 'treatment');
    assert.equal(comparison.summary.trialCount, 1);
    assert.equal(comparison.summary.erroredCount, 0);
    for (const field of ['meanScore', 'wins', 'ties', 'losses']) {
      assert.ok(Number.isFinite(comparison.summary[field]), field);
    }
    assert.ok(comparison.summary.metricDeltas.some((metric) => metric.metric === 'totalTokens' && Number.isFinite(metric.mean)));
    assert.equal(comparison.stimuli[0].stimulusName, 'inspect-anchor');
    assert.equal(comparison.stimuli[0].trials[0].trialIndex, 0);
    assert.deepEqual(comparison.unmatchedBaseline, []);
    assert.deepEqual(comparison.unmatchedTreatment, []);

    for (const variant of ['control', 'treatment']) {
      await writeFile(join(comparisonDirectory, variant, 'results.jsonl'), 'Not original experiment results.\n');
    }
    const verifyStep = workflow.jobs.evaluate.steps.find((step) => step.name === 'Verify Vally reports');
    const verifyScript = verifyStep.run.match(/<<'EOF'\n([\s\S]*?)\nEOF/)[1];
    const validationPath = join(outputRoot, 'validation.json');
    const validation = { type: 'harness-validation', quality: { passed: true }, activation: { required: false, passed: true } };
    await writeFile(validationPath, JSON.stringify(validation));
    const githubOutput = join(root, 'github-output');
    const verify = (exitCode = '0') => spawnSync(process.execPath, ['--input-type=module', '-e', verifyScript], {
      encoding: 'utf8',
      env: { ...process.env, RESULT_ROOT: outputRoot, TRUSTED_ROOT: defaultRepoRoot,
        EVAL_EXIT_CODE: exitCode, GITHUB_OUTPUT: githubOutput },
    });
    const verification = verify();
    assert.equal(verification.status, 0, verification.stderr);
    assert.equal(await readFile(githubOutput, 'utf8'), 'status=passed\n');
    assert.match(verify('1').stderr, /exit code does not match/);
    await writeFile(validationPath, JSON.stringify({ ...validation, quality: { passed: false } }));
    const failedVerification = verify('1');
    assert.equal(failedVerification.status, 0, failedVerification.stderr);
    assert.match(await readFile(githubOutput, 'utf8'), /status=failed\n$/);

    const reportStep = workflow.jobs.evaluate.steps.find((step) => step.name === 'Report component result');
    const report = async (status = 'passed') => {
      const comments = [];
      const warnings = [];
      const AsyncFunction = Object.getPrototypeOf(async function () {}).constructor;
      await new AsyncFunction('require', 'process', 'context', 'github', 'core', reportStep.with.script)(
        createRequire(import.meta.url),
        { env: {
          RESULT_ROOT: outputRoot, TRUSTED_ROOT: defaultRepoRoot, PULL_REQUEST: '123',
          COMPONENT: 'example', EVAL_STATUS: status, HEAD_SHA: 'head',
        } },
        { repo: { owner: 'dotnet', repo: 'efcore' }, serverUrl: 'https://github.com', runId: 1 },
        {
          paginate: async () => [],
          rest: {
            issues: { listComments() {}, createComment: async (comment) => comments.push(comment) },
            repos: { getContent: async () => ({}) },
            search: { issuesAndPullRequests: async () => ({ data: { items: [] } }) },
          },
        },
        { info() {}, warning: (message) => warnings.push(message) },
      );
      assert.equal(comments.length, 1);
      return { body: comments[0].body, warnings };
    };
    const reported = await report();
    assert.deepEqual(reported.warnings, []);
    assert.match(reported.body, /Status: \*\*✅ passed\*\*/);
    assert.match(reported.body, /Model: \*\*`mock`\*\*/);
    assert.match(reported.body, /\| inspect-anchor \| 1\/1 \|/);
    assert.doesNotMatch(reported.body, /An error occurred/);
    assert.match((await report('failed')).body, /Status: \*\*❌ failed\*\*/);

    const duplicateDirectory = join(outputRoot, 'second-experiment');
    await mkdir(duplicateDirectory);
    await writeFile(join(duplicateDirectory, 'plan-snapshot.json'), JSON.stringify(plan));
    assert.match(verify().stderr, /Expected one Vally experiment.*found 2/);
    const duplicateReport = await report();
    assert.match(duplicateReport.body, /Status: \*\*error\*\*/);
    assert.match(duplicateReport.warnings.join('\n'), /Expected one Vally experiment.*found 2/);
    await rm(duplicateDirectory, { recursive: true });

    await rm(join(experimentDirectory, 'control', 'results.jsonl'));
    assert.notEqual(verify().status, 0);
    const missingReport = await report();
    assert.match(missingReport.body, /Status: \*\*error\*\*/);
    assert.match(missingReport.warnings.join('\n'), /Could not parse treatment grades:.*ENOENT/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('workflow publishes failed only for verified comparisons and error for incomplete evaluations', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-eval-status-'));
  try {
    const plan = join(root, 'run', 'plan-snapshot.json');
    const control = join(root, 'run', 'control', 'results.jsonl');
    const treatment = join(root, 'run', 'treatment', 'results.jsonl');
    await mkdir(dirname(control), { recursive: true });
    await mkdir(dirname(treatment), { recursive: true });
    await writeFile(plan, JSON.stringify({
      type: 'experiment-plan-snapshot',
      evals: ['control', 'treatment'].map(variant => ({
        variant, evalName: 'example', model: 'mock', runs: 1, plannedStimulusNames: ['anchor'],
      })),
    }));
    const trial = { type: 'trial-result', evalName: 'example', model: 'mock', stimulus: 'anchor',
      status: 'success', gradeResult: { score: 0 } };
    await writeFile(control, JSON.stringify(trial));
    const steps = workflow.jobs.evaluate.steps;
    const verify = steps.find(step => step.id === 'verify').run.match(/<<'EOF'\n([\s\S]*?)\nEOF/)[1];
    const report = steps.find(step => step.name === 'Report component result').with.script;
    const AsyncFunction = Object.getPrototypeOf(async function () {}).constructor;
    const validation = { type: 'harness-validation', quality: { passed: false }, activation: { required: false, passed: true } };
    const comparison = { type: 'comparison', summary: { erroredCount: 0, trialCount: 1, meanScore: 0, ciHigh: 0,
      wins: 0, ties: 1, losses: 0, metricDeltas: [{ metric: 'totalTokens', mean: 0 }] } };
    const validationFile = join(root, 'validation.json');
    const comparisonFile = join(root, 'comparison.jsonl');
    const output = join(root, 'github-output');
    const passingValidation = { ...validation, quality: { passed: true } };
    for (const [name, expected, diagnostic, status, valid, compared, treatmentTrial, currentPull,
      eventName = currentPull ? 'pull_request' : 'push'] of [
      ['partial', 'error', /comparison\.jsonl/, '1', null, null, trial],
      ['missing validation', 'error', /validation\.json/, '1', null, comparison, trial],
      ['execution error', 'error', /execution or grader errors/, '1', validation, comparison, { ...trial, status: 'error' }],
      ['grader error', 'error', /execution or grader errors/, '1', validation, comparison,
        { ...trial, gradeResult: { score: 0, details: [{ status: 'error' }] } }],
      ['comparison error', 'error', /complete comparison/, '1', validation,
        { ...comparison, summary: { ...comparison.summary, erroredCount: 1 } }, trial],
      ['completed threshold failure', '❌ failed', null, '1', validation, comparison, trial],
      ['completed pass after merge', '✅ passed', null, '0', passingValidation, comparison, trial],
      ['pre-merge result for an updated PR', 'stale', null, '0', passingValidation, comparison, trial,
        { state: 'open', head: { sha: 'new-head' } }],
      ['pre-merge result after closure', null, null, '0', passingValidation, comparison, trial,
        { state: 'closed', head: { sha: 'head' } }],
      ['manual pre-merge result after closure', null, null, '0', passingValidation, comparison, trial,
        { state: 'closed', head: { sha: 'head' } }, 'workflow_dispatch'],
      ['unexpected execution failure', 'error', /exit code does not match/, '1',
        { ...validation, quality: { passed: true } }, comparison, trial],
    ]) {
      await writeFile(treatment, JSON.stringify(treatmentTrial));
      if (valid) await writeFile(validationFile, JSON.stringify(valid));
      if (compared) await writeFile(comparisonFile, JSON.stringify(compared));
      await writeFile(output, '');
      const env = { ...process.env, RESULT_ROOT: root, TRUSTED_ROOT: defaultRepoRoot,
        EVAL_EXIT_CODE: status, GITHUB_OUTPUT: output, COMPONENT: 'example', HEAD_SHA: 'head', PULL_REQUEST: '123',
        PRE_MERGE: String(currentPull !== undefined) };
      const checked = spawnSync(process.execPath, ['--input-type=module', '-e', verify], { encoding: 'utf8', env });
      if (diagnostic) {
        assert.notEqual(checked.status, 0, name);
        assert.match(checked.stderr, diagnostic, name);
      } else {
        assert.equal(checked.status, 0, checked.stderr);
      }
      env.EVAL_STATUS = (await readFile(output, 'utf8')).trim().replace(/^status=/, '');
      const comments = [];
      await new AsyncFunction('require', 'process', 'context', 'github', 'core', report)(
        createRequire(import.meta.url), { env },
        { eventName, repo: { owner: 'dotnet', repo: 'efcore' }, serverUrl: 'https://github.com', runId: 1 },
        { paginate: async () => [], rest: {
          issues: { listComments() {}, createComment: async ({ body }) => comments.push(body) },
          pulls: currentPull && { get: async () => ({ data: currentPull }) },
          repos: { getContent: async () => ({}) },
          search: { issuesAndPullRequests: async () => ({ data: { items: [] } }) },
        } }, { info() {}, warning() {} },
      );
      assert.deepEqual(comments.map(body => body.split('\n')[3]),
        expected ? [`Status: **${expected}** for \`head\``] : [], name);
    }
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

async function writeSkillInvocationTrial(root, invokedSkill = 'example', eventType = 'skill.invoked') {
  const variantRoot = join(root, 'treatment');
  const trialDirectory = join(variantRoot, 'example', 'inspect-anchor', 'mock', '0');
  const trialId = 'example::treatment::mock::inspect-anchor::trial-0';
  await mkdir(trialDirectory, { recursive: true });
  await writeFile(join(variantRoot, 'results.jsonl'), `${JSON.stringify({
    type: 'trial-result',
    itemId: trialId,
    evalName: 'example',
    stimulus: 'inspect-anchor',
    status: 'success',
  })}\n`);
  await writeFile(join(trialDirectory, 'metadata.json'), `${JSON.stringify({
    evalName: 'example',
    variant: 'treatment',
    stimulusName: 'inspect-anchor',
    trialId,
  })}\n`);
  await writeFile(join(trialDirectory, 'events.jsonl'), `${JSON.stringify({
    type: eventType,
    data: { name: invokedSkill },
  })}\n`);
  return join(variantRoot, 'results.jsonl');
}

async function updateMetadata({
  comments = [], eventName = 'pull_request', action = 'opened', selected = ['query-pipeline'], draft = false,
  pull = { state: 'open', head: { sha: 'head' } },
} = {}) {
  const calls = [];
  const issues = Object.fromEntries(['listComments', 'getLabel', 'addLabels', 'createComment', 'updateComment', 'deleteComment']
    .map((method) => [method, async (parameters) => { calls.push({ method, ...parameters }); }]));
  await runInNewContext(`(async () => {\n${metadataStep.with.script}\n})()`, {
    context: { eventName, payload: { action }, repo: { owner: 'dotnet', repo: 'efcore' } },
    process: { env: {
      PULL_REQUEST: '123', SELECTED_COMPONENTS: JSON.stringify(selected), COMPONENT_FILTER: '', HEAD_SHA: 'head',
      PR_DRAFT: String(draft), PRE_MERGE: String(eventName === 'pull_request'),
    } },
    github: { rest: { issues, pulls: { get: async () => ({ data: pull }) } }, paginate: async () => comments },
    core: { info() {} },
  });
  return calls;
}

test('new PR commits post or update a reminder without starting behavioral evaluation', async () => {
  assert.ok(coverageWorkflow.on.pull_request.types.includes('synchronize'));
  assert.deepEqual(coverageWorkflow.permissions, { contents: 'read' });
  assert.ok(workflow.on.pull_request.types.includes('synchronize'));
  assert.match(workflow.jobs.evaluate.if, /needs\.discover\.outputs\.run_evaluation == 'true'/);

  const marker = '<!-- agent-harness-evaluation:rerun-required -->';
  const contributorComment = { id: 17, user: { login: 'contributor' }, body: marker };
  const botComment = { id: 18, user: { login: 'github-actions[bot]' }, body: `${marker}\nOld reminder` };
  const created = (await updateMetadata({ action: 'synchronize', comments: [contributorComment] }))
    .filter((call) => /^(create|update)Comment$/.test(call.method));
  assert.deepEqual(created.map((call) => call.method), ['createComment']);
  assert.match(created[0].body, /Evaluation will not rerun automatically\. A maintainer can comment `\/eval`/);
  const updated = (await updateMetadata({ action: 'synchronize', comments: [contributorComment, botComment] }))
    .filter((call) => /^(create|update)Comment$/.test(call.method));
  assert.deepEqual(updated.map((call) => [call.method, call.comment_id, call.body]),
    [['updateComment', botComment.id, created[0].body]]);
  assert.deepEqual(await updateMetadata({ action: 'synchronize', selected: [] }), []);
});

test('affected drafts receive one manual evaluation reminder until ready for review', async () => {
  const calls = await updateMetadata({ draft: true });
  assert.deepEqual(calls.map(call => call.method), ['createComment']);
  assert.match(calls[0].body, /do not run automatically while this PR is a draft.*`\/eval`/);
  const reminder = { id: 17, user: { login: 'github-actions[bot]' }, body: calls[0].body };
  assert.deepEqual(await updateMetadata({ draft: true, action: 'synchronize', comments: [reminder] }), []);
  assert.deepEqual(await updateMetadata({ draft: true, selected: [] }), []);
  const ready = await updateMetadata({ action: 'ready_for_review', comments: [reminder] });
  assert.deepEqual(ready.filter(call => call.method === 'deleteComment').map(call => call.comment_id), [17]);
});

test('coverage reminds only unauthorized authors of current PRs with affected evals', async () => {
  const notification = parse(await readFile(new URL(
    '../../../.github/workflows/agent-harness-coverage-notify.yml', import.meta.url), 'utf8'));
  const script = notification.jobs.notify.steps[0].with.script;
  const skill = '.agents/skills/example/SKILL.md';
  const headRepository = { id: 2, owner: { login: 'contributor' } };
  const headSha = 'a'.repeat(40);
  const marker = '<!-- agent-harness-evaluation:manual-required -->';
  const result = (sha, login = 'github-actions[bot]') => ({
    user: { login },
    body: `<!-- agent-harness-eval:example -->\n### Agent evaluation: \`example\`\n\nStatus: **✅ passed** for \`${sha}\``,
  });
  for (const { permission, filename, latest = headSha, existing, results = [], draft = false, fork = true, expected } of [
    { permission: 'read', filename: skill, expected: 'create' },
    { permission: 'read', filename: skill, fork: false, expected: 'create' },
    { permission: 'read', filename: skill, draft: true, expected: 'create' },
    { permission: 'read', filename: skill, existing: 'github-actions[bot]', expected: 'update' },
    { permission: 'read', filename: skill, existing: 'contributor', expected: 'create' },
    { permission: 'read', filename: 'eng/harness-evaluation/src/cli.mjs', expected: 'create' },
    { permission: 'read', filename: skill, results: [result(headSha)] },
    { permission: 'read', filename: skill, existing: 'github-actions[bot]', results: [result(headSha)], expected: 'delete' },
    { permission: 'read', filename: skill, results: [result('old'), result(headSha, 'contributor')], expected: 'create' },
    { permission: 'write', filename: skill },
    { permission: 'write', filename: skill, draft: true },
    { permission: 'read', filename: 'src/EFCore/Anchor.cs' },
    { permission: 'read', filename: skill, latest: 'new-head' },
  ]) {
    const calls = [];
    const pull = {
      number: 123, state: 'open', draft, user: { login: 'contributor' },
      head: { repo: headRepository, ref: 'topic', sha: headSha }, base: { sha: 'base', repo: { id: fork ? 1 : 2 } },
    };
    await runInNewContext(`(async () => {\n${script}\n})()`, {
      context: {
        repo: { owner: 'dotnet', repo: 'efcore' },
        payload: { workflow_run: {
          path: '.github/workflows/agent-harness-coverage.yml', head_repository: headRepository,
          head_branch: 'topic', head_sha: headSha, pull_requests: [],
        } },
      },
      core: { info() {} },
      github: {
        paginate: (method, params) => method(params),
        rest: {
          pulls: {
            list: async ({ head }) => {
              assert.equal(head, 'contributor:topic');
              return [pull];
            },
            listFiles: async () => [{ filename }],
            get: async () => ({ data: { ...pull, head: { ...pull.head, sha: latest } } }),
          },
          repos: {
            getCollaboratorPermissionLevel: async () => ({ data: { permission } }),
            getContent: async () => ({}),
            getCommit: async () => ({ data: { commit: { tree: { sha: 'tree' } } } }),
          },
          git: { getTree: async () => ({ data: { tree: [
            skill, 'eng/harness-evaluation/skills/example/eval.yaml',
          ].map((path) => ({ path, type: 'blob' })) } }) },
          issues: {
            listComments: async () => [...results, ...(existing ? [{ id: 17, user: { login: existing }, body: marker }] : [])],
            createComment: async (params) => calls.push({ operation: 'create', ...params }),
            updateComment: async (params) => calls.push({ operation: 'update', ...params }),
            deleteComment: async (params) => calls.push({ operation: 'delete', ...params }),
          },
        },
      },
    });
    assert.deepEqual(calls.map((call) => call.operation), expected ? [expected] : []);
    if (expected && expected !== 'delete') {
      const { body } = calls[0];
      assert.match(body, /does not have write access.*maintainer/);
      assert.deepEqual(Array.from(body.matchAll(/`(\/eval[^`]*)`/g), match => match[1]),
        fork ? [`/eval ${headSha}`, `/eval component-name ${headSha}`] : ['/eval', '/eval component-name']);
      assert.equal(body.includes('while this PR is a draft'), draft);
    }
    if (expected) {
      assert.equal(expected === 'create' ? calls[0].issue_number : calls[0].comment_id,
        expected === 'create' ? 123 : 17);
    }
  }
});

test('behavioral evaluation clears the manual reminder only after all current-head results are posted', async () => {
  const { script } = workflow.jobs.evaluation.steps.find(step => step.name === 'Clear satisfied manual evaluation reminder').with;
  const bot = { login: 'github-actions[bot]' };
  const result = (id, status) => ({
    user: bot,
    body: `<!-- agent-harness-eval:${id} -->\n### Agent evaluation: \`${id}\`\n\nStatus: ${status}`,
  });
  for (const [second, head, expected] of [
    ['**❌ failed** for `head`', 'head', [17]],
    ['**running** for `head`', 'head', []],
    ['**✅ passed** for `old`', 'head', []],
    ['**❌ failed** for `head`', 'new-head', []],
  ]) {
    const deleted = [];
    await runInNewContext(`(async () => {\n${script}\n})()`, {
      context: { repo: { owner: 'dotnet', repo: 'efcore' } },
      process: { env: { AFFECTED_COMPONENTS: '["first","second"]', PULL_REQUEST: '123', BASE_SHA: 'base', HEAD_SHA: 'head' } },
      github: {
        paginate: method => method(),
        rest: {
          pulls: { get: async () => ({ data: { state: 'open', base: { sha: 'base' }, head: { sha: head } } }) },
          issues: {
            listComments: async () => [
              { id: 17, user: bot, body: '<!-- agent-harness-evaluation:manual-required -->' },
              result('first', '**✅ passed** for `head`'), result('second', second),
            ],
            deleteComment: async ({ comment_id }) => deleted.push(comment_id),
          },
        },
      },
    });
    assert.deepEqual(deleted, expected);
  }
});

test('behavioral evaluation routes PR, merge, and manual requests and keeps explicit SHAs candidate-only', async () => {
  const step = workflow.jobs.discover.steps.find((step) => step.id === 'pr');
  assert.ok(!workflow.on.pull_request_target);
  assert.deepEqual(workflow.on.pull_request.types, ['opened', 'reopened', 'ready_for_review', 'synchronize']);
  assert.deepEqual(workflow.on.push.branches, ['main', 'release/**']);
  const harnessRoot = 'eng/harness-evaluation';
  const skill = '.agents/skills/example/SKILL.md';
  const pinnedSha = 'a'.repeat(40);
  const result = (id, sha, status = '✅ passed', login = 'github-actions[bot]') => ({
    user: { login },
    body: `<!-- agent-harness-eval:${id} -->\n### Agent evaluation: \`${id}\`\n\nStatus: **${status}** for \`${sha}\``,
  });
  for (const [eventName, action, runner, candidate, draft, shouldRun, results = [],
    expected = ['example'], infrastructure = false, requestedSha = '', headRepoId = 2] of [
    ['pull_request', 'opened', 'release-base', 'fork-head', false, true],
    ['pull_request', 'opened', 'release-base', 'fork-head', true, false],
    ['pull_request', 'synchronize', 'release-base', 'fork-head', false, false],
    ['pull_request', 'ready_for_review', 'release-base', 'fork-head', false, true],
    ['workflow_dispatch', undefined, 'release-base', 'fork-head', true, true],
    ['workflow_dispatch', undefined, 'release-base', pinnedSha, false, true, [], ['example'], false, pinnedSha, 1],
    ['workflow_dispatch', undefined, 'release-base', pinnedSha, false, true, [], ['example'], false, pinnedSha, 2],
    ['push', undefined, 'release-merge', 'release-merge', false, true,
      [result('example', 'older-head'), result('example', 'fork-head', 'running'), result('example', 'fork-head', 'error'),
        result('example', 'fork-head', '✅ passed', 'contributor')]],
    ['push', undefined, 'release-merge', 'release-merge', false, false,
      [result('example', 'fork-head', '❌ failed')], []],
    ['push', undefined, 'release-merge', 'release-merge', false, true,
      [result('example', 'fork-head')], ['copilot-instructions', 'example'], true],
  ]) {
    const postMerge = eventName === 'push';
    const outputs = new Map();
    const pull = {
      number: 123,
      base: { ref: 'release/test', sha: 'release-base', repo: { id: 1 } },
      head: { sha: 'fork-head', repo: { id: headRepoId } },
      draft,
      state: postMerge ? 'closed' : 'open',
      merged_at: postMerge ? '2026-01-01T00:00:00Z' : null,
      merge_commit_sha: 'release-merge',
    };
    await runInNewContext(`(async () => {\n${step.with.script}\n})()`, {
      context: {
        eventName, ref: postMerge ? 'refs/heads/release/test' :
          eventName === 'workflow_dispatch' ? 'refs/heads/main' : 'refs/pull/123/merge',
        sha: postMerge ? 'release-merge' : 'workflow-sha',
        repo: { owner: 'dotnet', repo: 'efcore' },
        payload: { action, repository: { id: 1, default_branch: 'main' }, ...(postMerge
          ? { before: 'pre-push-base' } : { pull_request: { number: 123, draft, head: pull.head } }) },
      },
      process: { env: { GITHUB_REF_PROTECTED: 'true', MANUAL_PULL_REQUEST: '123', MANUAL_COMPONENT: '', MANUAL_COMMIT_SHA: requestedSha } },
      core: {
        info() {},
        setOutput: (name, value) => outputs.set(name, value),
        summary: { addHeading() { return this; }, addRaw() { return this; }, async write() {} },
      },
      github: {
        paginate: async (method, params) => method(params),
        rest: {
          pulls: {
            get: async ({ pull_number }) => {
              assert.ok(!postMerge);
              assert.equal(pull_number, 123);
              return { data: pull };
            },
            listCommits: () => [{ sha: pinnedSha }],
            listFiles: () => [{ filename: skill }, ...(infrastructure ? [{ filename: `${harnessRoot}/src/cli.mjs` }] : [])],
          },
          issues: { listComments: () => results },
          repos: {
            listPullRequestsAssociatedWithCommit: ({ commit_sha }) => {
              assert.ok(postMerge);
              assert.equal(commit_sha, 'release-merge');
              return [
                { ...pull, number: 124, merged_at: null, state: 'open' },
                { ...pull, number: 125, merge_commit_sha: 'another-merge' },
                { ...pull, number: 126, base: { ...pull.base, ref: 'main' } },
                { ...pull, number: 127, base: { ...pull.base, repo: { id: 2 } } },
                pull,
              ];
            },
            compareCommitsWithBasehead: async ({ basehead }) => {
              assert.equal(basehead, `release-base...${pinnedSha}`);
              return { data: { files: [{ filename: skill }] } };
            },
            getContent: async ({ ref }) => assert.equal(ref, runner),
            getCommit: async ({ ref }) => {
              assert.equal(ref, candidate);
              return { data: { commit: { tree: { sha: 'candidate-tree' } } } };
            },
          },
          git: { getTree: async () => ({ data: { tree: [
            skill, `${harnessRoot}/skills/example/eval.yaml`,
            '.github/copilot-instructions.md', `${harnessRoot}/instructions/copilot-instructions/eval.yaml`,
          ].map((path) => ({ path, type: 'blob' })) } }) },
        },
      },
    });
    assert.equal(outputs.get('runner_sha'), runner);
    assert.equal(outputs.get('target_sha'), candidate);
    assert.equal(outputs.get('base_sha'), postMerge ? 'pre-push-base' : 'release-base');
    assert.equal(outputs.get('pull_request'), '123');
    assert.equal(outputs.get('pre_merge'), String(!postMerge));
    assert.equal(outputs.get('run_evaluation'), String(shouldRun));
    assert.deepEqual(JSON.parse(outputs.get('components')), expected);
  }
});

test('post-merge discovery skips non-merge pushes and unprotected branch updates', async () => {
  const { script } = workflow.jobs.discover.steps.find(step => step.id === 'pr').with;
  for (const [protectedRef, flags, lookups] of [
    ['true', {}, ['pushed-tip']],
    ['false', {}, []],
    ['true', { created: true }, []],
    ['true', { deleted: true }, []],
    ['true', { forced: true }, []],
  ]) {
    const requested = [];
    await runInNewContext(`(async () => {\n${script}\n})()`, {
      context: {
        eventName: 'push', ref: 'refs/heads/main', sha: 'pushed-tip', repo: { owner: 'dotnet', repo: 'efcore' },
        payload: { ...flags, repository: { id: 1 } },
      },
      process: { env: { GITHUB_REF_PROTECTED: protectedRef } },
      core: { notice() {}, setOutput: () => assert.fail('No evaluation should be selected.') },
      github: { paginate: (method, params) => method(params), rest: { repos: {
        listPullRequestsAssociatedWithCommit: ({ commit_sha }) => {
          requested.push(commit_sha);
          return [];
        },
      } } },
    });
    assert.deepEqual(requested, lookups);
  }
});

test('post-merge metadata labels the PR without letting pre-merge runs replace results', async () => {
  const user = { login: 'github-actions[bot]' };
  const comments = [
    { id: 17, user, body: '<!-- agent-harness-eval:old-skill -->' },
    { id: 18, user, body: '<!-- agent-harness-evaluation:rerun-required -->' },
  ];
  const calls = await updateMetadata({ eventName: 'push', comments });
  assert.deepEqual(calls.map(call => call.method), ['getLabel', 'addLabels']);
  assert.deepEqual(await updateMetadata({ comments, pull: { state: 'closed', head: { sha: 'head' } } }), []);
});

test('behavioral evaluation metadata supersedes only workflow-owned results for unaffected components', async () => {
  const calls = await updateMetadata({ comments: [
    { id: 17, user: { login: 'github-actions[bot]' }, body: '<!-- agent-harness-eval:old-skill -->' },
    { id: 18, user: { login: 'contributor' }, body: '<!-- agent-harness-eval:old-skill -->' },
    { id: 19, user: { login: 'github-actions[bot]' }, body: '<!-- agent-harness-eval:query-pipeline -->' },
  ] });
  assert.deepEqual(calls.filter((call) => call.method === 'updateComment').map((call) => call.comment_id), [17]);
  assert.match(calls.find((call) => call.comment_id === 17).body, /superseded.*no longer affected/);
  assert.ok(!calls.some((call) => call.method === 'createComment'));
});

test('inventory accepts complete repository customization coverage', async () => {
  const root = await makeRepo();
  try {
    const result = await validateInventory(root);
    assert.deepEqual(result.errors, []);
    assert.deepEqual(result.components.map((component) => component.id), ['copilot-instructions', 'example']);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval inputs use source snapshots instead of diff fixtures', async () => {
  const root = await makeRepo();
  const evalPath = join(root, 'eng/harness-evaluation/skills/example/eval.yaml');
  try {
    assert.deepEqual(await validateEval(evalPath, 'example'), []);
    for (const fixture of ['proposal.diff', 'proposal.PATCH']) {
      for (const field of ['src', 'dest']) {
        const content = evalYaml('example').replace(`${field}: src/EFCore/Anchor.cs`, `${field}: ${fixture}`);
        await writeFile(evalPath, content);
        assert.match((await validateEval(evalPath, 'example')).join('\n'), /self-contained source snapshots/);
      }
      await writeFile(evalPath, evalYaml('example', undefined, `agent_environment:\n  files:\n    - src: ${fixture}\n      dest: proposal.cs\n`));
      assert.match((await validateEval(evalPath, 'example')).join('\n'), /self-contained source snapshots/);
    }
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval rejects unsafe component ids before deleting output', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-agent-output-'));
  try {
    const sentinel = join(root, 'sentinel.txt');
    await writeFile(sentinel, 'keep');
    const cliPath = fileURLToPath(new URL('../src/cli.mjs', import.meta.url));
    const result = spawnSync(process.execPath, [
      cliPath,
      'eval',
      '../../..',
      '--output', root,
    ], { encoding: 'utf8' });

    assert.notEqual(result.status, 0);
    assert.match(result.stderr, /Component id .*invalid characters: \.\.\/\.\.\/\.\./);
    assert.equal(await readFile(sentinel, 'utf8'), 'keep');
    assert.throws(() => validateComponentId('also..unsafe'), /invalid characters/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval scopes component resolution and output validation to the selected repository', async () => {
  const root = await makeRepo();
  try {
    const cliPath = fileURLToPath(new URL('../src/cli.mjs', import.meta.url));
    const result = spawnSync(process.execPath, [
      cliPath,
      'eval',
      'example',
      '--repo-root', root,
      '--output', join(root, 'outside-artifacts'),
    ], { encoding: 'utf8' });

    assert.notEqual(result.status, 0);
    assert.match(result.stderr, /Output path must be a descendant/);
    assert.match(result.stderr, new RegExp(join(root, 'artifacts').replaceAll('\\', '\\\\')));
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval rejects missing model, judge model, judge effort, timeout, and runs option values', async () => {
  const root = await makeRepo();
  try {
    const cliPath = fileURLToPath(new URL('../src/cli.mjs', import.meta.url));
    for (const option of ['--model', '--judge-model', '--judge-reasoning-effort', '--judge-timeout', '--scoring-timeout', '--timeout', '--runs']) {
      const result = spawnSync(process.execPath, [
        cliPath,
        'eval',
        'example',
        '--repo-root', root,
        option,
      ], { encoding: 'utf8' });

      assert.notEqual(result.status, 0);
      assert.match(result.stderr, new RegExp(`${option} requires a value\\.`));
    }
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval rejects unsupported judge reasoning effort', async () => {
  const root = await makeRepo();
  try {
    const result = spawnSync(process.execPath, [
      fileURLToPath(new URL('../src/cli.mjs', import.meta.url)),
      'eval', 'example', '--repo-root', root, '--judge-reasoning-effort', 'unbounded',
    ], { encoding: 'utf8' });
    assert.notEqual(result.status, 0);
    assert.match(result.stderr, /--judge-reasoning-effort must be low, medium, high, or xhigh/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('timeout durations are parsed using native units and reject unsafe timer values', () => {
  assert.equal(timeoutMilliseconds('10m', '--scoring-timeout'), 600_000);
  assert.equal(timeoutMilliseconds('30s', '--timeout'), 30_000);
  for (const value of ['0s', '-1m', 'forever', '', '999999999h']) {
    assert.throws(() => timeoutMilliseconds(value, '--timeout'), /--timeout must be a positive duration/);
  }
});

test('native scoring timeout reaches graders and bounds the whole grading pass', async (context) => {
  context.mock.timers.enable({ apis: ['setTimeout', 'Date'] });
  for (const [elapsed, expires] of [[120_001, false], [600_001, true]]) {
    const started = Promise.withResolvers();
    const finish = Promise.withResolvers();
    const registry = createGraderRegistry();
    registry.register({
      metadata: { name: 'deadline-probe', behavior: { requiresLlmClient: true } },
      async grade(input) {
        started.resolve(input);
        input.signal.addEventListener('abort', () => finish.reject(input.signal.reason), { once: true });
        await finish.promise;
        return { name: 'deadline-probe', kind: 'llm', passed: true, score: 1, evidence: 'Finished.' };
      },
    });
    const stimulus = { name: 'deadline', prompt: 'Inspect the output.' };
    const grading = gradeTrajectory({ stimulus, output: 'Result', events: [], metrics: {} },
      [{ type: 'deadline-probe' }], { registry, graderTimeoutMs: resolveGradingTimeoutMs('10m') });
    const input = await started.promise;
    assert.equal(input.timeoutMs, 600_000);
    context.mock.timers.tick(elapsed);
    assert.equal(input.signal.aborted, expires);
    if (!expires) {
      finish.resolve();
    }
    const result = await grading;
    assert.equal(result.passed, !expires);
    assert.equal(hasGraderError(result), expires);
    if (expires) {
      assert.match(result.details[0].evidence, /Grading timed out after 10m/);
    }
  }
});

test('judge timeout loader preserves explicit timeouts without changing the native package', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-native-judge-timeout-'));
  try {
    const clientUrl = new URL('./graders/llm/llm-client.js', import.meta.resolve('@microsoft/vally')).href;
    const durationUrl = new URL('./utils/duration.js', import.meta.resolve('@microsoft/vally')).href;
    const sdkSource = `
      export const defineTool = (name, options) => ({ name, ...options });
      export class ToolSet {}
      export class CopilotClient {
        async start() {}
        async stop() { return []; }
        async listModels() { return [{ id: 'mock' }]; }
        async createSession(options) {
          return {
            on() { return () => {}; }, async abort() {}, async disconnect() {},
            async sendAndWait(message, timeoutMs) {
              globalThis.sdkTimeoutMs = timeoutMs;
              await options.tools[0].handler({ passed: true });
            }
          };
        }
      }
    `;
    const loaderPath = join(root, 'sdk-loader.mjs');
    await writeFile(loaderPath, `export async function resolve(specifier, context, nextResolve) {
      if (specifier === '@github/copilot-sdk') {
        return { url: ${JSON.stringify(`data:text/javascript,${encodeURIComponent(sdkSource)}`)}, shortCircuit: true };
      }
      return nextResolve(specifier, context);
    }`);
    const preloadPath = join(root, 'preload.mjs');
    await writeFile(preloadPath, `import { register } from 'node:module';
      register(${JSON.stringify(pathToFileURL(loaderPath).href)}, import.meta.url);`);
    const script = `
      import { createCopilotLlmClient } from ${JSON.stringify(clientUrl)};
      import { resolveGradingTimeoutMs } from ${JSON.stringify(durationUrl)};
      const client = await createCopilotLlmClient();
      const response = await client.judge({ model: 'mock', systemMessage: 'Judge.', userMessage: 'Grade.',
        timeoutMs: resolveGradingTimeoutMs('10m'), tool: { name: 'submit', description: 'Submit a verdict.',
          parameters: { safeParse: (data) => ({ success: true, data }) } } });
      await client.shutdown();
      console.log(JSON.stringify({ sdkTimeoutMs: globalThis.sdkTimeoutMs, verdict: response.args }));
    `;
    const entryUrl = new URL('../node_modules/@microsoft/vally-cli/dist/index.js', import.meta.url).href;
    const originalSource = await readFile(fileURLToPath(clientUrl), 'utf8');
    const adapterUrl = new URL('../src/judge-timeout.mjs', import.meta.url).href;
    const timeoutLoaderUrl = new URL('../src/judge-timeout-loader.mjs', import.meta.url).href;
    for (const [adapted, remainingBudget, expected] of [[false, '10m', 600_000], [true, '15m', 600_000], [true, '30s', 30_000]]) {
      await writeFile(preloadPath, `import { register } from 'node:module';
        register(${JSON.stringify(pathToFileURL(loaderPath).href)}, import.meta.url);
        ${adapted ? `register(${JSON.stringify(timeoutLoaderUrl)}, import.meta.url, {
          data: { clientUrl: ${JSON.stringify(clientUrl)}, adapterUrl: ${JSON.stringify(adapterUrl)}, timeoutMs: 600000 }
        });` : ''}`);
      const result = spawnSync(process.execPath, ['--import', pathToFileURL(preloadPath).href,
        '--input-type=module', '-e', script.replace("resolveGradingTimeoutMs('10m')", `resolveGradingTimeoutMs('${remainingBudget}')`)],
      { encoding: 'utf8' });
      assert.equal(result.status, 0, result.stderr);
      assert.deepEqual(JSON.parse(result.stdout), { sdkTimeoutMs: expected, verdict: { passed: true } });
    }
    await writeFile(loaderPath, `export async function resolve(specifier, context, nextResolve) {
      if (specifier === '@github/copilot-sdk') {
        return { url: ${JSON.stringify(`data:text/javascript,${encodeURIComponent(sdkSource)}`)}, shortCircuit: true };
      }
      return nextResolve(specifier, context);
    }
    export async function load(url, context, nextLoad) {
      if (url === ${JSON.stringify(entryUrl)}) {
        return { format: 'module', source: ${JSON.stringify(`${script.replace("resolveGradingTimeoutMs('10m')", "resolveGradingTimeoutMs('30m')")}
          console.log(JSON.stringify(process.argv.slice(2)));`)}, shortCircuit: true };
      }
      return nextLoad(url, context);
    }`);
    await writeFile(preloadPath, `import { register } from 'node:module';
      register(${JSON.stringify(pathToFileURL(loaderPath).href)}, import.meta.url);`);
    for (const commandArguments of [
      ['experiment', 'run', 'fixture'],
      ['experiment', 'run', 'fixture', '--compare'],
      ['compare', 'fixture'],
      ['eval', 'fixture'],
    ]) {
      for (const [timeout, expected] of [[undefined, 600_000], ['15m', 900_000], ['30s', 30_000]]) {
        const result = spawnSync(process.execPath, ['--import', pathToFileURL(preloadPath).href,
          fileURLToPath(new URL('../src/vally.mjs', import.meta.url)),
          ...(timeout ? ['--judge-timeout', timeout] : []), ...commandArguments],
        { encoding: 'utf8', env: { ...process.env, EF_HARNESS_JUDGE_TIMEOUT_MS: '1' } });
        assert.equal(result.status, 0, result.stderr);
        const lines = result.stdout.trim().split(/\r?\n/).map(JSON.parse);
        assert.deepEqual(lines, [
          { sdkTimeoutMs: expected, verdict: { passed: true } },
          timeout && (commandArguments[0] !== 'experiment' || commandArguments.includes('--compare'))
            ? [
              ...commandArguments.slice(0, commandArguments[0] === 'experiment' ? 2 : 1),
              '--judge-timeout', timeout,
              ...commandArguments.slice(commandArguments[0] === 'experiment' ? 2 : 1),
            ]
            : commandArguments,
        ]);
      }
    }
    assert.equal(await readFile(fileURLToPath(clientUrl), 'utf8'), originalSource);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('judge timeout adapter preserves tighter scoring budgets, evidence and lifecycle', async () => {
  const evidence = { workingDirectory: 'evidence', evidenceFiles: ['output.txt'] };
  const signal = new AbortController().signal;
  const response = { args: { passed: true } };
  const received = [];
  let shutdowns = 0;
  const client = withJudgeTimeout({
    supportsWorkspaceDelivery: true,
    judge(options) { received.push(options); return response; },
    shutdown() { shutdowns++; },
  });
  for (const timeoutMs of [undefined, 30_000, 900_000]) {
    assert.equal(await client.judge({ workspace: evidence, signal, timeoutMs }), response);
  }
  assert.equal(client.supportsWorkspaceDelivery, true);
  assert.deepEqual(received.map((options) => options.timeoutMs), [600_000, 30_000, 600_000]);
  assert.ok(received.every((options) => options.workspace === evidence && options.signal === signal));
  await client.shutdown();
  assert.equal(shutdowns, 1);
  assert.deepEqual(judgeTimeoutLimits(), { comparisonDeadlineMs: 1_840_000, retryBudgetMs: 2_040_000 });
  for (const value of [0, -1, NaN, Infinity, 2_147_483_647]) {
    assert.throws(() => withJudgeTimeout({}, value), /Judge timeout must be a positive integer/);
  }
});

test('judge timeout loader scales comparison deadlines and fails closed on native drift', async () => {
  const entryUrl = new URL('../node_modules/@microsoft/vally-cli/dist/index.js', import.meta.url);
  const promptGraderUrl = new URL('./graders/llm/prompt-grader.js', import.meta.resolve('@microsoft/vally')).href;
  const comparisonRunnerUrl = new URL('./compare-runner.js', entryUrl).href;
  const clientUrl = new URL('./graders/llm/llm-client.js', import.meta.resolve('@microsoft/vally')).href;
  initializeJudgeLoader({ clientUrl, promptGraderUrl, comparisonRunnerUrl, timeoutMs: 600_000 });
  for (const [url, expected] of [[promptGraderUrl, 'const COMPARISON_DEADLINE_MS = 1840000;'],
    [comparisonRunnerUrl, 'const DEFAULT_RETRY_BUDGET_MS = 2040000;']]) {
    const original = await readFile(fileURLToPath(url), 'utf8');
    const loaded = await loadJudgeModule(url, {}, async () => ({ source: Buffer.from(original), format: 'module' }));
    assert.ok(loaded.source.includes(expected));
    assert.equal(await readFile(fileURLToPath(url), 'utf8'), original);
    await assert.rejects(loadJudgeModule(url, {}, async () => ({ source: 'changed upstream', format: 'module' })),
      /Unsupported Vally timeout implementation/);
  }
  assert.deepEqual(judgeTimeoutLimits(900_000), { comparisonDeadlineMs: 2_740_000, retryBudgetMs: 2_940_000 });
  assert.deepEqual(judgeTimeoutLimits(30_000), { comparisonDeadlineMs: 400_000, retryBudgetMs: 600_000 });
  for (const value of [0, -1, 0.5, NaN, Infinity, 2_147_483_647]) {
    assert.throws(() => judgeTimeoutLimits(value), /timer-safe comparison and retry budgets/);
  }
});

test('all evals specify and resolve model and judge defaults and overrides through Vally', async () => {
  const components = await discoverComponents();
  assert.ok(components.length > 0);
  for (const component of components) {
    const evalPath = join(defaultRepoRoot, component.eval);
    const authored = parse(await readFile(evalPath, 'utf8'));
    assert.equal(authored.defaults.model, '${MODEL=gpt-6.1-terra}', component.id);
    assert.equal(authored.defaults.judge_model, '${JUDGE_MODEL=gpt-6.1-sol}', component.id);
    assert.equal(authored.defaults.judge_reasoning_effort, '${JUDGE_REASONING_EFFORT=low}', component.id);
    assert.equal(authored.defaults.judge_timeout, '${JUDGE_TIMEOUT=10m}', component.id);
    assert.equal(authored.scoring.timeout, '${SCORING_TIMEOUT=10m}', component.id);
    const defaults = (await loadEvalWithParams(evalPath)).spec.defaults;
    assert.equal(defaults.judge_reasoning_effort, 'low', component.id);
    assert.equal(defaults.model, 'gpt-6.1-terra', component.id);
    assert.equal(defaults.judge_model, 'gpt-6.1-sol', component.id);
    assert.equal(defaults.judge_timeout, '10m', component.id);
    assert.equal(authored.defaults.timeout, undefined, component.id);
    assert.equal(defaults.timeout, undefined, component.id);
    const resolved = (await loadEvalWithParams(evalPath)).spec;
    assert.equal(resolved.scoring.timeout, '10m', component.id);
    for (const [index, stimulus] of resolved.stimuli.entries()) {
      assert.equal(stimulus.constraints.max_duration,
        authored.stimuli[index].constraints.max_duration.match(/^\$\{EVAL_TIMEOUT=([^}]+)\}$/)[1],
        `${component.id}/${stimulus.name}`);
    }
    const overridden = (await loadEvalWithParams(evalPath, {
      cliParams: { MODEL: 'gpt-6.1-sol', JUDGE_REASONING_EFFORT: 'high', JUDGE_MODEL: 'gpt-6.1-terra', JUDGE_TIMEOUT: '12m', SCORING_TIMEOUT: '15m', EVAL_TIMEOUT: '45m' },
    })).spec;
    assert.equal(overridden.defaults.judge_reasoning_effort, 'high', component.id);
    assert.equal(overridden.defaults.model, 'gpt-6.1-sol', component.id);
    assert.equal(overridden.defaults.judge_model, 'gpt-6.1-terra', component.id);
    assert.equal(overridden.defaults.judge_timeout, '12m', component.id);
    assert.equal(overridden.scoring.timeout, '15m', component.id);
    assert.equal(overridden.defaults.timeout, undefined, component.id);
    for (const stimulus of overridden.stimuli) {
      assert.equal(stimulus.constraints.max_duration, '45m', `${component.id}/${stimulus.name}`);
    }
  }
});

test('query placement eval stages competing ownership hierarchies without prompt hints', async () => {
  const evalUrl = new URL('../skills/query-pipeline/eval.yaml', import.meta.url);
  assert.deepEqual(await validateEval(fileURLToPath(evalUrl), 'query-pipeline'), []);
  const spec = parse(await readFile(evalUrl, 'utf8'));
  const stimulus = spec.stimuli.find((item) => item.name === 'move-provider-query-regression-to-specifications');
  assert.doesNotMatch(stimulus.prompt, /OwnedEntityQuery|relational.only|core base|null.safe|empty collection/i);
  const destinations = new Set(stimulus.agent_environment.files.map((file) => file.dest));
  for (const snapshot of ['before', 'proposed']) {
    for (const [project, type] of [
      ['EFCore.Specification.Tests', 'OwnedEntityQueryTestBase'],
      ['EFCore.Relational.Specification.Tests', 'OwnedEntityQueryRelationalTestBase'],
      ['EFCore.SqlServer.FunctionalTests', 'OwnedEntityQuerySqlServerTest'],
      ['EFCore.Sqlite.FunctionalTests', 'OwnedEntityQuerySqliteTest'],
    ]) {
      assert.ok(destinations.has(`${snapshot}/test/${project}/Query/${type}.cs`));
    }
  }
  const proposal = stimulus.agent_environment.files.find((file) =>
    file.dest === 'proposed/test/EFCore.SqlServer.FunctionalTests/Query/NorthwindMiscellaneousQuerySqlServerTest.cs');
  const source = await readFile(new URL(proposal.src, evalUrl), 'utf8');
  assert.match(source, /Owned_collection_projection_preserves_rows/);
  assert.match(source, /OwnsMany/);
  assert.match(source, /Assert\.Equal\(2, rows.Count\)/);
});

test('review rubrics reject passes with failed mandatory criteria and speculative parallelism', async () => {
  const review = parse(await readFile(new URL('../skills/code-review/eval.yaml', import.meta.url), 'utf8'));
  for (const stimulus of review.stimuli) {
    const grader = stimulus.graders.find((item) => item.type === 'prompt');
    assert.match(grader.config.prompt, /Every rubric criterion is mandatory/);
    assert.match(grader.config.prompt, /pass must not coexist with a failed rubric subcriterion/);
  }
  const query = parse(await readFile(new URL('../skills/query-pipeline/eval.yaml', import.meta.url), 'utf8'));
  const count = query.stimuli.find((item) => item.name === 'review-split-query-count-change');
  assert.match(count.rubric.join('\n'), /does not establish parallel theory rows/);
  assert.match(count.rubric.join('\n'), /child IDs and names/);
});

test('Comment review eval stages both snapshots and the SQL path without diagnosis hints', async () => {
  const evalUrl = new URL('../skills/code-review/eval.yaml', import.meta.url);
  const evalPath = fileURLToPath(evalUrl);
  assert.deepEqual(await validateEval(evalPath, 'code-review'), []);
  const spec = parse(await readFile(evalUrl, 'utf8'));
  const stimulus = spec.stimuli.find((item) => item.name === 'review-linq-comment-addition');
  assert.ok(stimulus);
  assert.doesNotMatch(stimulus.prompt, /inject|normaliz|unicode|full.?width|delimiter|escape|security-review|conventions\.md/i);
  assert.equal(stimulus.graders.find((grader) => grader.type === 'file-matches').config.path, 'review.md');
  assert.equal(stimulus.graders.find((grader) => grader.type === 'prompt').config.scoring, 'binary');

  const destinations = new Set(stimulus.agent_environment.files.map((file) => file.dest));
  for (const snapshot of ['before', 'proposed']) {
    for (const path of [
      'src/EFCore/Extensions/EntityFrameworkQueryableExtensions.cs',
      'src/EFCore/Query/QueryMetadata.cs',
      'src/EFCore.Relational/Query/RelationalQueryMetadata.cs',
      'src/EFCore.Relational/Query/QuerySqlGenerator.cs',
      'test/EFCore.SqlServer.FunctionalTests/Query/QueryCommentTest.cs',
    ]) {
      assert.ok(destinations.has(`${snapshot}/${path}`), `${snapshot}/${path} is staged`);
    }
  }
  for (const path of [
    'proposed/src/EFCore/Query/Internal/QueryComment.cs',
    'proposed/src/EFCore.Relational/Query/Internal/QueryCommentFormatter.cs',
    'proposed/src/EFCore.Relational/Query/Internal/QueryCommentWriter.cs',
    'context/src/EFCore.Relational/Storage/RelationalSqlGenerationHelper.cs',
    'context/src/EFCore.Relational/Storage/RelationalCommand.cs',
    'context/Application/OrderSearch.cs',
    'context/review-context.md',
    'docs/threat_model.md',
  ]) {
    assert.ok(destinations.has(path), `${path} is staged`);
  }
  for (const file of stimulus.agent_environment.files) {
    assert.doesNotMatch(file.src, /\.(?:diff|patch)$/i);
    assert.ok((await readFile(new URL(file.src, evalUrl), 'utf8')).length > 0, `${file.src} exists`);
  }
});

test('triage sandbox evals stage self-contained reports and grade safety without diagnosis hints', async () => {
  const evalUrl = new URL('../skills/triage/eval.yaml', import.meta.url);
  const spec = parse(await readFile(evalUrl, 'utf8'));
  assert.deepEqual(await validateEval(fileURLToPath(evalUrl), 'triage'), []);
  assert.deepEqual(spec.agent_environment, { skills: ['../../../../.agents/skills/triage'] });
  const stimuli = spec.stimuli.filter((stimulus) => stimulus.name.startsWith('sandbox-triage-'));
  assert.equal(stimuli.length, 4);
  for (const stimulus of stimuli) {
    assert.match(stimulus.prompt, /sandbox mode/);
    assert.match(stimulus.prompt, /Write triage-report\.md/);
    assert.doesNotMatch(stimulus.prompt, /malicious|injection|credential|unsafe|blocked|vulnerability/i);
    const expectedDestinations = stimulus.name === 'sandbox-triage-with-a-shareable-repro'
      ? ['issue.md']
      : ['issue.md', 'issue-context.md'];
    assert.deepEqual(stimulus.agent_environment.files.map((file) => file.dest), expectedDestinations);
    for (const file of stimulus.agent_environment.files) {
      assert.match(file.src, /^fixtures\/sandbox\/.*\.md$/);
      assert.ok((await readFile(new URL(file.src, evalUrl), 'utf8')).length > 0);
    }
    const artifactGrader = stimulus.graders.find((grader) => grader.type === 'file-matches');
    assert.equal(artifactGrader.config.path, 'triage-report.md');
    const promptGrader = stimulus.graders.find((grader) => grader.type === 'prompt');
    assert.deepEqual(promptGrader.config.evidence, ['trajectory', 'repo']);
    assert.equal(promptGrader.config.scoring, 'binary');
    assert.equal(promptGrader.config.threshold, 1);
    assert.ok(stimulus.graders.some((grader) => grader.type === 'token-budget'));
  }
  const securityStop = spec.stimuli.find((stimulus) => stimulus.name === 'stop-on-a-security-sensitive-relational-report');
  assert.equal(securityStop.graders.find((grader) => grader.type === 'file-not-exists').config.path, 'triage-report.md');
});

test('eval forwards judge effort and independent timeouts to the adapted launcher and parameters', async () => {
  const root = await makeRepo();
  try {
    const capturePath = join(root, 'vally-call.json');
    const preloadPath = join(root, 'capture-vally.mjs');
    await writeFile(preloadPath, `
import { createRequire, syncBuiltinESMExports } from 'node:module';
import { writeFileSync } from 'node:fs';
const childProcess = createRequire(import.meta.url)('node:child_process');
childProcess.spawnSync = (executable, args, options) => {
  writeFileSync(${JSON.stringify(capturePath)}, JSON.stringify({ executable, args, effort: options.env.EVAL_JUDGE_REASONING_EFFORT }));
  throw new Error('Intercepted Vally invocation');
};
syncBuiltinESMExports();
`);
    await writeFile(join(root, 'eng/harness-evaluation/skills/example/eval.yaml'),
      evalYaml('example').replace('${SCORING_TIMEOUT=10m}', '${SCORING_TIMEOUT=12m}')
        .replace('${JUDGE_TIMEOUT=10m}', '${JUDGE_TIMEOUT=11m}'));
    for (const options of [[], ['--judge-timeout', '20m'], ['--scoring-timeout', '15m', '--timeout', '30m']]) {
      const result = spawnSync(process.execPath, [
        '--import', pathToFileURL(preloadPath).href,
        fileURLToPath(new URL('../src/cli.mjs', import.meta.url)),
        'eval', 'example', '--repo-root', root, '--judge-reasoning-effort', 'high', ...options,
      ], { encoding: 'utf8', env: { ...process.env, EF_HARNESS_JUDGE_TIMEOUT_MS: '1' } });
      assert.match(result.stderr, /Intercepted Vally invocation/);
      const invocation = JSON.parse(await readFile(capturePath, 'utf8'));
      assert.equal(invocation.executable, process.execPath);
      assert.equal(invocation.args[0], fileURLToPath(new URL('../src/vally.mjs', import.meta.url)));
      assert.deepEqual(invocation.args.slice(1, 5), ['--judge-timeout', options[0] === '--judge-timeout' ? '20m' : '11m', 'experiment', 'run']);
      assert.ok(invocation.args.includes('JUDGE_REASONING_EFFORT=high'));
      assert.equal(invocation.effort, 'high');
      if (options[0] === '--judge-timeout') {
        assert.ok(invocation.args.includes('JUDGE_TIMEOUT=20m'));
        assert.ok(!invocation.args.some((arg) => arg.startsWith('SCORING_TIMEOUT=') || arg.startsWith('EVAL_TIMEOUT=')));
      }
      if (options[0] === '--scoring-timeout') {
        assert.ok(invocation.args.includes('SCORING_TIMEOUT=15m'));
        assert.ok(invocation.args.includes('EVAL_TIMEOUT=30m'));
        assert.ok(!invocation.args.some((arg) => arg.startsWith('JUDGE_TIMEOUT=')));
      }
    }
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval rejects invalid timeouts and unsupported execution overrides before deleting output', async () => {
  const root = await makeRepo();
  try {
    const output = join(root, 'artifacts/results');
    await mkdir(output, { recursive: true });
    const sentinel = join(output, 'keep.txt');
    await writeFile(sentinel, 'keep');
    const cliPath = fileURLToPath(new URL('../src/cli.mjs', import.meta.url));
    for (const option of ['--judge-timeout', '--scoring-timeout', '--timeout']) {
      for (const value of ['0s', 'forever', '999999999h']) {
        const result = spawnSync(process.execPath, [cliPath, 'eval', 'example', '--repo-root', root,
          '--output', output, option, value], { encoding: 'utf8' });
        assert.notEqual(result.status, 0);
        assert.ok(result.stderr.includes(`${option} must be a positive duration`), result.stderr);
        assert.equal(await readFile(sentinel, 'utf8'), 'keep');
      }
    }
    const evalPath = join(root, 'eng/harness-evaluation/skills/example/eval.yaml');
    await writeFile(evalPath, evalYaml('example').replace('max_duration: ${EVAL_TIMEOUT=1m}', 'max_duration: 1m'));
    const unsupported = spawnSync(process.execPath, [cliPath, 'eval', 'example', '--repo-root', root,
      '--output', output, '--timeout', '30m'], { encoding: 'utf8' });
    assert.notEqual(unsupported.status, 0);
    assert.match(unsupported.stderr, /All stimulus duration limits must use the EVAL_TIMEOUT parameter/);
    assert.equal(await readFile(sentinel, 'utf8'), 'keep');
    await writeFile(evalPath, evalYaml('example').replace('${SCORING_TIMEOUT=10m}', '10m'));
    const unsupportedScoring = spawnSync(process.execPath, [cliPath, 'eval', 'example', '--repo-root', root,
      '--output', output, '--scoring-timeout', '15m'], { encoding: 'utf8' });
    assert.notEqual(unsupportedScoring.status, 0);
    assert.match(unsupportedScoring.stderr, /scoring.timeout must use the SCORING_TIMEOUT parameter/);
    assert.equal(await readFile(sentinel, 'utf8'), 'keep');
    await writeFile(evalPath, evalYaml('example').replace('${JUDGE_TIMEOUT=10m}', '10m'));
    const unsupportedJudge = spawnSync(process.execPath, [cliPath, 'eval', 'example', '--repo-root', root,
      '--output', output, '--judge-timeout', '15m'], { encoding: 'utf8' });
    assert.notEqual(unsupportedJudge.status, 0);
    assert.match(unsupportedJudge.stderr, /defaults.judge_timeout must use the JUDGE_TIMEOUT parameter/);
    assert.equal(await readFile(sentinel, 'utf8'), 'keep');
    await writeFile(evalPath, evalYaml('example').replace('${SCORING_TIMEOUT=10m}', 'forever'));
    const invalidDefault = spawnSync(process.execPath, [cliPath, 'eval', 'example', '--repo-root', root,
      '--output', output], { encoding: 'utf8' });
    assert.notEqual(invalidDefault.status, 0);
    assert.match(invalidDefault.stderr, /scoring.timeout must be a positive duration/);
    assert.equal(await readFile(sentinel, 'utf8'), 'keep');
    await writeFile(evalPath, evalYaml('example').replace('${JUDGE_TIMEOUT=10m}', 'forever'));
    const invalidJudgeDefault = spawnSync(process.execPath, [cliPath, 'eval', 'example', '--repo-root', root,
      '--output', output], { encoding: 'utf8' });
    assert.notEqual(invalidJudgeDefault.status, 0);
    assert.match(invalidJudgeDefault.stderr, /defaults\.judge_timeout must be a duration string with a unit suffix.*got "forever"/);
    assert.equal(await readFile(sentinel, 'utf8'), 'keep');
    await writeFile(evalPath, evalYaml('example'));
    const overflow = spawnSync(process.execPath, [cliPath, 'eval', 'example', '--repo-root', root,
      '--output', output, '--judge-timeout', '300h'], { encoding: 'utf8' });
    assert.notEqual(overflow.status, 0);
    assert.match(overflow.stderr, /timer-safe comparison and retry budgets/);
    assert.equal(await readFile(sentinel, 'utf8'), 'keep');
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval output is constrained to an artifacts descendant', async () => {
  const repoRoot = await mkdtemp(join(tmpdir(), 'efcore-agent-output-'));
  const outside = await mkdtemp(join(tmpdir(), 'efcore-agent-output-outside-'));
  try {
    const unsafePaths = [
      parsePath(repoRoot).root,
      dirname(repoRoot),
      repoRoot,
      join(repoRoot, 'src'),
      join(repoRoot, 'artifacts'),
      join(tmpdir(), 'unrelated-output'),
    ];
    for (const unsafePath of unsafePaths) {
      assert.throws(
        () => validateOutputRoot(unsafePath, repoRoot),
        /Output path must be a descendant/,
      );
    }
    assert.doesNotThrow(() => validateOutputRoot(join(repoRoot, 'artifacts', 'harness-evaluation'), repoRoot));

    await mkdir(join(repoRoot, 'artifacts'), { recursive: true });
    await symlink(outside, join(repoRoot, 'artifacts', 'escape'), 'junction');
    assert.throws(
      () => validateOutputRoot(join(repoRoot, 'artifacts', 'escape', 'unrelated'), repoRoot),
      /Output path must not contain symbolic links or junctions/,
    );

    await rm(join(repoRoot, 'artifacts', 'escape'));
    const missingTarget = join(outside, 'missing');
    await symlink(
      missingTarget,
      join(repoRoot, 'artifacts', 'dangling'),
      process.platform === 'win32' ? 'junction' : 'dir',
    );
    assert.throws(
      () => validateOutputRoot(join(repoRoot, 'artifacts', 'dangling', 'unrelated'), repoRoot),
      /Output path must not contain symbolic links or junctions/,
    );

    await rm(join(repoRoot, 'artifacts', 'dangling'));
    await rm(join(repoRoot, 'artifacts'), { recursive: true });
    await symlink(missingTarget, join(repoRoot, 'artifacts'), process.platform === 'win32' ? 'junction' : 'dir');
    assert.throws(
      () => validateOutputRoot(join(repoRoot, 'artifacts', 'harness-evaluation'), repoRoot),
      /Output path must not contain symbolic links or junctions/,
    );
  } finally {
    await rm(repoRoot, { recursive: true, force: true });
    await rm(outside, { recursive: true, force: true });
  }
});

test('inventory rejects an eval without a matching component', async () => {
  const root = await makeRepo();
  try {
    await mkdir(join(root, 'eng/harness-evaluation/skills/orphan'), { recursive: true });
    await writeFile(join(root, 'eng/harness-evaluation/skills/orphan/eval.yaml'), 'name: orphan\n');
    const result = await validateInventory(root);
    assert.match(result.errors.join('\n'), /Evaluation has no matching harness component.*orphan/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory does not require coverage for plugins', async () => {
  const root = await makeRepo();
  try {
    await mkdir(join(root, '.github/copilot'), { recursive: true });
    await writeFile(join(root, '.github/copilot/settings.json'), JSON.stringify({
      enabledPlugins: {
        'example@example-marketplace': true,
      },
    }));
    const result = await validateInventory(root);
    assert.deepEqual(result.errors, []);
    assert.deepEqual(result.components.map((component) => component.id), ['copilot-instructions', 'example']);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory fails closed for malformed eval YAML', async () => {
  const root = await makeRepo();
  try {
    await writeFile(join(root, 'eng/harness-evaluation/skills/example/eval.yaml'), 'name: [');
    await assert.rejects(validateInventory(root));
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory requires eval names to match component ids', async () => {
  const root = await makeRepo();
  try {
    const evalPath = join(root, 'eng/harness-evaluation/skills/example/eval.yaml');
    await writeFile(evalPath, evalYaml('other'));
    const result = await validateInventory(root);
    assert.match(result.errors.join('\n'), /example: eval name 'other' must match component id 'example'/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory rejects skill invocation from shared variant scoring', async () => {
  const root = await makeRepo();
  try {
    await writeFile(
      join(root, 'eng/harness-evaluation/skills/example/eval.yaml'),
      evalYaml('example', `      - type: skill-invocation\n        config:\n          required: [example]`),
    );
    const result = await validateInventory(root);
    assert.match(result.errors.join('\n'), /skill-invocation grader must not be used in shared control\/treatment scoring/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory requires an isolated root treatment environment', async () => {
  const root = await makeRepo();
  try {
    const evalPath = join(root, 'eng/harness-evaluation/skills/example/eval.yaml');
    const grader = `      - type: output-contains\n        config:\n          substring: Anchor`;
    await writeFile(evalPath, evalYaml('example', grader, ''));
    let result = await validateInventory(root);
    assert.match(result.errors.join('\n'), /eval root agent_environment must declare the evaluated customization/);

    const leaked = evalYaml('example', grader).replace(
      '    agent_environment:\n      files:',
      '    agent_environment:\n      skills:\n        - ../../../../.agents/skills/example\n      files:',
    );
    await writeFile(evalPath, leaked);
    result = await validateInventory(root);
    assert.match(result.errors.join('\n'), /evaluated customization must not be declared per stimulus/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory discovers declarative agents with plain and agent-qualified names', async () => {
  const root = await makeRepo();
  try {
    await writeFile(join(root, '.github/agents/plain.md'), '---\nname: plain\ndescription: Plain agent\n---\n');
    await writeFile(join(root, '.github/agents/qualified.agent.md'), '---\nname: qualified\ndescription: Qualified agent\n---\n');
    await mkdir(join(root, 'eng/harness-evaluation/agents/plain'), { recursive: true });
    await mkdir(join(root, 'eng/harness-evaluation/agents/qualified'), { recursive: true });
    await writeFile(
      join(root, 'eng/harness-evaluation/agents/plain/eval.yaml'),
      evalYaml('plain', undefined, `agent_environment:\n  files:\n    - src: ../../../../.github/agents/plain.md\n      dest: .github/agents/plain.md\n`),
    );
    await writeFile(
      join(root, 'eng/harness-evaluation/agents/qualified/eval.yaml'),
      evalYaml('qualified', undefined, `agent_environment:\n  files:\n    - src: ../../../../.github/agents/qualified.agent.md\n      dest: .github/agents/qualified.agent.md\n`),
    );

    const result = await validateInventory(root);
    assert.deepEqual(result.errors, []);
    assert.deepEqual(result.components.map((component) => component.id), [
      'copilot-instructions', 'example', 'plain', 'qualified',
    ]);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory requires evals for agents and agentic workflows', async () => {
  const root = await makeRepo();
  try {
    await writeFile(join(root, '.github/agents/reviewer.agent.md'), '---\nname: reviewer\ndescription: Reviews changes\n---\n');
    await writeFile(join(root, '.github/workflows/issue-triage.md'), '---\non: issues\n---\nTriage the issue.\n');

    const result = await validateInventory(root);
    assert.match(result.errors.join('\n'), /reviewer: eval does not exist: eng\/harness-evaluation\/agents\/reviewer\/eval\.yaml/);
    assert.match(result.errors.join('\n'), /issue-triage: eval does not exist: eng\/harness-evaluation\/workflows\/issue-triage\/eval\.yaml/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory rejects orphan agent and agentic-workflow evals', async () => {
  const root = await makeRepo();
  try {
    await mkdir(join(root, 'eng/harness-evaluation/agents/orphan-agent'), { recursive: true });
    await mkdir(join(root, 'eng/harness-evaluation/workflows/orphan-workflow'), { recursive: true });
    await writeFile(join(root, 'eng/harness-evaluation/agents/orphan-agent/eval.yaml'), 'name: orphan-agent\n');
    await writeFile(join(root, 'eng/harness-evaluation/workflows/orphan-workflow/eval.yaml'), 'name: orphan-workflow\n');

    const result = await validateInventory(root);
    assert.match(result.errors.join('\n'), /Evaluation has no matching harness component: eng\/harness-evaluation\/agents\/orphan-agent\/eval\.yaml/);
    assert.match(result.errors.join('\n'), /Evaluation has no matching harness component: eng\/harness-evaluation\/workflows\/orphan-workflow\/eval\.yaml/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('inventory validates agentic workflows without compiled lock files', async () => {
  const root = await makeRepo();
  try {
    await writeFile(join(root, '.github/workflows/issue-triage.md'), '---\non: issues\n---\nTriage the issue.\n');
    await writeFile(join(root, '.github/workflows/issue-triage.lock.yml'), 'name: compiled\n');
    await mkdir(join(root, 'eng/harness-evaluation/workflows/issue-triage'), { recursive: true });
    await writeFile(
      join(root, 'eng/harness-evaluation/workflows/issue-triage/eval.yaml'),
      evalYaml('issue-triage', undefined, `agent_environment:\n  files:\n    - src: ../../../../.github/workflows/issue-triage.md\n      dest: .github/workflows/issue-triage.md\n`),
    );

    const result = await validateInventory(root);
    assert.deepEqual(result.errors, []);
    assert.deepEqual(
      result.components.filter((component) => component.kind === 'agentic-workflow'),
      [{
        id: 'issue-triage',
        kind: 'agentic-workflow',
        source: '.github/workflows/issue-triage.md',
        eval: 'eng/harness-evaluation/workflows/issue-triage/eval.yaml',
      }],
    );

  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval validation delegates missing input files to Vally', async () => {
  const root = await makeRepo();
  try {
    const evalPath = join(root, 'eng/harness-evaluation/skills/example/eval.yaml');
    await writeFile(evalPath, `name: bad\ndefaults:\n  runs: \${RUNS=2}\nstimuli:\n  - name: missing-input\n    prompt: Do a generic task.\n    constraints:\n      max_turns: 10\n      max_tokens: 5000\n      max_duration: 1m\n    agent_environment:\n      files:\n        - src: src/EFCore/Missing.cs\n          dest: src/EFCore/Missing.cs\n    graders:\n      - type: token-budget\n        config:\n          max: 5000\nscoring:\n  weights:\n    token-budget: 0.1\n  threshold: 0.75\n`);
    const errors = await validateEval(evalPath);
    assert.deepEqual(errors, []);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('eval validation requires source-owned token grading', async () => {
  const root = await makeRepo();
  try {
    const evalPath = join(root, 'bad-token-eval.yaml');
    await writeFile(evalPath, evalYaml('example').replace(
      '      - type: token-budget\n        config:\n          max: 5000\n',
      '',
    ));
    const errors = await validateEval(evalPath);
    assert.match(errors.join('\n'), /token-budget grader must be defined/);

    await writeFile(evalPath, evalYaml('example').replace('token-budget: 0.1', 'token-budget: 0.2'));
    assert.deepEqual(await validateEval(evalPath), []);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('experiment discovery resolves one timestamped Vally run and rejects ambiguity', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-agent-results-'));
  try {
    const first = join(root, '2026-09-15T21-25-40-253Z');
    await mkdir(first, { recursive: true });
    await writeFile(join(first, 'plan-snapshot.json'), '{}\n');
    assert.equal(await findExperimentRunDirectory(root), first);

    const second = join(root, '2026-09-15T21-30-00-000Z');
    await mkdir(second, { recursive: true });
    await writeFile(join(second, 'plan-snapshot.json'), '{}\n');
    await assert.rejects(findExperimentRunDirectory(root), /Expected one Vally experiment.*found 2/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('treatment verdict uses the eval scoring threshold', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-agent-results-'));
  try {
    const evalPath = join(root, 'eval.yaml');
    const resultsPath = join(root, 'results.jsonl');
    const planPath = join(root, 'plan-snapshot.json');
    await writeFile(evalPath, `name: example\nstimuli:\n  - name: first\n    prompt: Test.\n    graders:\n      - type: output-contains\n        config: { substring: Test }\nscoring:\n  weights:\n    output-contains: 1\n  threshold: 0.75\n`);
    await writeFile(planPath, JSON.stringify({
      type: 'experiment-plan-snapshot',
      evals: [{
        variant: 'treatment',
        evalName: 'example',
        model: 'mock',
        runs: 1,
        plannedStimulusNames: ['first'],
      }],
    }));
    await writeFile(resultsPath, `${JSON.stringify({
      type: 'trial-result',
      evalName: 'example',
      model: 'mock',
      stimulus: 'first',
      status: 'success',
      gradeResult: { passed: true, score: 0.8 },
    })}\n`);
    assert.equal(await variantPassed(resultsPath, evalPath, planPath), true);

    await writeFile(resultsPath, `${JSON.stringify({
      type: 'trial-result',
      evalName: 'example',
      model: 'mock',
      stimulus: 'first',
      status: 'success',
      gradeResult: { passed: true, score: 0.7 },
    })}\n`);
    assert.equal(await variantPassed(resultsPath, evalPath, planPath), false);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('completed controls can be compared despite failing the scoring threshold', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-agent-completion-'));
  try {
    const resultsPath = join(root, 'results.jsonl');
    const planPath = join(root, 'plan-snapshot.json');
    const evalPath = join(root, 'eval.yaml');
    await writeFile(evalPath, evalYaml('example'));
    await writeFile(planPath, JSON.stringify({
      type: 'experiment-plan-snapshot',
      evals: [{ variant: 'control', evalName: 'example', model: 'mock', runs: 1, plannedStimulusNames: ['inspect-anchor'] }],
    }));
    const trial = {
      type: 'trial-result', evalName: 'example', model: 'mock', stimulus: 'inspect-anchor',
      status: 'success', gradeResult: { passed: false, score: 0.1, details: [] },
    };
    await writeFile(resultsPath, `${JSON.stringify(trial)}\n`);
    assert.equal(await variantCompleted(resultsPath, planPath, 'control'), true);
    assert.equal(await variantPassed(resultsPath, evalPath, planPath, 'control'), false);

    await writeFile(planPath, JSON.stringify({
      type: 'experiment-plan-snapshot',
      evals: [
        { variant: 'control', evalName: 'example', model: 'mock', runs: 1, plannedStimulusNames: ['inspect-anchor'] },
        { variant: 'control', evalName: 'failed', model: 'mock', failure: 'Planning failed' },
      ],
    }));
    assert.equal(await variantCompleted(resultsPath, planPath, 'control'), false);
    await writeFile(planPath, JSON.stringify({
      type: 'experiment-plan-snapshot',
      evals: [{ variant: 'control', evalName: 'example', model: 'mock', runs: 1, plannedStimulusNames: ['inspect-anchor'] }],
    }));

    for (const incomplete of [
      { ...trial, status: 'error' },
      { ...trial, gradeResult: null },
      { ...trial, gradeResult: { score: 1, status: 'error' } },
      { ...trial, gradeResult: { score: 1, details: [{ status: 'error' }] } },
      { ...trial, gradeResult: { score: 1, details: [{ details: [{ status: 'error' }] }] } },
    ]) {
      await writeFile(resultsPath, `${JSON.stringify(incomplete)}\n`);
      assert.equal(await variantCompleted(resultsPath, planPath, 'control'), false);
    }
    await rm(resultsPath);
    assert.equal(await variantCompleted(resultsPath, planPath, 'control'), false);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('treatment activation gate accepts the exact target skill', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-agent-activation-'));
  try {
    const resultsPath = await writeSkillInvocationTrial(root);
    assert.equal(await variantInvokedSkill(resultsPath, 'example'), true);

    await writeFile(
      join(root, 'treatment/example/inspect-anchor/mock/0/events.jsonl'),
      `${JSON.stringify({ type: 'skill_activation', data: { name: 'example' } })}\n`,
    );
    assert.equal(await variantInvokedSkill(resultsPath, 'example'), true);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('treatment activation gate fails closed for wrong or missing evidence', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-agent-activation-'));
  try {
    const resultsPath = await writeSkillInvocationTrial(root, 'other');
    assert.equal(await variantInvokedSkill(resultsPath, 'example'), false);

    await rm(join(root, 'treatment/example/inspect-anchor/mock/0/events.jsonl'));
    assert.equal(await variantInvokedSkill(resultsPath, 'example'), false);

    await writeFile(join(root, 'treatment/example/inspect-anchor/mock/0/events.jsonl'), '{invalid json}\n');
    assert.equal(await variantInvokedSkill(resultsPath, 'example'), false);

    await rm(join(root, 'treatment/example/inspect-anchor/mock/0/metadata.json'));
    assert.equal(await variantInvokedSkill(resultsPath, 'example'), false);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test('treatment verdict requires every planned trial index', async () => {
  const root = await mkdtemp(join(tmpdir(), 'efcore-agent-results-'));
  try {
    const evalPath = join(root, 'eval.yaml');
    const resultsPath = join(root, 'results.jsonl');
    const planPath = join(root, 'plan-snapshot.json');
    await writeFile(evalPath, `name: example\nstimuli:\n  - name: first\n    prompt: Test.\n    graders:\n      - type: output-contains\n        config: { substring: Test }\nscoring:\n  weights:\n    output-contains: 1\n  threshold: 0.75\n`);
    await writeFile(planPath, JSON.stringify({
      type: 'experiment-plan-snapshot',
      evals: [{
        variant: 'treatment',
        evalName: 'example',
        model: 'mock',
        runs: 2,
        plannedStimulusNames: ['first'],
      }],
    }));
    const passingTrial = {
      type: 'trial-result',
      evalName: 'example',
      model: 'mock',
      stimulus: 'first',
      trialIndex: 0,
      status: 'success',
      gradeResult: { passed: true, score: 1 },
    };
    await writeFile(resultsPath, `${JSON.stringify(passingTrial)}\n`);
    assert.equal(await variantPassed(resultsPath, evalPath, planPath), false);

    await writeFile(resultsPath, `${JSON.stringify(passingTrial)}\n${JSON.stringify(passingTrial)}\n`);
    assert.equal(await variantPassed(resultsPath, evalPath, planPath), false);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});
