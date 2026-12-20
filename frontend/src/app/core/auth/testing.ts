import { CLAIMS } from './jwt';

/** Builds an unsigned test JWT with the same claim layout as the API's tokens. Tests only. */
export function makeTestToken(
  options: { name?: string; email?: string; role?: string; id?: number; expiresInSeconds?: number } = {},
): string {
  const encode = (value: object) =>
    btoa(String.fromCharCode(...new TextEncoder().encode(JSON.stringify(value))))
      .replace(/\+/g, '-')
      .replace(/\//g, '_')
      .replace(/=+$/, '');
  const now = Math.floor(Date.now() / 1000);
  const payload = {
    [CLAIMS.name]: options.name ?? 'tester',
    [CLAIMS.email]: options.email ?? 'tester@example.com',
    [CLAIMS.role]: options.role ?? 'User',
    [CLAIMS.userId]: String(options.id ?? 1),
    exp: now + (options.expiresInSeconds ?? 3600),
  };
  return `${encode({ alg: 'HS256', typ: 'JWT' })}.${encode(payload)}.signature`;
}
