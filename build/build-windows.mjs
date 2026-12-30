// Builds the Windows game of the run's commit and saves its zip. Spends build minutes.
import { createHash } from 'node:crypto';
import { appendFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readTarget } from './unity-api.mjs';
import { ATTEMPTS, cut, Failure, failureOf, POLL, runBuild, runInWorkflow, shortCommit, withoutLinks } from './unity-build.mjs';

// Leaves the 90 minutes of the job room to download and publish.
const DEADLINE = 75 * 60_000;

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

export async function buildWindows(options, lines) {
  const { api, download, sleep } = options;
  const { build, path } = await runBuild({ deadline: DEADLINE, ...options }, lines);
  if (build.buildStatus !== 'success') throw await failureOf({ api, path, build });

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

async function downloadZip(href) {
  const response = await fetch(href, { signal: AbortSignal.timeout(300_000) });
  if (!response.ok) throw new Failure(`downloading the zip answered ${response.status}`);
  return Buffer.from(await response.arrayBuffer());
}

async function main() {
  const zip = await runInWorkflow(buildWindows, { title: 'Windows build', target: readTarget('windows'), download: downloadZip });
  const short = shortCommit(process.env.GITHUB_SHA);
  const file = join(process.env.RUNNER_TEMP, `LightRaiders-${short}.zip`);
  writeFileSync(file, zip);
  appendFileSync(process.env.GITHUB_OUTPUT, `zip=${file}\nshort=${short}\n`);
}

if (process.argv[1] === fileURLToPath(import.meta.url)) await main();
