// Starts one Unity build of the run's commit and follows it to its end. Spends build minutes.
import { oneLine, publish, trimmed } from './report.mjs';
import { createApi, refusalFix, scopeOf } from './unity-api.mjs';

const FINISHED = ['success', 'failure', 'canceled', 'unknown'];
export const POLL = 30_000;
// Answers that waiting will not change, and how many in a row it takes to believe them.
const LASTING = [401, 403, 404];
const LASTING_ANSWERS = 10;
export const ATTEMPTS = 3;
// Lines that name the cause come first; a plain "error" also shows up in builds that succeed.
const CAUSE = /error CS\d+|BuildFailedException|Scripts have compiler errors|Player export failed|BUILD FAILED|with a result of 'Failed'/;
const ERROR_LINE = /\berror:|\w+Exception:|^\W*(\[[^\]]*\]\s*)*error\b/i;
const NOISE = /\[Licensing::/;

export const shortCommit = (commit) => commit.slice(0, 7);

export const cut = (line, length = 300) => oneLine(line).slice(0, length);

export function firstError(log) {
  const lines = String(log).split(/\r?\n/).filter((line) => line.trim());
  let at = lines.findIndex((line) => CAUSE.test(line));
  if (at < 0) at = lines.findIndex((line) => ERROR_LINE.test(line) && !NOISE.test(line));
  const found = at < 0 ? lines.slice(-15) : lines.slice(at, at + 5);
  return {
    title: at < 0 ? 'No error line recognised in the Unity log. Its last lines:' : 'First error in the Unity log:',
    lines: found.map((line) => cut(line)),
  };
}

// Signed links open the file without a key, so no message may carry one, whatever its field is called.
export const withoutLinks = (data) => JSON.stringify(data, (key, value) => (typeof value === 'string' && /^https?:/i.test(value) ? '***' : value))?.slice(0, 1000);

const minutes = (seconds) => (seconds / 60).toFixed(1);

function unityMinutes(build) {
  if (Number.isFinite(build.billableTimeInSeconds)) return `${minutes(build.billableTimeInSeconds)} billable`;
  const seconds = build.totalTimeInSeconds ?? build.buildTimeInSeconds;
  return Number.isFinite(seconds) ? `${minutes(seconds)} (the service reported no billable time)` : 'not reported';
}

export class Failure extends Error {}

// Returns the finished build, whatever its result, and its path in the API.
export async function runBuild({ env, api, target, commit, sleep, now, deadline, log = () => {}, stop = new AbortController().signal }, lines) {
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

  const build = await waitFor({ api, path, sleep, now, log, stop, deadline: startedAt + deadline, limit: deadline });
  const seconds = Math.round((now() - startedAt) / 1000);
  lines.push(`result: ${build.buildStatus}`, `duration: ${Math.floor(seconds / 60)} min ${seconds % 60} s`, `unity minutes: ${unityMinutes(build)}`);

  const built = build.lastBuiltRevision;
  if (built && !commit.startsWith(built) && !built.startsWith(commit)) {
    throw new Failure(`Unity built ${built}, not the commit of this run`);
  }
  // A build that already spent its minutes is not thrown away.
  if (!built && build.buildStatus === 'success') lines.push('commit check: Unity reported no commit; the one above is the one that was asked for');
  return { build, path };
}

// The failure of a build that did not succeed, with the first error of its log.
export async function failureOf({ api, path, build }) {
  const text = await api('GET', `${path}/log`, undefined, { asText: true });
  const error = text.ok ? firstError(text.data) : { title: `The Unity log could not be read: ${text.message}`, lines: [] };
  const failures = await api('GET', `${path}/failures`);
  const list = failures.data?.failures ?? failures.data;
  if (failures.ok && list?.length) error.lines.push(`failures: ${cut(withoutLinks(list))}`);
  return new Failure([`the build ended as ${build.buildStatus}`, error.title, ...error.lines].join('\n'));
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

async function waitFor({ api, path, sleep, now, log, stop, deadline, limit }) {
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
    if (now() >= deadline) await giveUp(`the build was still "${status}" after ${limit / 60_000} minutes`);
    await unlessStopped(sleep(POLL));
  }
}

// Turns the work into a report; `work` adds what it learns to the lines and returns its product.
export async function report(work, options) {
  const lines = [];
  try {
    const result = await work(options, lines);
    return { result, level: 'notice', report: lines.join('\n') };
  } catch (error) {
    const reason = error instanceof Failure ? error.message : `unexpected answer: ${error.message}`;
    return { result: null, level: 'error', report: [`FAILED: ${reason}`, ...lines].join('\n') };
  }
}

// Runs the work inside a GitHub workflow and publishes its report. Ends the process when it failed.
export async function runInWorkflow(work, { title, target, ...options }) {
  const env = trimmed(process.env);
  // Cancelling the run on GitHub must stop the minutes on Unity too.
  const stop = new AbortController();
  for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => stop.abort());
  const { result, level, report: text } = await report(work, {
    env,
    api: createApi({ keyId: env.UNITY_SERVICE_ACCOUNT_ID, secret: env.UNITY_SERVICE_ACCOUNT_SECRET }),
    target,
    commit: env.GITHUB_SHA,
    sleep: (ms) => new Promise((resolve) => setTimeout(resolve, ms)),
    now: Date.now,
    log: console.log,
    stop: stop.signal,
    ...options,
  });
  publish({ level, title, heading: title, report: text }, env);
  // A cancelled run can leave a pause or a read pending; do not wait for it.
  if (!result) process.exit(1);
  return result;
}
