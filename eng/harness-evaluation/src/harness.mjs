import { spawnSync } from 'node:child_process';
import { existsSync, lstatSync, realpathSync } from 'node:fs';
import {
  readFile,
  readdir,
} from 'node:fs/promises';
import { basename, dirname, isAbsolute, join, posix, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { hasGraderError, parseTimerDuration } from '@microsoft/vally';
import { parse } from 'yaml';

const moduleDirectory = dirname(fileURLToPath(import.meta.url));
export const defaultRepoRoot = resolve(moduleDirectory, '../../..');
export const packageRoot = resolve(moduleDirectory, '..');
const vallyEntry = fileURLToPath(new URL('./dist/index.js', import.meta.resolve('@microsoft/vally-cli/package.json')));

const evaluationRoot = 'eng/harness-evaluation';
const componentIdPattern = /^[A-Za-z0-9][A-Za-z0-9._-]*$/;
const componentPatterns = [
  { directory: '.github/instructions', suffixes: ['.instructions.md'], kind: 'instruction', evalDirectory: 'instructions' },
  { directory: '.github/agents', suffixes: ['.agent.md', '.md'], kind: 'agent', evalDirectory: 'agents' },
  { directory: '.github/prompts', suffixes: ['.prompt.md'], kind: 'prompt', evalDirectory: 'prompts' },
];

export function validateComponentId(id) {
  if (!componentIdPattern.test(id) || id.includes('..')) {
    throw new Error(`Component id contains invalid characters: ${id}`);
  }
}

export function validateOutputRoot(outputRoot, repoRoot = defaultRepoRoot) {
  const artifactsRoot = resolve(repoRoot, 'artifacts');
  const resolvedOutput = resolve(outputRoot);
  const relativeOutput = relative(artifactsRoot, resolvedOutput);
  if (!relativeOutput || relativeOutput === '..' || relativeOutput.startsWith(`..${sep}`) || isAbsolute(relativeOutput)) {
    throw new Error(`Output path must be a descendant of '${artifactsRoot}': ${outputRoot}`);
  }

  let currentPath = resolve(repoRoot);
  for (const segment of relative(currentPath, resolvedOutput).split(sep)) {
    currentPath = join(currentPath, segment);
    try {
      if (lstatSync(currentPath).isSymbolicLink()) {
        throw new Error(`Output path must not contain symbolic links or junctions: ${currentPath}`);
      }
    } catch (error) {
      if (error?.code === 'ENOENT') {
        break;
      }
      throw error;
    }
  }

  if (existsSync(artifactsRoot)) {
    const canonicalRepoRoot = realpathSync(repoRoot);
    const canonicalArtifactsRoot = realpathSync(artifactsRoot);
    const artifactsRelativeToRepo = relative(canonicalRepoRoot, canonicalArtifactsRoot);
    if (!artifactsRelativeToRepo || artifactsRelativeToRepo === '..'
        || artifactsRelativeToRepo.startsWith(`..${sep}`) || isAbsolute(artifactsRelativeToRepo)) {
      throw new Error(`Repository artifacts path must not escape the checkout: ${artifactsRoot}`);
    }

    let existingAncestor = resolvedOutput;
    while (!existsSync(existingAncestor)) {
      existingAncestor = dirname(existingAncestor);
    }
    const canonicalAncestor = realpathSync(existingAncestor);
    const ancestorRelativeToArtifacts = relative(canonicalArtifactsRoot, canonicalAncestor);
    if (ancestorRelativeToArtifacts === '..' || ancestorRelativeToArtifacts.startsWith(`..${sep}`)
        || isAbsolute(ancestorRelativeToArtifacts)) {
      throw new Error(`Output path must not escape repository artifacts: ${outputRoot}`);
    }
  }
}

function toPosix(path) {
  return path.split(sep).join('/');
}

function normalizeRepoPath(path) {
  const posixPath = toPosix(path).replace(/^\.\//, '');
  const normalized = posix.normalize(posixPath);
  if (!posixPath
    || normalized === '.'
    || posix.isAbsolute(normalized)
    || isAbsolute(path)
    || posixPath.split('/').includes('..')) {
    throw new Error(`Unsafe repository path '${path}'.`);
  }

  return normalized;
}

async function directoryNames(path) {
  if (!existsSync(path)) {
    return [];
  }

  return (await readdir(path, { withFileTypes: true }))
    .filter((entry) => entry.isDirectory())
    .map((entry) => entry.name)
    .sort((left, right) => left.localeCompare(right));
}

async function filesRecursively(root, predicate) {
  if (!existsSync(root)) {
    return [];
  }

  const result = [];
  for (const entry of await readdir(root, { withFileTypes: true })) {
    const path = join(root, entry.name);
    if (entry.isDirectory()) {
      result.push(...await filesRecursively(path, predicate));
    } else if (entry.isFile() && predicate(path)) {
      result.push(path);
    }
  }

  return result;
}

function componentIdFromPath(path, directory, suffixes) {
  const suffix = suffixes.find((candidate) => path.endsWith(candidate));
  return path
    .slice(directory.length + 1, -suffix.length)
    .replaceAll('/', '--');
}

async function discoverNonMcpComponents(repoRoot) {
  const result = [{
    id: 'copilot-instructions',
    kind: 'instruction',
    source: '.github/copilot-instructions.md',
    eval: `${evaluationRoot}/instructions/copilot-instructions/eval.yaml`,
  }];

  for (const name of await directoryNames(join(repoRoot, '.agents/skills'))) {
    const source = `.agents/skills/${name}/SKILL.md`;
    if (existsSync(join(repoRoot, source))) {
      result.push({ id: name, kind: 'skill', source, eval: `${evaluationRoot}/skills/${name}/eval.yaml` });
    }
  }

  for (const componentPattern of componentPatterns) {
    for (const absolutePath of await filesRecursively(
      join(repoRoot, componentPattern.directory),
      (path) => componentPattern.suffixes.some((suffix) => path.endsWith(suffix)),
    )) {
      const source = toPosix(relative(repoRoot, absolutePath));
      const id = componentIdFromPath(source, componentPattern.directory, componentPattern.suffixes);
      const evalPath = `${evaluationRoot}/${componentPattern.evalDirectory}/${id}/eval.yaml`;
      result.push({
        id,
        kind: componentPattern.kind,
        source,
        eval: evalPath,
      });
    }
  }

  return result.sort((left, right) => left.id.localeCompare(right.id));
}

export async function discoverComponents(repoRoot = defaultRepoRoot) {
  return discoverNonMcpComponents(repoRoot);
}

export async function validateEval(evalPath, componentId) {
  const spec = parse(await readFile(evalPath, 'utf8'));
  const errors = [];
  if (componentId !== undefined && spec?.name !== componentId) {
    errors.push(`eval name '${spec?.name}' must match component id '${componentId}'`);
  }
  for (const environment of [spec.agent_environment, ...(spec.stimuli ?? []).map(stimulus => stimulus.agent_environment)]) {
    for (const file of environment?.files ?? []) {
      if ([file.src, file.dest].some(path => typeof path === 'string' && /\.(diff|patch)$/i.test(path))) {
        errors.push('eval input fixtures must use self-contained source snapshots, not .diff or .patch files');
      }
    }
  }

  for (const [index, stimulus] of (spec.stimuli ?? []).entries()) {
    const label = stimulus?.name || `stimuli[${index}]`;
    if ((stimulus.graders ?? []).some((grader) => grader?.type === 'skill-invocation')) {
      errors.push(`${label}: skill-invocation grader must not be used in shared control/treatment scoring; treatment activation is enforced by the runner`);
    }
    if (!(stimulus.graders ?? []).some((grader) => grader?.type === 'token-budget')) {
      errors.push(`${label}: token-budget grader must be defined`);
    }
    const prompts = (stimulus.graders ?? []).filter(grader => grader?.type === 'prompt');
    const config = prompts[0]?.config;
    if (prompts.length !== 1 || typeof config?.prompt !== 'string' || !config.prompt.trim()
      || config.scoring !== 'scale_1_5') {
      errors.push(`${label}: define exactly one prompt grader with explicit instructions and scale_1_5 scoring`);
    }
  }

  return errors;
}

function environmentReferencesComponent(environment, component, evalPath, repoRoot) {
  if (!environment || typeof environment !== 'object') {
    return false;
  }

  const componentPath = resolve(repoRoot, component.kind === 'skill' ? dirname(component.source) : component.source);
  const baseDirectory = dirname(evalPath);
  if (component.kind === 'skill') {
    return (environment.skills ?? []).some((skill) => resolve(baseDirectory, skill) === componentPath);
  }

  return (environment.files ?? []).some(
    (file) => resolve(baseDirectory, file.src) === componentPath || resolve(repoRoot, file.dest) === componentPath,
  );
}

async function validateComponentEnvironment(component, evalPath, repoRoot) {
  const spec = parse(await readFile(evalPath, 'utf8'));
  const errors = [];
  const rootEnvironment = spec.agent_environment;
  const rootReferencesComponent = component.kind === 'skill'
    ? environmentReferencesComponent(rootEnvironment, component, evalPath, repoRoot)
    : (rootEnvironment?.files ?? []).some(
      (file) => resolve(dirname(evalPath), file.src) === resolve(repoRoot, component.source)
        && resolve(repoRoot, file.dest) === resolve(repoRoot, component.source),
    );
  if (!rootReferencesComponent) {
    errors.push('eval root agent_environment must declare the evaluated customization');
  }
  const rootSkills = rootEnvironment?.skills ?? [];
  const rootFiles = rootEnvironment?.files ?? [];
  if ((component.kind === 'skill' && (rootSkills.length !== 1 || rootFiles.length !== 0))
      || (component.kind !== 'skill' && (rootSkills.length !== 0 || rootFiles.length !== 1))) {
    errors.push('eval root agent_environment skills/files must contain only the evaluated customization');
  }
  for (const [index, stimulus] of (spec.stimuli ?? []).entries()) {
    if (environmentReferencesComponent(stimulus.agent_environment, component, evalPath, repoRoot)) {
      errors.push(`${stimulus.name || `stimuli[${index}]`}: evaluated customization must not be declared per stimulus`);
    }
  }
  return errors;
}

export async function validateInventory(repoRoot = defaultRepoRoot) {
  const errors = [];
  const components = await discoverComponents(repoRoot);
  const componentIds = new Set();
  const componentEvals = new Set();

  for (const component of components) {
    try {
      validateComponentId(component.id);
    } catch (error) {
      errors.push(error.message);
      continue;
    }

    if (componentIds.has(component.id)) {
      errors.push(`Duplicate component id: ${component.id}`);
    }
    componentIds.add(component.id);

    const source = normalizeRepoPath(component.source);
    const evalPath = normalizeRepoPath(component.eval);
    componentEvals.add(evalPath);

    if (!existsSync(join(repoRoot, source))) {
      errors.push(`${component.id}: source does not exist: ${source}`);
    }
    if (!existsSync(join(repoRoot, evalPath))) {
      errors.push(`${component.id}: eval does not exist: ${evalPath}`);
    } else {
      const absoluteEvalPath = join(repoRoot, evalPath);
      errors.push(...(await validateEval(absoluteEvalPath, component.id)).map((error) => `${component.id}: ${error}`));
      errors.push(...(await validateComponentEnvironment(component, absoluteEvalPath, repoRoot)).map(
        (error) => `${component.id}: ${error}`,
      ));
    }
  }

  for (const directory of ['skills', 'instructions', 'agents', 'prompts']) {
    for (const absolutePath of await filesRecursively(
      join(repoRoot, evaluationRoot, directory),
      (path) => path.endsWith('eval.yaml'),
    )) {
      const evalPath = toPosix(relative(repoRoot, absolutePath));
      if (!componentEvals.has(evalPath)) {
        errors.push(`Evaluation has no matching harness component: ${evalPath}`);
      }
    }
  }

  return {
    valid: errors.length === 0,
    errors,
    components,
  };
}

export async function resolveComponent(id, repoRoot = defaultRepoRoot) {
  validateComponentId(id);
  const components = await discoverComponents(repoRoot);
  const component = components.find((candidate) => candidate.id === id);
  if (!component) {
    throw new Error(`Unknown component '${id}'.`);
  }

  return component;
}

export async function findExperimentRunDirectory(directory) {
  const matches = await filesRecursively(directory, (path) => path.endsWith(`${sep}plan-snapshot.json`));
  if (matches.length !== 1) {
    throw new Error(`Expected one Vally experiment below '${directory}', found ${matches.length}.`);
  }
  return dirname(matches[0]);
}

export async function readCompletedVariant(resultsFile, planFile, variant) {
  let content;
  try {
    content = await readFile(resultsFile, 'utf8');
  } catch (error) {
    if (error.code === 'ENOENT') {
      return null;
    }
    throw error;
  }
  const records = content.split(/\r?\n/).filter(Boolean).map(JSON.parse);
  const trials = records.filter((record) => record.type === 'trial-result');
  const plan = JSON.parse(await readFile(planFile, 'utf8'));
  if (plan.type !== 'experiment-plan-snapshot' || !Array.isArray(plan.evals)) {
    return null;
  }

  const variantPlans = plan.evals.filter((evalPlan) => evalPlan.variant === variant);
  if (variantPlans.length === 0 || variantPlans.some((evalPlan) =>
    evalPlan.failure || !Number.isSafeInteger(evalPlan.runs) || evalPlan.runs <= 0
      || !Array.isArray(evalPlan.plannedStimulusNames))) {
    return null;
  }

  const trialKeys = trials
    .map((trial) => `${trial.evalName}\0${trial.model ?? ''}\0${trial.stimulus}\0${trial.trialIndex ?? 0}`)
    .sort();
  const plannedTrialKeys = variantPlans
    .flatMap((evalPlan) => evalPlan.plannedStimulusNames.flatMap((stimulus) =>
      Array.from(
        { length: evalPlan.runs },
        (_, trialIndex) => `${evalPlan.evalName}\0${evalPlan.model ?? ''}\0${stimulus}\0${trialIndex}`,
      )))
    .sort();
  if (trials.length === 0 || JSON.stringify(trialKeys) !== JSON.stringify(plannedTrialKeys)) {
    return null;
  }

  if (trials.some((trial) => trial.status !== 'success'
    || !Number.isFinite(trial.gradeResult?.score)
    || typeof trial.gradeResult.passed !== 'boolean'
    || hasGraderError(trial.gradeResult))) {
    return null;
  }

  return trials;
}

export async function variantCompleted(resultsFile, planFile, variant = 'treatment') {
  return (await readCompletedVariant(resultsFile, planFile, variant)) !== null;
}

export function compareStimulusGrades(controlTrials, treatmentTrials) {
  const key = trial => JSON.stringify([trial.evalName, trial.model, trial.stimulus, trial.trialIndex ?? 0]);
  const controls = new Map(controlTrials.map(trial => [key(trial), trial]));
  const promptScore = trial => {
    const grades = trial.gradeResult.details?.filter(grade => grade.graderType === 'prompt');
    const score = grades?.[0]?.score;
    if (grades?.length !== 1 || !Number.isFinite(score) || !Number.isInteger(4 * score) || score < 0 || score > 1) {
      throw new Error(`Expected one normalized 1–5 prompt grade for ${key(trial)}.`);
    }
    return 1 + 4 * score;
  };
  const results = new Map();
  for (const trial of treatmentTrials) {
    const control = controls.get(key(trial));
    if (!control) throw new Error(`Missing matching control trial for ${key(trial)}.`);
    controls.delete(key(trial));
    const totals = results.get(trial.stimulus) ?? { control: 0, treatment: 0, pairs: 0 };
    totals.control += promptScore(control);
    totals.treatment += promptScore(trial);
    totals.pairs++;
    results.set(trial.stimulus, totals);
  }
  if (controls.size || !results.size) throw new Error('Vally control and treatment trials do not match.');
  return [...results].map(([stimulus, { control, treatment, pairs }]) => ({
    stimulus, control: control / pairs, treatment: treatment / pairs, passed: treatment > control,
  }));
}

export async function variantInvokedSkill(resultsFile, requiredSkill) {
  try {
    const records = (await readFile(resultsFile, 'utf8'))
      .split(/\r?\n/)
      .filter(Boolean)
      .map(JSON.parse);
    const trialIds = records
      .filter((record) => record.type === 'trial-result')
      .map((record) => record.itemId);
    if (trialIds.length === 0 || trialIds.some((trialId) => typeof trialId !== 'string')) {
      return false;
    }

    const metadataPaths = await filesRecursively(
      dirname(resultsFile),
      (path) => basename(path) === 'metadata.json',
    );
    const metadataByTrialId = new Map();
    for (const metadataPath of metadataPaths) {
      const metadata = JSON.parse(await readFile(metadataPath, 'utf8'));
      if (typeof metadata.trialId !== 'string' || metadataByTrialId.has(metadata.trialId)) {
        return false;
      }
      metadataByTrialId.set(metadata.trialId, metadataPath);
    }

    for (const trialId of trialIds) {
      const metadataPath = metadataByTrialId.get(trialId);
      if (!metadataPath) {
        return false;
      }

      const events = (await readFile(join(dirname(metadataPath), 'events.jsonl'), 'utf8'))
        .split(/\r?\n/)
        .filter(Boolean)
        .map(JSON.parse);
      if (!events.some((event) =>
        (event.type === 'skill.invoked' || event.type === 'skill_activation')
          && event.data?.name === requiredSkill)) {
        return false;
      }
    }

    return true;
  } catch {
    return false;
  }
}

export function timeoutMilliseconds(value, label) {
  const parsed = parseTimerDuration(value);
  if (!parsed.ok || !Number.isSafeInteger(parsed.ms)) {
    throw new Error(`${label} must be a positive duration within Node's timer range, such as 30s or 10m: ${value}`);
  }
  return parsed.ms;
}

export function runVally(argumentsList, options = {}) {
  const result = spawnSync(process.execPath, [vallyEntry, ...argumentsList], {
    cwd: options.cwd ?? defaultRepoRoot,
    env: { ...process.env, ...options.env },
    encoding: 'utf8',
    stdio: options.inherit ? 'inherit' : 'pipe',
    timeout: options.timeout,
  });

  if (result.error) throw result.error;
  return result;
}
