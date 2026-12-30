import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { test } from 'node:test';
import { buildWindows, findZip, inspectPlayer } from './build-windows.mjs';
import { redact } from './report.mjs';
import { createApi, readTarget } from './unity-api.mjs';
import { firstError, report as reportOf } from './unity-build.mjs';

const env = { UNITY_ORG_ID: '12345', UNITY_PROJECT_ID: '0f8fad5b-d9cb-469f-a165-70867728950e', GITHUB_REF_NAME: 'main' };
const commit = '0123456789abcdef0123456789abcdef01234567';
const target = readTarget('windows');

// Only the central directory, which is all the check reads.
function zipOf(names) {
  const entries = names.map((name) => {
    const header = Buffer.alloc(46);
    header.writeUInt32LE(0x02014b50, 0);
    header.writeUInt16LE(Buffer.byteLength(name), 28);
    return Buffer.concat([header, Buffer.from(name)]);
  });
  const directory = Buffer.concat(entries);
  const end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0);
  end.writeUInt16LE(names.length, 10);
  end.writeUInt32LE(directory.length, 12);
  return Buffer.concat([directory, end]);
}
const PLAYER = ['LightRaiders.exe', 'UnityPlayer.dll', 'MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll', 'LightRaiders_Data/Managed/LightRaiders.Runtime.dll'];
const zip = zipOf(PLAYER);
const link = 'https://storage.example/app.zip?signature=topsecret';

const ok = (data) => ({ ok: true, status: 200, data, message: null });
const refused = (status) => ({ ok: false, status, data: null, message: `${status} refused` });
const built = (buildStatus, more) => ok({ build: 7, buildStatus, lastBuiltRevision: commit, billableTimeInSeconds: 852, ...more });
const artifacts = (more) => ok([{ key: 'primary', files: [{ filename: 'LightRaiders.zip', href: link, size: zip.length, ...more }] }]);

const answers = () => ({
  'GET buildtargets': ok([{ name: target.name, buildtargetid: 't1', settings: { machineTypeLabel: 'mac', operatingSystemSelected: 'mac', operatingSystemVersion: 'sequoia' } }]),
  'POST builds': { ok: true, status: 202, data: [{ build: 7, buildStatus: 'queued' }], message: null },
  'GET builds': ok([]),
  'GET build': [built('started'), built('success')],
  'DELETE build': ok(null),
  'GET log': ok('Compiling\nAssets/A.cs(3,5): error CS0103: nothing\nmore'),
  'GET failures': ok([]),
  'GET artifacts': artifacts(),
});

// An answer given as a list is consumed in order; its last one repeats.
async function start(overrides = {}, { download = async () => zip, stop, onPause = () => {} } = {}) {
  const replies = { ...answers(), ...overrides };
  const calls = [];
  const api = async (method, path, body) => {
    const kind = /\/buildtargets\?/.test(path) ? 'buildtargets' : /\/builds$/.test(path) ? 'builds' : /\/builds\/\d+$/.test(path) ? 'build' : path.split('/').at(-1);
    calls.push({ method, path, body, kind });
    const reply = replies[`${method} ${kind}`];
    if (!Array.isArray(reply)) return reply;
    return reply.length > 1 ? reply.shift() : reply[0];
  };
  let clock = 0;
  const result = await reportOf(buildWindows, {
    env,
    api,
    target,
    commit,
    download,
    sleep: async (ms) => {
      clock += ms;
      onPause();
    },
    now: () => clock,
    stop,
  });
  const count = (method, kind) => calls.filter((call) => call.method === method && call.kind === kind).length;
  return { ...result, zip: result.result, calls, count };
}

test('the build uses the exact commit of the run', async () => {
  const { zip: saved, calls, count } = await start();
  assert.deepEqual(calls.find((call) => call.method === 'POST').body, { clean: false, commit, branch: 'main' });
  assert.equal(count('POST', 'builds'), 1);
  assert.deepEqual(saved, zip);
});

test('a build of another commit fails the run', async () => {
  const { zip: saved, report } = await start({ 'GET build': built('success', { lastBuiltRevision: 'ffffffff' }) });
  assert.equal(saved, null);
  assert.match(report, /not the commit of this run/);
});

test('the summary shows duration, zip size and Unity minutes', async () => {
  const { report, level } = await start();
  assert.equal(level, 'notice');
  assert.match(report, /commit: 0123456\n/);
  assert.match(report, /machine: mac, mac sequoia/);
  assert.match(report, /duration: 0 min 30 s/);
  assert.match(report, /unity minutes: 14\.2 billable/);
  assert.match(report, /zip size: 0\.0 MB/);
});

