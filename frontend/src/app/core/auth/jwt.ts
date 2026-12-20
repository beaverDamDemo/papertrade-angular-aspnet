/** The signed-in user as read from the API's JWT. */
export interface AuthUser {
  id: number;
  name: string;
  email: string;
  role: string;
  /** Expiry as epoch milliseconds. */
  expiresAt: number;
}

/** .NET writes ClaimTypes as their full URIs; these are the keys inside the token payload. */
export const CLAIMS = {
  name: 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name',
  email: 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress',
  role: 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role',
  userId: 'UserId',
} as const;

/** Reads the payload without verifying the signature (the API does that). Null when malformed. */
export function decodeToken(token: string): AuthUser | null {
  try {
    const payload = token.split('.')[1];
    if (!payload) return null;
    const base64 = payload.replace(/-/g, '+').replace(/_/g, '/');
    const padded = base64 + '='.repeat((4 - (base64.length % 4)) % 4);
    const bytes = Uint8Array.from(atob(padded), (c) => c.charCodeAt(0));
    const claims = JSON.parse(new TextDecoder().decode(bytes)) as Record<string, unknown>;

    const exp = Number(claims['exp']);
    const name = claims[CLAIMS.name];
    if (!Number.isFinite(exp) || typeof name !== 'string') return null;
    const role = claims[CLAIMS.role];
    return {
      id: Number(claims[CLAIMS.userId]),
      name,
      email: String(claims[CLAIMS.email] ?? ''),
      // A user could in theory hold several roles; the API gives each user exactly one
      role: Array.isArray(role) ? String(role[0]) : String(role ?? 'User'),
      expiresAt: exp * 1000,
    };
  } catch {
    return null;
  }
}
