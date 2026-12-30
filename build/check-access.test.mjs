import assert from 'node:assert/strict';
import { test } from 'node:test';
import { checkAccess, exitCode, formatReport, pickMachine, repositoryPath } from './check-access.mjs';
import { redact, trimmed } from './report.mjs';
import { createApi, readTarget } from './unity-api.mjs';

const env = {
  UNITY_SERVICE_ACCOUNT_ID: 'key-id',
  UNITY_SERVICE_ACCOUNT_SECRET: 'key-secret',
  UNITY_ORG_ID: '12345',
  UNITY_PROJECT_ID: '0f8fad5b-d9cb-469f-a165-70867728950e',
};
const repositoryUrl = 'git@github.com:owner/repo.git';
const target = readTarget('windows');

const ok = (data) => ({ ok: true, status: 200, data, message: null });
const refused = (status) => ({ ok: false, status, data: null, message: `${status} refused` });
const machine = (overrides) => ({
  label: 'free-mac',
  name: 'Mac',
  operatingSystem: 'mac',
  operatingSystemVersions: ['sequoia'],
  enabled: true,
  freeTierEligible: true,
  ...overrides,
});
const systems = [{ family: 'mac', versions: [{ value: 'sequoia', default: true, deprecated: false }] }];

const answers = () => ({
  'GET project': ok({ name: 'Game' }),
  'GET versions/unity': ok([{ value: target.settings.unityVersion, hidden: false, deprecated: false }]),
  'GET platforms/supported': ok([{ platform: target.platform, operatingSystems: systems }]),
  'GET machinetypes': ok([machine({ label: 'paid', freeTierEligible: false }), machine()]),
  'GET connections': ok([{ id: 'c1', name: 'main', type: 'git', url: repositoryUrl }]),
  'POST scm/checkurl': ok({ isAccessible: true, errorMessages: [] }),
  'GET buildtargets': ok([]),
  'POST buildtargets': ok({ buildtargetid: 't1' }),
  'PUT buildtargets': ok({}),
});

async function run(overrides = {}, environment = env, { write = true, file = target } = {}) {
  const calls = [];
  const replies = { ...answers(), ...overrides };
  const api = async (method, path, body) => {
    calls.push({ method, path, body });
    const name = ['versions/unity', 'platforms/supported', 'machinetypes', 'connections', 'scm/checkurl', 'buildtargets'].find((part) => path.includes(part));
    const reply = replies[`${method} ${name ?? 'project'}`];
    return typeof reply === 'function' ? reply(body) : reply;
  };
  const items = await checkAccess({ env: environment, api, repositoryUrl, target: file, write });
  const status = Object.fromEntries(items.map((item) => [item.id, item.status]));
  const writes = calls.filter((call) => call.path.includes('buildtargets') && call.method !== 'GET');
  return { items, status, calls, writes };
}

test('everything in place passes and creates the target on a free machine', async () => {
  const { items, writes } = await run();
  assert.deepEqual(items.filter((item) => item.status !== 'pass').map((item) => item.id), []);
  assert.equal(exitCode(items), 0);
  assert.equal(writes.length, 1);
  assert.equal(writes[0].method, 'POST');
  assert.equal(writes[0].body.connectionId, 'c1');
  assert.equal(writes[0].body.settings.machineTypeLabel, 'free-mac');
  assert.equal(writes[0].body.settings.operatingSystemVersion, 'sequoia');
  assert.equal(writes[0].body.settings.autoBuild, false);
});

test('the target of the same name is updated with the full settings, not duplicated', async () => {
  const list = [{ name: 'other', buildtargetid: 'o1' }, { name: target.name, buildtargetid: 't1' }];
  const { writes, status } = await run({ 'GET buildtargets': ok(list) });
  assert.equal(writes[0].method, 'PUT');
  assert.match(writes[0].path, /\/buildtargets\/t1$/);
  assert.equal(writes[0].body.connectionId, 'c1');
  assert.equal(writes[0].body.settings.machineTypeLabel, 'free-mac');
  assert.equal(writes[0].body.settings.unityVersion, target.settings.unityVersion);
  assert.equal(status['build target'], 'pass');
});

test('a refused update fails the build target', async () => {
  const { status } = await run({ 'GET buildtargets': ok([{ name: target.name, buildtargetid: 't1' }]), 'PUT buildtargets': refused(403) });
  assert.equal(status['build target'], 'fail');
});

test('a pull request run writes nothing', async () => {
  const { writes, items } = await run({}, env, { write: false });
  assert.equal(writes.length, 0);
  assert.match(items.at(-1).detail, /would be created/);
  assert.equal(exitCode(items), 0);
});

test('a target that builds automatically is never written', async () => {
  const automatic = { ...target, settings: { ...target.settings, autoBuild: true } };
  const { status, writes } = await run({}, env, { file: automatic });
  assert.equal(status['build target'], 'fail');
  assert.equal(writes.length, 0);
});

