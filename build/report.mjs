// What a workflow run may print: no secret, and no service text that GitHub would read as a command.
import { appendFileSync } from 'node:fs';

export const SECRETS = ['UNITY_SERVICE_ACCOUNT_ID', 'UNITY_SERVICE_ACCOUNT_SECRET'];

// The same trim the check and the API client see: a value pasted on a phone often ends in a space.
export function trimmed(env) {
  return { ...env, ...Object.fromEntries(SECRETS.map((name) => [name, env[name]?.trim()])) };
}

export function redact(text, env) {
  let clean = String(text);
  for (const name of SECRETS) {
    if (env[name]) clean = clean.replaceAll(env[name], '***');
  }
  return clean
    // A signed link opens its file without a key; the signature is in the query.
    .replace(/(https?:\/\/[^\s"'<>?#]+)[?#][^\s"'<>]*/g, '$1?***')
    .replace(/(\w+:\/\/)[^\s/@]+@/g, '$1***@')
    .replace(/\b(gh[a-z]_|github_pat_)\w+/g, '***')
    .replace(/[\w.+-]+@(?!github\.com)[\w-]+\.[\w.-]+/g, '<email>');
}

// Service text must not start a line of its own (workflow commands) or close the summary's code block.
export const oneLine = (text) => String(text).replace(/[\x00-\x1f\x7f]+/g, ' ').replaceAll('`', "'");

// Workflow commands take one line; these escapes keep the line breaks.
const escaped = (text) => text.replaceAll('%', '%25').replaceAll('\r', '%0D').replaceAll('\n', '%0A');

// Writes the report as a workflow annotation, readable through the API, and in the run summary.
export function publish({ level = 'notice', title, heading, report }, env) {
  const clean = redact(report, env);
  console.log(`::${level} title=${title}::${escaped(clean)}`);
  if (env.GITHUB_STEP_SUMMARY) {
    appendFileSync(env.GITHUB_STEP_SUMMARY, `## ${heading}\n\n\`\`\`\n${clean}\n\`\`\`\n`);
  }
}
