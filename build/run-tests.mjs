// Runs the EditMode and PlayMode tests of the run's commit in Unity. Spends build minutes.
import { fileURLToPath } from 'node:url';
import { readTarget } from './unity-api.mjs';
import { cut, Failure, failureOf, runBuild, runInWorkflow } from './unity-build.mjs';

// A hung test must not eat the month: both games share the minutes.
const DEADLINE = 30 * 60_000;
const SUITES = { EditMode: 'unit_test_editmode', PlayMode: 'unit_test_playmode' };
const MOST_FAILURES = 20;

// The failed test cases anywhere in a suite's NUnit tree. Only cases have a method name.
export function failedCases(node) {
  if (!node || typeof node !== 'object') return [];
  if (node.methodname && node.result === 'Failed') return [node];
  return Object.values(node).flatMap(failedCases);
}

const describe = ({ fullname, name, failure }) => `- ${cut(fullname ?? name)}: ${cut(failure?.message ?? 'no message', 800)}`;

export async function runTests(options, lines) {
  const { api } = options;
  const { build, path } = await runBuild({ deadline: DEADLINE, ...options }, lines);
  const answer = await api('GET', `${path}?include=testResults`);
  const results = answer.data?.testResults ?? build.testResults ?? {};
  const suites = Object.entries(SUITES).map(([name, key]) => ({ name, passed: 0, failed: 0, ...results[key] }));
  for (const { name, passed, failed } of suites) lines.push(`${name}: ${passed} passed, ${failed} failed`);

  const failed = suites.reduce((sum, suite) => sum + suite.failed, 0);
  if (failed) {
    const cases = suites.flatMap(failedCases);
    const more = cases.length > MOST_FAILURES ? [`... and ${cases.length - MOST_FAILURES} more`] : [];
    throw new Failure([`${failed} test(s) failed`, ...cases.slice(0, MOST_FAILURES).map(describe), ...more].join('\n'));
  }
  if (build.buildStatus !== 'success') throw await failureOf({ api, path, build });
  // A suite that did not run must not look like one that passed.
  const silent = suites.filter((suite) => !suite.passed).map((suite) => suite.name);
  if (silent.length) throw new Failure(`Unity reported no passed test in ${silent.join(' and ')}: the tests may not have run`);
  return suites;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) await runInWorkflow(runTests, { title: 'Unity tests', target: readTarget('tests') });
