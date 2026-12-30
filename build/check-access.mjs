// Checks everything Build Automation needs before the first build, then creates
// or updates the build target. Starts no build, so it spends no build minutes.
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { oneLine, publish, SECRETS, trimmed } from './report.mjs';
import { ACCOUNTS_PAGE, createApi, readTarget, refusalFix, scopeOf } from './unity-api.mjs';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const VARIABLES = [
  { name: 'UNITY_ORG_ID', format: /^\d+$/, expected: 'the numeric organization id' },
  { name: 'UNITY_PROJECT_ID', format: UUID, expected: 'the project id (a UUID)' },
];
const NOT_REACHED = ['sign-in', 'project', 'unity version', 'free machine', 'connection', 'repository', 'build target'];

const pass = (id, detail) => ({ id, status: 'pass', detail });
const fail = (id, detail, fix) => ({ id, status: 'fail', detail, fix });
const warn = (id, detail) => ({ id, status: 'warn', detail });
const skip = (id, detail) => ({ id, status: 'skip', detail });

// "owner/repo" of a GitHub URL in any of its spellings, or null.
export function repositoryPath(url) {
  const match = /github\.com[:/]+([^/]+\/[^/]+?)(\.git)?\/?$/i.exec(url ?? '');
  return match ? match[1].toLowerCase() : null;
}

// The connections of this repository, each tried until Unity can read it through one.
async function checkRepository(api, scope, candidates) {
  let refusal;
  for (const connection of candidates) {
    const access = await api('POST', `/v2${scope}/scm/checkurl`, { type: connection.type, url: connection.url, connectionId: connection.id });
    if (access.ok && access.data?.isAccessible) return { connection };
    refusal ??= { connection, access };
  }
  const { access } = refusal;
  // Only an answer about the repository itself points at its credential. The SSH key of the
  // organization is already the deploy key of another game, and GitHub takes a key only once.
  if (!access.ok) return { detail: access.message, fix: refusalFix('check the repository', access) };
  return {
    detail: (access.data?.errorMessages ?? []).join(' ') || 'not reachable',
    fix: 'Reconnect the repository in Unity with a fine-grained GitHub token that has only Contents: Read-only on this repository. Do not regenerate the SSH key: another game depends on it.',
  };
}

// The machines Unity Personal includes monthly minutes on, best first.
// https://unity.com/products/pricing-updates
const INCLUDED_SKUS = ['MAC-STANDARD', 'WIN-MICRO'];

// The first candidate that runs an operating system version the platform builds on.
function fit(candidates, operatingSystems) {
  for (const machine of candidates) {
    const system = operatingSystems.find((entry) => entry.family === machine.operatingSystem);
    const usable = (system?.versions ?? []).filter((version) => !version.deprecated && machine.operatingSystemVersions.includes(version.value));
    const version = usable.find((entry) => entry.default) ?? usable[0];
    if (version) return { machine, family: system.family, osVersion: version.value };
  }
  return null;
}

// Prefers a machine the service marks as free. It may mark none, so the ones
// the pricing page includes are the fallback, flagged as not confirmed.
export function pickMachine(machineTypes, operatingSystems) {
  const enabled = machineTypes.filter((type) => type.enabled);
  const marked = fit(enabled.filter((type) => type.freeTierEligible), operatingSystems);
  if (marked) return { ...marked, markedFree: true };
  const included = INCLUDED_SKUS.flatMap((sku) => enabled.filter((type) => type.sku === sku));
  const fallback = fit(included, operatingSystems);
  return fallback && { ...fallback, markedFree: false };
}

export function targetBody(target, { connectionId, machine, family, osVersion }) {
  return {
    ...target,
    connectionId,
    settings: {
      ...target.settings,
      machineTypeLabel: machine.label,
      operatingSystemSelected: family,
      operatingSystemVersion: osVersion,
    },
  };
}

function checkConfiguration(env) {
  const items = SECRETS.map((name) =>
    env[name]
      ? pass(`secret ${name}`, 'set')
      : fail(`secret ${name}`, 'empty or missing', `Add the repository secret ${name} at Settings > Secrets and variables > Actions > Secrets.`),
  );
  for (const { name, format, expected } of VARIABLES) {
    const value = env[name]?.trim();
    const fix = `Set the repository variable ${name} to ${expected} at Settings > Secrets and variables > Actions > Variables.`;
    if (!value) items.push(fail(`variable ${name}`, 'empty or missing', fix));
    else if (!format.test(value)) items.push(fail(`variable ${name}`, `"${value}" is not ${expected}`, fix));
    else items.push(pass(`variable ${name}`, 'set'));
  }
  return items;
}

