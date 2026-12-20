import { decodeToken } from './jwt';
import { makeTestToken } from './testing';

describe('decodeToken', () => {
  it('reads name, email, role, id and expiry from the .NET claim URIs', () => {
    const user = decodeToken(makeTestToken({ name: 'Zoë', email: 'z@example.com', role: 'Admin', id: 7, expiresInSeconds: 60 }));

    expect(user).toMatchObject({ id: 7, name: 'Zoë', email: 'z@example.com', role: 'Admin' });
    expect(user!.expiresAt).toBeGreaterThan(Date.now());
    expect(user!.expiresAt).toBeLessThanOrEqual(Date.now() + 61_000);
  });

  it('returns null for malformed tokens', () => {
    expect(decodeToken('not-a-token')).toBeNull();
    expect(decodeToken('a.b.c')).toBeNull();
    expect(decodeToken('')).toBeNull();
  });
});