test('a failed build ends the run and shows the first error of the Unity log', async () => {
  const { zip: saved, level, report } = await start({ 'GET build': built('failure') });
  assert.equal(saved, null);
  assert.equal(level, 'error');
  assert.match(report, /FAILED: the build ended as failure\nFirst error in the Unity log:\nAssets\/A\.cs\(3,5\): error CS0103/);
  assert.match(report, /unity minutes: 14\.2/);
});

test('the first error is the first error line, not the last lines of the log', () => {
  const log = 'ok\nBuildFailedException: boom\n at x\nUnity player export failed\n';
  assert.equal(firstError(log).lines[0], 'BuildFailedException: boom');
  assert.equal(firstError('a\n0 errors, 0 warnings\nb').title.startsWith('No error line'), true);
});

test('a start refused by the service is reported and not asked again', async () => {
  const { report, count } = await start({ 'POST builds': refused(403) });
  assert.match(report, /refused to start a build: 403 refused/);
  assert.match(report, /no role that allows it to start a build/);
  assert.equal(count('POST', 'builds'), 1);
  assert.equal(count('GET', 'build'), 0);
});

test('a start refused inside the answer is reported', async () => {
  const { report } = await start({ 'POST builds': { ok: true, status: 202, data: [{ error: 'no seats' }], message: null } });
  assert.match(report, /refused to start a build: no seats/);
});

test('an answer without a build number follows the newest build still running', async () => {
  const running = ok([{ build: 6, buildStatus: 'success' }, { build: 7, buildStatus: 'queued' }]);
  const { zip: saved, count } = await start({ 'POST builds': refused(0), 'GET builds': running });
  assert.deepEqual(saved, zip);
  assert.equal(count('POST', 'builds'), 1);
});

test('a few failed reads do not abandon the build', async () => {
  const { zip: saved, count } = await start({ 'GET build': [refused(502), refused(0), built('success')] });
  assert.deepEqual(saved, zip);
  assert.equal(count('DELETE', 'build'), 0);
});

test('a build that takes too long is cancelled', async () => {
  const { report, count } = await start({ 'GET build': built('queued') });
  assert.match(report, /still "queued" after 75 minutes\. The build was cancelled/);
  assert.equal(count('DELETE', 'build'), 1);
});

test('a build that can no longer be read is cancelled', async () => {
  const { report, count } = await start({ 'GET build': refused(404), 'DELETE build': refused(500) });
  assert.match(report, /could not be read/);
  assert.match(report, /cancel it in the Unity dashboard/);
  assert.equal(count('DELETE', 'build'), 3);
});

test('an outage of the service does not cancel a build before the time limit', async () => {
  const { zip: saved, count } = await start({ 'GET build': [...Array(30).fill(refused(502)), built('success')] });
  assert.deepEqual(saved, zip);
  assert.equal(count('DELETE', 'build'), 0);
});

test('cancelling the run cancels the build in Unity', async () => {
  const stop = new AbortController();
  const { zip: saved, report, count } = await start({ 'GET build': built('started'), 'DELETE build': [refused(502), ok(null)] }, { stop: stop.signal, onPause: () => stop.abort() });
  assert.equal(saved, null);
  assert.match(report, /the run was cancelled\. The build was cancelled/);
  assert.equal(count('DELETE', 'build'), 2);
});

test('a wrong zip fails the run and is not returned', async () => {
  const wrong = zipOf(['LightRaiders.exe', 'UnityPlayer.dll', 'GameAssembly.dll']);
  const { zip: saved, level, report } = await start({ 'GET artifacts': ok([{ files: [{ filename: 'a.zip', href: link }] }]) }, { download: async () => wrong });
  assert.equal(saved, null);
  assert.equal(level, 'error');
  assert.match(report, /IL2CPP, not Mono\. It starts with: LightRaiders\.exe, UnityPlayer\.dll/);
});

test('a build without a reported commit is published and the summary says so', async () => {
  const { zip: saved, report } = await start({ 'GET build': built('success', { lastBuiltRevision: undefined }) });
  assert.deepEqual(saved, zip);
  assert.match(report, /commit check: Unity reported no commit/);
});

test('a failed listing or download is read again without building again', async () => {
  let downloads = 0;
  const download = async () => {
    downloads += 1;
    if (downloads < 2) throw new Error('fetch failed');
    return zip;
  };
  const { zip: saved, count } = await start({ 'GET artifacts': [refused(502), artifacts()], 'GET LightRaiders.zip': refused(404) }, { download });
  assert.deepEqual(saved, zip);
  assert.equal(count('POST', 'builds'), 1);
});

test('a link that fails is replaced through the download route of the service', async () => {
  const download = async (href) => {
    if (href === link) throw new Error('403');
    return zip;
  };
  const route = { ok: false, status: 303, data: { url: 'https://storage.example/other' }, message: '303' };
  const { zip: saved } = await start({ 'GET LightRaiders.zip': route }, { download });
  assert.deepEqual(saved, zip);
});