test('a refused call fails its own item and writes nothing', async () => {
  const cases = {
    'GET versions/unity': 'unity version',
    'GET platforms/supported': 'free machine',
    'GET machinetypes': 'free machine',
    'GET connections': 'connection',
    'POST scm/checkurl': 'repository',
    'GET buildtargets': 'build target',
  };
  for (const [call, item] of Object.entries(cases)) {
    const { status, writes, items } = await run({ [call]: refused(500) });
    assert.equal(status[item], 'fail', call);
    assert.equal(writes.length, 0, call);
    assert.equal(exitCode(items), 1, call);
  }
});

test('a hidden or deprecated Unity version is not offered', async () => {
  for (const flag of ['hidden', 'deprecated']) {
    const { status, writes } = await run({ 'GET versions/unity': ok([{ value: target.settings.unityVersion, [flag]: true }]) });
    assert.equal(status['unity version'], 'fail', flag);
    assert.equal(writes.length, 0, flag);
  }
});

test('a project that is not found points at the two ids', async () => {
  const { status, items } = await run({ 'GET project': refused(404) });
  assert.equal(status['sign-in'], 'pass');
  assert.match(items.find((item) => item.id === 'project').fix, /UNITY_ORG_ID and UNITY_PROJECT_ID/);
});

test('an answer in an unexpected shape still produces a report', async () => {
  const { status, items, writes } = await run({ 'GET connections': ok({ items: [] }) });
  assert.equal(status['unexpected answer'], 'fail');
  assert.equal(status['free machine'], 'pass');
  assert.equal(status['build target'], 'skip');
  assert.equal(writes.length, 0);
  assert.equal(exitCode(items), 1);
});

test('a second connection is used when the first cannot read the repository', async () => {
  const two = ['stale', 'good'].map((id) => ({ id, name: id, type: 'git', url: repositoryUrl }));
  const check = (body) => ok({ isAccessible: body.connectionId === 'good' });
  const { status, writes } = await run({ 'GET connections': ok(two), 'POST scm/checkurl': check });
  assert.equal(status.repository, 'pass');
  assert.equal(writes[0].body.connectionId, 'good');
});

test('a read-only token is suggested only when Unity answers about the repository', async () => {
  const fixOf = async (answer) => (await run({ 'POST scm/checkurl': answer })).items.find((item) => item.id === 'repository').fix;
  assert.match(await fixOf(ok({ isAccessible: false })), /Contents: Read-only/);
  assert.doesNotMatch(await fixOf(refused(500)), /Contents: Read-only/);
});

test('spaces around a pasted secret are ignored', () => {
  assert.equal(trimmed({ UNITY_SERVICE_ACCOUNT_SECRET: ' key \n' }).UNITY_SERVICE_ACCOUNT_SECRET, 'key');
});

test('a missing secret fails by name and calls nothing', async () => {
  const { status, calls } = await run({}, { ...env, UNITY_SERVICE_ACCOUNT_SECRET: '' });
  assert.equal(status['secret UNITY_SERVICE_ACCOUNT_SECRET'], 'fail');
  assert.equal(status['build target'], 'skip');
  assert.equal(calls.length, 0);
});

test('a non-numeric organization id fails', async () => {
  const { status } = await run({}, { ...env, UNITY_ORG_ID: 'my-org' });
  assert.equal(status['variable UNITY_ORG_ID'], 'fail');
});

test('a rejected key fails the sign-in', async () => {
  const { status } = await run({ 'GET project': refused(401) });
  assert.equal(status['sign-in'], 'fail');
  assert.equal(status.project, 'skip');
});

test('a missing role on the project is told apart from a bad key', async () => {
  const { status, items } = await run({ 'GET project': refused(403) });
  assert.equal(status['sign-in'], 'pass');
  assert.equal(status.project, 'fail');
  assert.match(items.find((item) => item.id === 'project').fix, /read the project/);
});

test('a Unity version the service does not offer stops before writing', async () => {
  const { status, writes } = await run({ 'GET versions/unity': ok([]) });
  assert.equal(status['unity version'], 'fail');
  assert.equal(writes.length, 0);
});

test('no included machine stops before writing', async () => {
  const { status, writes, items } = await run({ 'GET machinetypes': ok([machine({ sku: 'MAC-PREMIUM', freeTierEligible: false })]) });
  assert.equal(status['free machine'], 'fail');
  assert.match(items.find((item) => item.id === 'free machine').detail, /offered: MAC-PREMIUM/);
  assert.equal(writes.length, 0);
});

test('a machine from the pricing page is used, with a warning, when none is marked free', async () => {
  const offered = [
    machine({ label: 'micro', sku: 'WIN-MICRO', operatingSystem: 'windows', operatingSystemVersions: ['windows11'], freeTierEligible: false }),
    machine({ label: 'premium', sku: 'MAC-PREMIUM', freeTierEligible: false }),
    machine({ label: 'standard', sku: 'MAC-STANDARD', freeTierEligible: false }),
  ];
  const { status, writes } = await run({ 'GET machinetypes': ok(offered) });
  assert.equal(status['free machine'], 'warn');
  assert.equal(writes[0].body.settings.machineTypeLabel, 'standard');
});