// Appends to `items` as it goes, so a crash still reports what was checked.
async function checkService({ env, api, repositoryUrl, target, write }, items) {
  const failed = () => items.some((item) => item.status === 'fail');
  if (failed()) return 'the configuration above is incomplete';

  const scope = scopeOf(env);

  const project = await api('GET', `/v2${scope}`);
  if (!project.ok) {
    const fix =
      project.status === 404
        ? 'Check that UNITY_ORG_ID and UNITY_PROJECT_ID belong to the project that has Build Automation turned on.'
        : refusalFix('read the project', project);
    if (project.status === 403 || project.status === 404) items.push(pass('sign-in', 'the key is accepted'), fail('project', project.message, fix));
    else items.push(fail('sign-in', project.message, fix));
    return 'the project could not be read';
  }
  items.push(pass('sign-in', 'the key is accepted'), pass('project', `"${project.data.name}" is readable`));

  const version = target.settings.unityVersion;
  const versions = await api('GET', `/v2${scope}/versions/unity`);
  const entry = versions.ok && versions.data.find((candidate) => candidate.value === version);
  if (!versions.ok) items.push(fail('unity version', versions.message, refusalFix('list Unity versions', versions)));
  else if (!entry || entry.hidden || entry.deprecated) items.push(fail('unity version', `the service does not offer ${version}`, 'Send this run to a Claude session: the version needs a change.'));
  else items.push(pass('unity version', `${version} is offered`));

  const platforms = await api('GET', `/v2/platforms/supported?platform=${target.platform}&unityVersion=${version}`);
  const machineTypes = await api('GET', `/v2${scope}/machinetypes`);
  let build = null;
  if (!platforms.ok || !machineTypes.ok) {
    const answer = platforms.ok ? machineTypes : platforms;
    items.push(fail('free machine', answer.message, refusalFix('list build machines', answer)));
  } else {
    const systems = platforms.data.find((candidate) => candidate.platform === target.platform)?.operatingSystems ?? [];
    build = pickMachine(machineTypes.data, systems);
    const name = build && `${build.machine.name} (${build.family} ${build.osVersion})`;
    if (!build) {
      const offered = machineTypes.data.map((type) => type.sku).join(', ') || 'none';
      items.push(fail('free machine', `no included machine builds ${target.platform} with ${version}; offered: ${offered}`, 'Stop here and go back to planning. Do not add a card.'));
    } else if (build.markedFree) {
      items.push(pass('free machine', name));
    } else {
      items.push(warn('free machine', `the service marks no machine as free; using ${name}, which Unity's pricing page includes. Confirm no card is registered before the first build`));
    }
  }

  const connections = await api('GET', `/v3${scope}/connections`);
  if (!connections.ok) {
    items.push(fail('connection', connections.message, refusalFix('list connections', connections)));
  } else {
    const wanted = repositoryPath(repositoryUrl);
    const candidates = connections.data.filter((candidate) => repositoryPath(candidate.url) === wanted);
    if (candidates.length === 0) {
      items.push(fail('connection', `${connections.data.length} connection(s), none for this repository`, `At cloud.unity.com, open Build Automation settings and connect the repository with Manual setup > Git and the URL ${repositoryUrl}.`));
    } else {
      const { connection, detail, fix } = await checkRepository(api, scope, candidates);
      const named = connection ?? candidates[0];
      items.push(pass('connection', `"${named.name}" (${named.type}), ${candidates.length} for this repository`));
      items.push(connection ? pass('repository', 'Unity can read it') : fail('repository', detail, fix));
      if (connection) build = build && { ...build, connectionId: connection.id };
    }
  }

  if (failed()) return 'fix the items above first';

  if (target.settings.autoBuild !== false) {
    items.push(fail('build target', 'the target file turns automatic builds on', 'Set "autoBuild": false in its build/*-target.json: only the button starts a build.'));
    return;
  }
  const targets = `/v2${scope}/buildtargets`;
  const list = await api('GET', `${targets}?include=settings`);
  if (!list.ok) {
    items.push(fail('build target', list.message, refusalFix('list build targets', list)));
    return;
  }
  const existing = list.data.find((candidate) => candidate.name === target.name);
  const action = existing ? 'update' : 'create';
  if (!write) {
    items.push(pass('build target', `"${target.name}" would be ${action}d; a pull request run only reads`));
    return;
  }
  const body = targetBody(target, build);
  const written = existing
    ? await api('PUT', `${targets}/${existing.buildtargetid}`, body)
    : await api('POST', targets, body);
  items.push(
    written.ok
      ? pass('build target', `"${target.name}" ${action}d`)
      : fail('build target', written.message, refusalFix(`${action} a build target`, written)),
  );
}

export async function checkAccess(options) {
  const items = checkConfiguration(options.env);
  let reason;
  try {
    reason = await checkService(options, items);
  } catch (error) {
    items.push(fail('unexpected answer', error.message, 'Send this run to a Claude session.'));
    reason = 'the service answered something unexpected';
  }
  if (reason) {
    const done = new Set(items.map((item) => item.id));
    items.push(...NOT_REACHED.filter((id) => !done.has(id)).map((id) => skip(id, reason)));
  }
  return items;
}

export const exitCode = (items) => (items.some((item) => item.status === 'fail' || item.status === 'skip') ? 1 : 0);

export function formatReport(items) {
  return items
    .map((item) => `${item.status.toUpperCase()}  ${item.id}: ${oneLine(item.detail)}${item.fix ? `\n      Fix: ${oneLine(item.fix)}` : ''}`)
    .join('\n');
}

async function main() {
  const env = trimmed(process.env);
  const items = await checkAccess({
    env,
    api: createApi({ keyId: env.UNITY_SERVICE_ACCOUNT_ID, secret: env.UNITY_SERVICE_ACCOUNT_SECRET }),
    repositoryUrl: `git@github.com:${env.GITHUB_REPOSITORY}.git`,
    target: readTarget(process.argv[2]),
    // A pull request is not reviewed yet, so its run must not change the live target.
    write: env.GITHUB_EVENT_NAME === 'workflow_dispatch',
  });

  publish({ title: 'Access check', heading: 'Unity access check', report: formatReport(items) }, env);
  process.exitCode = exitCode(items);
}

if (process.argv[1] === fileURLToPath(import.meta.url)) await main();
