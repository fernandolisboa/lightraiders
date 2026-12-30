// Starts one Unity build of the run's commit, waits for it and saves its zip. Spends build minutes.
import { createHash } from 'node:crypto';
import { appendFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { oneLine, publish, trimmed } from './report.mjs';
import { createApi, readTarget, refusalFix, scopeOf } from './unity-api.mjs';

const FINISHED = ['success', 'failure', 'canceled', 'unknown'];
const POLL = 30_000;
// Leaves the 90 minutes of the job room to download and publish.
const DEADLINE = 75 * 60_000;
// Answers that waiting will not change, and how many in a row it takes to believe them.
const LASTING = [401, 403, 404];
const LASTING_ANSWERS = 10;
const ATTEMPTS = 3;
// Lines that name the cause come first; a plain "error" also shows up in builds that succeed.
const CAUSE = /error CS\d+|BuildFailedException|Scripts have compiler errors|Player export failed|BUILD FAILED|with a result of 'Failed'/;
const ERROR_LINE = /\berror:|\w+Exception:|^\W*(\[[^\]]*\]\s*)*error\b/i;
const NOISE = /\[Licensing::/;

const shortCommit = (commit) => commit.slice(0, 7);

const cut = (line) => oneLine(line).slice(0, 300);

export function firstError(log) {
  const lines = String(log).split(/\r?\n/).filter((line) => line.trim());
  let at = lines.findIndex((line) => CAUSE.test(line));
  if (at < 0) at = lines.findIndex((line) => ERROR_LINE.test(line) && !NOISE.test(line));
  const found = at < 0 ? lines.slice(-15) : lines.slice(at, at + 5);
  return {
    title: at < 0 ? 'No error line recognised in the Unity log. Its last lines:' : 'First error in the Unity log:',
    lines: found.map(cut),
  };
}

// The player's zip among the files of the answers: the primary artifact, the link the service
// calls primary, or else any zip.
export function findZip(...answers) {
  const found = [];
  const walk = (node, primary) => {
    if (!node || typeof node !== 'object') return;
    if (typeof node.href === 'string' && String(node.filename).toLowerCase().endsWith('.zip')) found.push({ node, primary });
    const inside = primary || node.primary === true || node.key === 'primary';
    Object.values(node).forEach((child) => walk(child, inside));
  };
  walk(answers, false);
  const link = answers.map((answer) => answer?.links?.download_primary).find((candidate) => candidate?.href);
  return found.find((file) => file.primary)?.node ?? link ?? found[0]?.node ?? null;
}

// The names in a zip file, read from its central directory.
export function zipEntries(bytes) {
  const end = bytes.lastIndexOf(Buffer.from([0x50, 0x4b, 0x05, 0x06]));
  if (end < 0) throw new Error('the file is not a zip');
  const names = [];
  let at = bytes.readUInt32LE(end + 16);
  for (let left = bytes.readUInt16LE(end + 10); left > 0; left -= 1) {
    const name = bytes.readUInt16LE(at + 28);
    names.push(bytes.toString('utf8', at + 46, at + 46 + name));
    at += 46 + name + bytes.readUInt16LE(at + 30) + bytes.readUInt16LE(at + 32);
  }
  return names;
}

// The playable game in the zip: its .exe beside UnityPlayer.dll, with the game's code, built with
// Mono. Found by structure, because Unity decides the folder and may decide the name.
export function inspectPlayer(bytes) {
  const names = zipEntries(bytes).map((name) => name.replaceAll('\\', '/'));
  const engine = names.find((name) => /(^|\/)UnityPlayer\.dll$/.test(name));
  if (!engine) return { problem: 'the zip has no Windows player (UnityPlayer.dll)' };
  const root = engine.slice(0, -'UnityPlayer.dll'.length);
  if (names.includes(`${root}GameAssembly.dll`)) return { problem: 'the game was built with IL2CPP, not Mono' };
  const executable = names.find((name) => name.endsWith('.exe') && names.includes(`${name.slice(0, -'.exe'.length)}_Data/Managed/LightRaiders.Runtime.dll`));
  if (!executable) return { problem: 'the zip has no .exe with the game code (LightRaiders.Runtime.dll)' };
  return { executable };
}

// Signed links open the file without a key, so no message may carry one, whatever its field is called.
const withoutLinks = (data) => JSON.stringify(data, (key, value) => (typeof value === 'string' && /^https?:/i.test(value) ? '***' : value))?.slice(0, 1000);

const minutes = (seconds) => (seconds / 60).toFixed(1);

function unityMinutes(build) {
  if (Number.isFinite(build.billableTimeInSeconds)) return `${minutes(build.billableTimeInSeconds)} billable`;
  const seconds = build.totalTimeInSeconds ?? build.buildTimeInSeconds;
  return Number.isFinite(seconds) ? `${minutes(seconds)} (the service reported no billable time)` : 'not reported';
}

class Failure extends Error {}

export async function buildWindows({ env, api, target, commit, download, sleep, now, log = () => {}, stop = new AbortController().signal }, lines = []) {
  const scope = scopeOf(env);
  const targets = await api('GET', `/v2${scope}/buildtargets?include=settings`);
  const found = targets.ok && targets.data.find((candidate) => candidate.name === target.name);
  if (!found) throw new Failure(`no build target "${target.name}": ${targets.message ?? 'run the Unity access check first'}`);
  const builds = `/v2${scope}/buildtargets/${found.buildtargetid}/builds`;
  const settings = found.settings ?? {};
  lines.push(
    `commit: ${shortCommit(commit)}`,
    `unity: ${target.settings.unityVersion}`,
    `machine: ${settings.machineTypeLabel ?? 'unknown'}, ${settings.operatingSystemSelected ?? '?'} ${settings.operatingSystemVersion ?? ''}`.trim(),
  );

  const startedAt = now();
  const number = await startBuild(api, builds, { clean: false, commit, branch: env.GITHUB_REF_NAME });
  const path = `${builds}/${number}`;
  lines.push(`build: #${number}`);
  log(`Build #${number} started`);

  const build = await waitFor({ api, path, sleep, now, log, stop, deadline: startedAt + DEADLINE });
  const seconds = Math.round((now() - startedAt) / 1000);
  lines.push(`result: ${build.buildStatus}`, `duration: ${Math.floor(seconds / 60)} min ${seconds % 60} s`, `unity minutes: ${unityMinutes(build)}`);

  if (build.buildStatus !== 'success') {
    const text = await api('GET', `${path}/log`, undefined, { asText: true });
    const error = text.ok ? firstError(text.data) : { title: `The Unity log could not be read: ${text.message}`, lines: [] };
    const failures = await api('GET', `${path}/failures`);
    const list = failures.data?.failures ?? failures.data;
    if (failures.ok && list?.length) error.lines.push(`failures: ${cut(withoutLinks(list))}`);
    throw new Failure([`the build ended as ${build.buildStatus}`, error.title, ...error.lines].join('\n'));
  }

  const built = build.lastBuiltRevision;
  if (built && !commit.startsWith(built) && !built.startsWith(commit)) {
    throw new Failure(`Unity built ${built}, not the commit of this run`);
  }
  // A build that already spent its minutes is not thrown away.
  if (!built) lines.push('commit check: Unity reported no commit; the Release names the one that was asked for');

  const zip = await fetchZip({ api, path, build, download, sleep });
  lines.push(`zip size: ${(zip.length / 1024 / 1024).toFixed(1)} MB`);
  const { problem, executable } = inspectPlayer(zip);
  if (problem) throw new Failure(`${problem}. It starts with: ${cut(zipEntries(zip).join(', '))}`);
  lines.push(`executable: ${cut(executable)}`);
  return zip;
}

// Reading is safe to repeat, and repeating it is cheaper than another build.
async function fetchZip({ api, path, build, download, sleep }) {
  let problem;
  for (let attempt = 0; attempt < ATTEMPTS; attempt += 1) {
    if (attempt) await sleep(POLL);
    const artifacts = await api('GET', `${path}/artifacts`);
    const file = findZip(build, artifacts.data);
    if (!file) {
      problem = `no zip among the build's files. Build: ${withoutLinks(build.links)} Files: ${artifacts.message ?? withoutLinks(artifacts.data)}`;
      continue;
    }
    try {
      return verified(await downloadFile({ api, path, file, download }), file);
    } catch (error) {
      problem = error.message;
    }
  }
  throw new Failure(problem);
}

// The listed link first; the service's own download route gives another one.
async function downloadFile({ api, path, file, download }) {
  try {
    return await download(file.href);
  } catch (error) {
    if (!file.filename) throw error;
    const answer = await api('GET', `${path}/download/${encodeURIComponent(file.filename)}`, undefined, { redirect: 'manual' });
    if (!answer.data?.url) throw error;
    return download(answer.data.url);
  }
}

function verified(zip, { size, md5sum }) {
  if (size && zip.length !== Number(size)) throw new Failure(`the download has ${zip.length} bytes, not ${size}`);
  if (md5sum) {
    const digest = createHash('md5').update(zip).digest();
    if (md5sum.toLowerCase() !== digest.toString('hex') && md5sum !== digest.toString('base64')) throw new Failure('the download is corrupted (MD5 differs)');
  }
  // An error page or a cut file also arrives as a success; this throws on both.
  zipEntries(zip);
  return zip;
}

// Never asks twice: a second request would be a second build.
async function startBuild(api, builds, request) {
  const answer = await api('POST', builds, request);
  const entry = Array.isArray(answer.data) ? answer.data[0] : answer.data;
  const refused = entry?.error || (answer.status >= 400 && answer.status < 500);
  if (refused) {
    throw new Failure(`the service refused to start a build: ${answer.message ?? entry.error}\n${refusalFix('start a build', answer)}`);
  }
  if (entry?.build) return entry.build;
  // The build may exist even so: follow the newest one still running.
  const list = await api('GET', builds);
  const running = (list.ok ? list.data : []).filter((build) => !FINISHED.includes(build.buildStatus)).map((build) => build.build);
  if (running.length) return Math.max(...running);
  throw new Failure(`the request to start a build answered ${answer.status} without a build number. Look at Build Automation in the Unity dashboard before trying again`);
}

async function waitFor({ api, path, sleep, now, log, stop, deadline }) {
  const stopped = new Promise((resolve) => (stop.aborted ? resolve() : stop.addEventListener('abort', resolve, { once: true })));
  // Cancelling the run gives a few seconds: no read or pause may hold them up.
  const unlessStopped = (work) => Promise.race([work, stopped]);
  const giveUp = async (reason) => {
    let cancelled;
    for (let attempt = 0; attempt < ATTEMPTS && !cancelled?.ok; attempt += 1) cancelled = await api('DELETE', path);
    throw new Failure(`${reason}. ${cancelled.ok ? 'The build was cancelled' : `Cancelling it failed (${cancelled.message}): cancel it in the Unity dashboard`}`);
  };
  let status;
  let unread = 0;
  for (;;) {
    const answer = stop.aborted ? null : await unlessStopped(api('GET', path));
    if (stop.aborted) await giveUp('the run was cancelled');
    if (answer.ok) {
      unread = 0;
      if (answer.data.buildStatus !== status) {
        status = answer.data.buildStatus;
        log(`status: ${cut(status)}`);
      }
      if (FINISHED.includes(status)) return answer.data;
    } else if (LASTING.includes(answer.status) && ++unread >= LASTING_ANSWERS) {
      await giveUp(`the build could not be read: ${answer.message}`);
    }
    if (now() >= deadline) await giveUp(`the build was still "${status}" after ${DEADLINE / 60_000} minutes`);
    await unlessStopped(sleep(POLL));
  }
}

async function downloadZip(href) {
  const response = await fetch(href, { signal: AbortSignal.timeout(300_000) });
  if (!response.ok) throw new Failure(`downloading the zip answered ${response.status}`);
  return Buffer.from(await response.arrayBuffer());
}

export async function run(options) {
  const lines = [];
  try {
    const zip = await buildWindows(options, lines);
    return { zip, level: 'notice', report: lines.join('\n') };
  } catch (error) {
    const reason = error instanceof Failure ? error.message : `unexpected answer: ${error.message}`;
    return { zip: null, level: 'error', report: [`FAILED: ${reason}`, ...lines].join('\n') };
  }
}

async function main() {
  const env = trimmed(process.env);
  // Cancelling the run on GitHub must stop the minutes on Unity too.
  const stop = new AbortController();
  for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => stop.abort());
  const { zip, level, report } = await run({
    env,
    api: createApi({ keyId: env.UNITY_SERVICE_ACCOUNT_ID, secret: env.UNITY_SERVICE_ACCOUNT_SECRET }),
    target: readTarget(),
    commit: env.GITHUB_SHA,
    download: downloadZip,
    sleep: (ms) => new Promise((resolve) => setTimeout(resolve, ms)),
    now: Date.now,
    log: console.log,
    stop: stop.signal,
  });
  publish({ level, title: 'Windows build', heading: 'Windows build', report }, env);
  // A cancelled run can leave a pause or a read pending; do not wait for it.
  if (!zip) process.exit(1);
  const file = join(env.RUNNER_TEMP, `LightRaiders-${shortCommit(env.GITHUB_SHA)}.zip`);
  writeFileSync(file, zip);
  appendFileSync(env.GITHUB_OUTPUT, `zip=${file}\nshort=${shortCommit(env.GITHUB_SHA)}\n`);
}

if (process.argv[1] === fileURLToPath(import.meta.url)) await main();
