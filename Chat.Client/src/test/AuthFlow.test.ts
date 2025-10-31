import { describe, it, expect, beforeEach, vi } from 'vitest';
import { AuthService } from '../AuthService';

describe('Authentication Flow Integration Tests', () => {
  beforeEach(() => {
    localStorage.clear();
    vi.clearAllMocks();
  });

  it('should complete full login and refresh flow', async () => {
    // Step 1: Login
    const loginResponse = {
      token: 'initial-access-token',
      refreshToken: 'initial-refresh-token',
      refreshTokenExpiresAt: '2025-10-22T00:00:00Z',
    };

    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: true,
      json: async () => loginResponse,
    } as Response);

    const accessToken = await AuthService.login('testuser', 'password123');

    expect(accessToken).toBe('initial-access-token');
    expect(localStorage.getItem('auth_token')).toBe('initial-access-token');
    expect(localStorage.getItem('refresh_token')).toBe('initial-refresh-token');

    // Step 2: Use the token for some time...
    // Simulate token expiring soon
    const expiringToken = `header.${btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 100 }))}.signature`;
    localStorage.setItem('auth_token', expiringToken);

    // Step 3: Token refresh automatically triggered
    const refreshResponse = {
      token: 'refreshed-access-token',
      refreshToken: 'refreshed-refresh-token',
      refreshTokenExpiresAt: '2025-10-23T00:00:00Z',
    };

    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: true,
      json: async () => refreshResponse,
    } as Response);

    const validToken = await AuthService.getValidToken();

    expect(validToken).toBe('refreshed-access-token');
    expect(localStorage.getItem('auth_token')).toBe('refreshed-access-token');
    expect(localStorage.getItem('refresh_token')).toBe('refreshed-refresh-token');

    // Step 4: Logout
    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: true,
    } as Response);

    AuthService.logout();

    expect(localStorage.getItem('auth_token')).toBeNull();
    expect(localStorage.getItem('refresh_token')).toBeNull();
  });

  it('should handle register -> auto-login flow', async () => {
    // Step 1: Register
    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: true,
      json: async () => ({ message: 'User registered' }),
    } as Response);

    await AuthService.register('newuser', 'password123', ['User']);

    // Step 2: Login after registration
    const loginResponse = {
      token: 'new-user-access-token',
      refreshToken: 'new-user-refresh-token',
      refreshTokenExpiresAt: '2025-10-22T00:00:00Z',
    };

    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: true,
      json: async () => loginResponse,
    } as Response);

    const token = await AuthService.login('newuser', 'password123');

    expect(token).toBe('new-user-access-token');
    expect(localStorage.getItem('refresh_token')).toBe('new-user-refresh-token');
  });

  it('should handle expired refresh token gracefully', async () => {
    // Setup expired refresh token scenario
    localStorage.setItem('auth_token', 'old-access-token');
    localStorage.setItem('refresh_token', 'expired-refresh-token');

    // Mock server rejecting expired refresh token
    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: false,
      status: 401,
    } as Response);

    // Attempt to refresh
    await expect(AuthService.refreshToken()).rejects.toThrow('Refresh token expired');

    // Verify user is logged out
    expect(localStorage.getItem('auth_token')).toBeNull();
    expect(localStorage.getItem('refresh_token')).toBeNull();
  });

  it('should handle concurrent API calls with token refresh', async () => {
    // Setup token that will expire soon
    const expiringToken = `header.${btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 100 }))}.signature`;
    localStorage.setItem('auth_token', expiringToken);
    localStorage.setItem('refresh_token', 'test-refresh-token');

    const refreshResponse = {
      token: 'new-access-token',
      refreshToken: 'new-refresh-token',
      refreshTokenExpiresAt: '2025-10-23T00:00:00Z',
    };

    // Mock slow network to ensure concurrent calls
    globalThis.fetch = vi.fn().mockImplementation(
      () =>
        new Promise((resolve) =>
          setTimeout(
            () =>
              resolve({
                ok: true,
                json: async () => refreshResponse,
              } as Response),
            100
          )
        )
    );

    // Simulate multiple API calls happening at the same time
    const call1 = AuthService.getValidToken();
    const call2 = AuthService.getValidToken();
    const call3 = AuthService.getValidToken();

    const [token1, token2, token3] = await Promise.all([call1, call2, call3]);

    // All should get the same refreshed token
    expect(token1).toBe('new-access-token');
    expect(token2).toBe('new-access-token');
    expect(token3).toBe('new-access-token');

    // But fetch should only be called once (no race condition)
    expect(globalThis.fetch).toHaveBeenCalledTimes(1);
  });

  it('should maintain session across page reloads', async () => {
    // Step 1: User logs in
    const loginResponse = {
      token: 'persistent-access-token',
      refreshToken: 'persistent-refresh-token',
      refreshTokenExpiresAt: '2025-10-22T00:00:00Z',
    };

    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: true,
      json: async () => loginResponse,
    } as Response);

    await AuthService.login('testuser', 'password123');

    // Step 2: Simulate page reload (tokens should persist in localStorage)
    const storedToken = localStorage.getItem('auth_token');
    const storedRefreshToken = localStorage.getItem('refresh_token');

    expect(storedToken).toBe('persistent-access-token');
    expect(storedRefreshToken).toBe('persistent-refresh-token');

    // Step 3: After reload, get valid token should work
    const validToken = await AuthService.getValidToken();
    expect(validToken).toBe('persistent-access-token');
  });

  it('should handle revoke and prevent token reuse', async () => {
    // Setup authenticated state
    localStorage.setItem('auth_token', 'test-access-token');
    localStorage.setItem('refresh_token', 'test-refresh-token');

    // Mock successful revoke
    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: true,
    } as Response);

    // Logout (revoke token)
    AuthService.logout();

    await new Promise((resolve) => setTimeout(resolve, 50));

    // Verify revoke was called
    expect(globalThis.fetch).toHaveBeenCalledWith(
      expect.stringContaining('/api/auth/revoke'),
      expect.objectContaining({
        method: 'POST',
        body: JSON.stringify({ refreshToken: 'test-refresh-token' }),
      })
    );

    // Try to use refresh token after revoke (should fail)
    localStorage.setItem('refresh_token', 'test-refresh-token'); // Simulate old token

    globalThis.fetch = vi.fn().mockResolvedValueOnce({
      ok: false,
      status: 401, // Server rejects revoked token
    } as Response);

    await expect(AuthService.refreshToken()).rejects.toThrow('Refresh token expired');
  });
});
