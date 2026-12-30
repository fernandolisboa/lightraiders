// What no Unity run checks before the minutes are spent: the project files and the workflows.
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { test } from 'node:test';
import { readTarget } from './unity-api.mjs';

const file = (path) => readFileSync(new URL(`../${path}`, import.meta.url), 'utf8');

test('the project declares the Unity version the targets build with', () => {
  const declared = /m_EditorVersion: (\S+)/.exec(file('game/ProjectSettings/ProjectVersion.txt'))[1];
  for (const name of ['windows', 'tests']) assert.equal(declared, readTarget(name).settings.unityVersion.replaceAll('_', '.'), name);
});

test('the game opens on Matins, the only scene in the build', () => {
  const scenes = [...file('game/ProjectSettings/EditorBuildSettings.asset').matchAll(/- enabled: (\d)\n\s+path: (.+)\n\s+guid: (\w+)/g)];
  const [[, enabled, path, guid], ...others] = scenes;
  assert.deepEqual([enabled, path, others.length], ['1', 'Assets/LightRaiders/Scenes/Matins.unity', 0]);
  assert.match(file(`game/${path}.meta`), new RegExp(`guid: ${guid}`));
});

test('the Windows player is built with Mono', () => {
  // IL2CPP for Windows builds only on a Windows machine, and check-access.mjs prefers a Mac.
  const backends = /\n {2}scriptingBackend:\n((?: {4}.+\n)+)/.exec(file('game/ProjectSettings/ProjectSettings.asset'))[1];
  assert.match(backends, /^ {4}Standalone: 0$/m);
});

const workflow = file('.github/workflows/windows-build.yml');

test('the build runs only from the button, on ubuntu-latest for at most 90 minutes', () => {
  assert.match(workflow, /^on:\n {2}workflow_dispatch:\n\n/m);
  assert.match(workflow, /runs-on: ubuntu-latest\n {4}timeout-minutes: 90/);
});

test('the build can write contents and nothing else, and shares the target group', () => {
  assert.match(workflow, /^permissions:\n {2}contents: write\n\n/m);
  assert.match(workflow, /^ {2}group: unity-build-target$/m);
});

test('the secrets reach only the two steps that call Unity', () => {
  const steps = workflow.split(/\n(?= {6}(?:- |#))/).filter((step) => step.includes('secrets.'));
  assert.equal(steps.length, 2);
  for (const step of steps) assert.match(step, /run: (exec )?node build\/(check-access|build-windows)\.mjs/);
});

test('the Release tag exists before the build and leaves with a run that published nothing', () => {
  const tag = workflow.indexOf('git/refs" --silent');
  assert.ok(tag > 0 && tag < workflow.indexOf('node build/build-windows.mjs'));
  assert.match(workflow, /--verify-tag/);
  assert.match(workflow, /if: failure\(\) \|\| cancelled\(\)[\s\S]*git\/refs\/tags\//);
});

test('every action of every workflow is pinned by commit', () => {
  for (const name of readdirSync(new URL('../.github/workflows/', import.meta.url))) {
    for (const [, action] of file(`.github/workflows/${name}`).matchAll(/uses: (\S+)/g)) assert.match(action, /@[0-9a-f]{40}$/, name);
  }
});

test('the Unity tests run only from the button, with read access, in the shared target group', () => {
  const tests = file('.github/workflows/unity-tests.yml');
  assert.match(tests, /^on:\n {2}workflow_dispatch:\n\n/m);
  assert.match(tests, /^permissions:\n {2}contents: read\n\n/m);
  assert.match(tests, /^ {2}group: unity-build-target$/m);
  assert.match(tests, /check-access\.mjs tests\n[\s\S]*run: exec node build\/run-tests\.mjs/);
});

test('the tests target runs both suites, builds no player and never starts by itself', () => {
  const { name, settings } = readTarget('tests');
  const { runUnitTests, runEditModeTests, runPlayModeTests, failedUnitTestFailsBuild, playerExporter } = settings.advanced.unity;
  assert.deepEqual([runUnitTests, runEditModeTests, runPlayModeTests, failedUnitTestFailsBuild, playerExporter.export], [true, true, true, true, false]);
  assert.equal(settings.autoBuild, false);
  assert.notEqual(name, readTarget('windows').name);
});