test('a missing connection stops before writing', async () => {
  const other = [{ id: 'x', name: 'other', type: 'git', url: 'git@github.com:owner/other.git' }];
  const { status, writes } = await run({ 'GET connections': ok(other) });
  assert.equal(status.connection, 'fail');
  assert.equal(status.repository, 'skip');
  assert.equal(writes.length, 0);
});

test('a repository Unity cannot read stops before writing', async () => {
  const { status, writes } = await run({ 'POST scm/checkurl': ok({ isAccessible: false, errorMessages: ['denied'] }) });
  assert.equal(status.repository, 'fail');
  assert.equal(writes.length, 0);
});

test('a refused target creation names the action', async () => {
  const { items } = await run({ 'POST buildtargets': refused(403) });
  assert.match(items.at(-1).fix, /create a build target/);
});

test('the operating system version must both build the platform and run on the machine', () => {
  const versions = [
    { value: 'old', default: true, deprecated: true },
    { value: 'sequoia', default: false, deprecated: false },
  ];
  const picked = pickMachine([machine({ operatingSystemVersions: ['old', 'sequoia'] })], [{ family: 'mac', versions }]);
  assert.equal(picked.osVersion, 'sequoia');
  assert.equal(pickMachine([machine({ operatingSystemVersions: ['tahoe'] })], systems), null);
  assert.equal(pickMachine([machine({ enabled: false })], systems), null);
});

test('Windows Micro is the fallback when Mac Standard cannot build, and a disabled machine never is', () => {
  const windows = [{ family: 'windows', versions: [{ value: 'windows11', default: true }] }];
  const micro = machine({ sku: 'WIN-MICRO', freeTierEligible: false, operatingSystem: 'windows', operatingSystemVersions: ['windows11'] });
  const mac = machine({ sku: 'MAC-STANDARD', freeTierEligible: false, operatingSystemVersions: ['ventura'] });
  assert.equal(pickMachine([mac, micro], [...systems, ...windows]).machine.sku, 'WIN-MICRO');
  assert.equal(pickMachine([{ ...micro, enabled: false }], windows), null);
});

test('the repository is recognized in every spelling of its URL', () => {
  for (const url of ['git@github.com:Owner/Repo.git', 'https://github.com/owner/repo', 'ssh://git@github.com/owner/repo.git']) {
    assert.equal(repositoryPath(url), 'owner/repo');
  }
  assert.equal(repositoryPath('***'), null);
});

test('secrets and email addresses never reach the report', () => {
  const text = formatReport([{ id: 'x', status: 'fail', detail: 'key-secret of someone@example.com', fix: 'key-id' }]);
  assert.doesNotMatch(redact(text, env), /key-secret|key-id|someone@example\.com/);
  assert.match(redact(repositoryUrl, env), /git@github\.com/);
});

test('tokens in a URL never reach the report', () => {
  const text = redact('fatal: https://user:github_pat_abc123@github.com/owner/repo denied for ghp_zzz', env);
  assert.doesNotMatch(text, /github_pat_abc123|ghp_zzz|user:/);
});

test('service text cannot add lines or close the code block', () => {
  const report = formatReport([{ id: 'x', status: 'fail', detail: 'bad\n::error::no\n```', fix: 'a\rb' }]);
  assert.equal(report.split('\n').length, 2);
  assert.doesNotMatch(report, /`/);
});

test('an empty answer is fine for a write and not for a read', async () => {
  const api = createApi({ keyId: 'a', secret: 'b', fetch: async () => new Response('') });
  assert.equal((await api('PUT', '/v2/x', {})).ok, true);
  assert.equal((await api('GET', '/v2/x')).ok, false);
});

test('the API signs every call with the service account key', async () => {
  let sent;
  const fetch = async (url, options) => {
    sent = { url, options };
    return new Response('{"name":"Game"}');
  };
  const answer = await createApi({ keyId: 'a', secret: 'b', fetch })('GET', '/v2/x');
  assert.equal(sent.options.headers.Authorization, `Basic ${Buffer.from('a:b').toString('base64')}`);
  assert.equal(answer.data.name, 'Game');
});

test('a refusal carries its status and the reason the service gave', async () => {
  const fetch = async () => new Response('{"detail":"Not authorized"}', { status: 403 });
  const answer = await createApi({ keyId: 'a', secret: 'b', fetch })('GET', '/v2/x');
  assert.deepEqual([answer.ok, answer.status, answer.message], [false, 403, '403 Not authorized']);
});

test('a network error is an answer, not a crash', async () => {
  const fetch = async () => {
    throw new Error('offline');
  };
  const answer = await createApi({ keyId: 'a', secret: 'b', fetch })('GET', '/v2/x');
  assert.deepEqual([answer.ok, answer.message], [false, 'offline']);
});