test('a failed build shows the failures the service lists', async () => {
  const { report } = await start({ 'GET build': built('failure'), 'GET failures': ok({ failures: [{ label: 'CompileError' }] }) });
  assert.match(report, /failures: .*CompileError/);
});

test('the cause is shown even after a harmless error line', () => {
  const log = '[Licensing::Module] Error: Access token is unavailable\nError: something minor\nAssets/A.cs(1,1): error CS0103: x';
  assert.match(firstError(log).lines[0], /CS0103/);
});

test('a download that differs from the listing fails', async () => {
  const md5sum = createHash('md5').update(zip).digest('hex');
  assert.deepEqual((await start({ 'GET artifacts': artifacts({ md5sum }) })).zip, zip);
  assert.match((await start({ 'GET artifacts': artifacts({ size: zip.length + 1 }) })).report, /bytes, not/);
  const base64 = createHash('md5').update(zip).digest('base64');
  assert.deepEqual((await start({ 'GET artifacts': artifacts({ md5sum: base64 }) })).zip, zip);
  assert.match((await start({ 'GET artifacts': artifacts({ md5sum: '0'.repeat(32) }) })).report, /corrupted/);
});

test('the signed download link is never printed', async () => {
  const listing = ok([{ files: [{ filename: 'other.log', url: link }] }]);
  const noFile = await start({ 'GET artifacts': listing, 'GET build': built('success', { links: { share: { href: link } } }) });
  assert.match(noFile.report, /no zip/);
  assert.doesNotMatch(noFile.report, /topsecret/);
  const failed = await start({ 'GET build': built('failure'), 'GET log': ok(`error: upload to ${link} failed`), 'GET failures': ok([{ url: link }]) });
  assert.doesNotMatch(redact(failed.report, {}), /topsecret/);
});

test('the primary zip is found among the artifacts or in the download link of the build', () => {
  const symbols = { key: 'symbols', files: [{ filename: 'symbols.zip', href: 'a' }] };
  assert.equal(findZip({}, [symbols, { key: 'primary', files: [{ filename: 'x.log', href: 'b' }, { filename: 'x.ZIP', href: 'c' }] }]).href, 'c');
  assert.equal(findZip({}, [symbols, { primary: true, files: [{ filename: 'x.zip', href: 'c' }] }]).href, 'c');
  assert.equal(findZip({}, [symbols]).href, 'a');
  assert.equal(findZip({ links: { download_primary: { href: 'd' } } }, null).href, 'd');
  assert.equal(findZip({ links: { download_primary: { href: 'd' } } }, [symbols]).href, 'd');
  assert.equal(findZip({}, []), null);
});

test('the zip must hold a Mono player with the game code, whatever Unity calls it', () => {
  const inspect = (names) => inspectPlayer(zipOf(names));
  const without = (name) => PLAYER.filter((entry) => !entry.endsWith(name));
  assert.deepEqual(inspect(['UnityCrashHandler64.exe', ...PLAYER]), { executable: 'LightRaiders.exe' });
  assert.deepEqual(inspect(PLAYER.map((name) => `build/${name}`)), { executable: 'build/LightRaiders.exe' });
  assert.deepEqual(inspect(PLAYER.map((name) => name.replace('LightRaiders', 'Light Raiders').replaceAll('/', '\\'))), { executable: 'Light Raiders.exe' });
  assert.match(inspect(without('UnityPlayer.dll')).problem, /UnityPlayer\.dll/);
  assert.match(inspect(without('LightRaiders.exe')).problem, /no \.exe with the game code/);
  assert.match(inspect(without('LightRaiders.Runtime.dll')).problem, /no \.exe with the game code/);
  assert.match(inspect([...PLAYER, 'GameAssembly.dll']).problem, /IL2CPP/);
});

test('a download that is not a zip is read again without building again', async () => {
  let downloads = 0;
  const download = async () => (++downloads === 1 ? Buffer.from('<html>busy</html>') : zip);
  const listing = ok([{ key: 'primary', files: [{ filename: 'LightRaiders.zip', href: link }] }]);
  const { zip: saved, report, count } = await start({ 'GET artifacts': listing }, { download });
  assert.deepEqual(saved, zip);
  assert.match(report, /executable: LightRaiders\.exe/);
  assert.equal(count('POST', 'builds'), 1);
});

test('the log is read as text', async () => {
  const fetch = async () => new Response('plain error: text', { status: 200 });
  const api = createApi({ keyId: 'a', secret: 'b', fetch });
  assert.equal((await api('GET', '/log', undefined, { asText: true })).data, 'plain error: text');
});
