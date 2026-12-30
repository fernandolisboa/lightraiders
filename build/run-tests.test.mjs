import assert from 'node:assert/strict';
import { test } from 'node:test';
import { runTests } from './run-tests.mjs';
import { readTarget } from './unity-api.mjs';
import { report } from './unity-build.mjs';

const env = { UNITY_ORG_ID: '12345', UNITY_PROJECT_ID: '0f8fad5b-d9cb-469f-a165-70867728950e', GITHUB_REF_NAME: 'main' };
const commit = '0123456789abcdef0123456789abcdef01234567';
const target = readTarget('tests');
const ok = (data) => ({ ok: true, status: 200, data, message: null });

const failedCase = (fullname, message) => ({ methodname: fullname.split('.').at(-1), fullname, result: 'Failed', failure: { message } });
const suite = (passed, failures = []) => ({
  passed,
  failed: failures.length,
  'test-run': { result: failures.length ? 'Failed' : 'Passed', 'test-suite': { name: 'all', result: 'Failed', 'test-case': [{ methodname: 'Fine', fullname: 'A.Fine', result: 'Passed' }, ...failures] } },
});

async function start(buildStatus, testResults) {
  const calls = [];
  const api = async (method, path) => {
    calls.push(`${method} ${path.split('/').at(-1)}`);
    if (path.includes('/buildtargets?')) return ok([{ name: 'windows-x64', buildtargetid: 'w' }, { name: 'tests', buildtargetid: 't1' }]);
    if (method === 'POST') return ok([{ build: 7 }]);
    if (path.endsWith('/log')) return ok('Assets/A.cs(3,5): error CS0103: nothing');
    if (path.endsWith('/failures')) return ok([]);
    if (path.endsWith('?include=testResults')) return ok({ testResults });
    assert.match(path, /\/buildtargets\/t1\/builds\/7$/);
    return ok({ build: 7, buildStatus, lastBuiltRevision: commit });
  };
  let clock = 0;
  const result = await report(runTests, { env, api, target, commit, sleep: async (ms) => { clock += ms; }, now: () => clock });
  return { ...result, calls };
}

test('both suites passing pass the run and are counted', async () => {
  const { level, report: text } = await start('success', { unit_test_editmode: suite(6), unit_test_playmode: suite(44) });
  assert.equal(level, 'notice');
  assert.match(text, /EditMode: 6 passed, 0 failed\nPlayMode: 44 passed, 0 failed/);
});

test('failed tests are named with their message', async () => {
  const failures = [failedCase('RaiderAimTests.Observed', 'Client B never observed\nA facing')];
  const { level, report: text } = await start('failure', { unit_test_editmode: suite(6), unit_test_playmode: suite(43, failures) });
  assert.equal(level, 'error');
  assert.match(text, /FAILED: 1 test\(s\) failed\n- RaiderAimTests\.Observed: Client B never observed A facing\n/);
});

test('failed tests fail the run even when Unity calls the build a success', async () => {
  const { level } = await start('success', { unit_test_editmode: suite(6), unit_test_playmode: suite(43, [failedCase('A.B', 'x')]) });
  assert.equal(level, 'error');
});

test('a suite that did not run fails the run', async () => {
  const { level, report: text } = await start('success', { unit_test_editmode: suite(6) });
  assert.equal(level, 'error');
  assert.match(text, /no passed test in PlayMode/);
  assert.match((await start('success', undefined)).report, /no passed test in EditMode and PlayMode/);
});

test('a build that failed before the tests shows the first error of the log', async () => {
  assert.match((await start('failure', undefined)).report, /the build ended as failure\nFirst error in the Unity log:\nAssets\/A\.cs\(3,5\): error CS0103/);
});

test('a long list of failures is cut', async () => {
  const failures = Array.from({ length: 23 }, (_, index) => failedCase(`A.T${index}`, 'x'));
  const { report: text } = await start('failure', { unit_test_playmode: suite(1, failures) });
  assert.match(text, /23 test\(s\) failed/);
  assert.match(text, /\.\.\. and 3 more/);
});

test('a hung run is cancelled after 30 minutes', async () => {
  const { report: text, calls } = await start('started', undefined);
  assert.match(text, /still "started" after 30 minutes\. The build was cancelled/);
  assert.equal(calls.filter((call) => call === 'DELETE 7').length, 1);
});
