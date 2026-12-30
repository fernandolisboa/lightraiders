// Unity Build Automation API, signed with the service account key itself.
// https://docs.unity.com/en-us/oas-build-automation-client/2.0.0
import { readFileSync } from 'node:fs';

const HOST = 'https://build-automation.services.api.unity.com';
export const ACCOUNTS_PAGE = 'https://cloud.unity.com (Administration > Service accounts)';

export const scopeOf = (env) => `/orgs/${env.UNITY_ORG_ID.trim()}/projects/${env.UNITY_PROJECT_ID.trim()}`;
// `name` is that of a <name>-target.json file: windows or tests.
export const readTarget = (name) => JSON.parse(readFileSync(new URL(`./${name}-target.json`, import.meta.url), 'utf8'));

export function refusalFix(action, answer) {
  if (answer.status === 401) {
    return `Unity rejected the key. Create a new key at ${ACCOUNTS_PAGE} and save both secrets again.`;
  }
  if (answer.status === 403) {
    return `The service account has no role that allows it to ${action}. Change its project roles at ${ACCOUNTS_PAGE}.`;
  }
  return 'Send this run to a Claude session.';
}

export function createApi({ keyId, secret, fetch = globalThis.fetch }) {
  const authorization = `Basic ${Buffer.from(`${keyId}:${secret}`).toString('base64')}`;

  // `asText` is for the endpoints that answer plain text, such as the build log.
  // `redirect: 'manual'` keeps the body of a redirect instead of following it.
  return async (method, path, body, { asText = false, redirect = 'follow' } = {}) => {
    let response;
    let text;
    try {
      response = await fetch(`${HOST}${path}`, {
        method,
        headers: { Authorization: authorization, ...(body && { 'Content-Type': 'application/json' }) },
        body: body && JSON.stringify(body),
        signal: AbortSignal.timeout(60_000),
        redirect,
      });
      text = await response.text();
    } catch (error) {
      return { ok: false, status: 0, data: null, message: error.cause?.message ?? error.message };
    }
    if (asText) {
      return { ok: response.ok, status: response.status, data: text, message: response.ok ? null : `${response.status} ${text.slice(0, 300)}` };
    }

    let data = null;
    try {
      data = JSON.parse(text);
    } catch {
      // Gateways answer some errors in plain text or HTML.
    }
    // A write may answer with no body; a read without one is not an answer.
    const ok = response.ok && (data !== null || (method !== 'GET' && text === ''));
    const reason = data?.detail ?? data?.error ?? data?.[0]?.error ?? text.slice(0, 300);
    return { ok, status: response.status, data, message: ok ? null : `${response.status} ${reason}` };
  };
}
