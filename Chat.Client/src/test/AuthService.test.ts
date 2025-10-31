import { describe, it, expect, beforeEach, vi } from 'vitest';
import { AuthService } from '../AuthService';

describe('AuthService', () => {
  beforeEach(() => {
    // Clear localStorage before each test
    localStorage.clear();
    // Clear all mocks
    vi.clearAllMocks();
  });

  describe('login', () => {
    it('should successfully login and store tokens', async () => {
      const mockResponse = {
        token: 'mock-access-token',
        refreshToken: 'mock-refresh-token',
        refreshTokenExpiresAt: '2025-10-22T00:00:00Z',
      };

      // Mock successful fetch
      globalThis.fetch = vi.fn().mockResolvedValueOnce({
        ok: true,
        json: async () => mockResponse,
      } as Response);

      const result = await AuthService.login('testuser', 'password123');

      // Verify fetch was called correctly
      expect(globalThis.fetch).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/login'),
        expect.objectContaining({
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ username: 'testuser', password: 'password123' }),
        })
      );

      // Verify tokens are stored
      expect(localStorage.getItem('auth_token')).toBe('mock-access-token');
      expect(localStorage.getItem('refresh_token')).toBe('mock-refresh-token');
      expect(localStorage.getItem('refresh_token_expires_at')).toBe('2025-10-22T00:00:00Z');

      // Verify return value
      expect(result).toBe('mock-access-token');
    });

    it('should throw error on failed login', async () => {
      // Mock failed fetch
      globalThis.fetch = vi.fn().mockResolvedValueOnce({
        ok: false,
        status: 401,
        json: async () => ({ message: 'Invalid credentials' }),
      } as Response);

      await expect(AuthService.login('testuser', 'wrongpassword')).rejects.toThrow('Login failed');
    });

    it('should handle network errors', async () => {
      // Mock network error
      globalThis.fetch = vi.fn().mockRejectedValueOnce(new Error('Network error'));

      await expect(AuthService.login('testuser', 'password123')).rejects.toThrow('Network error');
    });
  });

  describe('register', () => {
    it('should successfully register a new user', async () => {
      // Mock successful fetch
      globalThis.fetch = vi.fn().mockResolvedValueOnce({
        ok: true,
        json: async () => ({ message: 'User registered' }),
      } as Response);

      await expect(
        AuthService.register('newuser', 'password123', ['User'])
      ).resolves.not.toThrow();

      expect(globalThis.fetch).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/register'),
        expect.objectContaining({
          method: 'POST',
          body: JSON.stringify({
            username: 'newuser',
            password: 'password123',
            roles: ['User'],
          }),
        })
      );
    });

    it('should throw error if username already exists', async () => {
      globalThis.fetch = vi.fn().mockResolvedValueOnce({
        ok: false,
        status: 409,
        text: async () => 'User already exists',
      } as Response);

      await expect(AuthService.register('existinguser', 'password123', [])).rejects.toThrow(
        'Register failed'
      );
    });
  });

  describe('refreshToken', () => {
    it('should successfully refresh tokens', async () => {
      // Setup existing refresh token
      localStorage.setItem('refresh_token', 'old-refresh-token');

      const mockResponse = {
        token: 'new-access-token',
        refreshToken: 'new-refresh-token',
        refreshTokenExpiresAt: '2025-10-23T00:00:00Z',
      };

      globalThis.fetch = vi.fn().mockResolvedValueOnce({
        ok: true,
        json: async () => mockResponse,
      } as Response);

      const result = await AuthService.refreshToken();

      // Verify fetch was called correctly
      expect(globalThis.fetch).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/refresh'),
        expect.objectContaining({
          method: 'POST',
          body: JSON.stringify({ refreshToken: 'old-refresh-token' }),
        })
      );

      // Verify new tokens are stored
      expect(localStorage.getItem('auth_token')).toBe('new-access-token');
      expect(localStorage.getItem('refresh_token')).toBe('new-refresh-token');
      expect(localStorage.getItem('refresh_token_expires_at')).toBe('2025-10-23T00:00:00Z');

      // Verify return value
      expect(result).toBe('new-access-token');
    });

    it('should logout and throw error if refresh token is invalid', async () => {
      localStorage.setItem('refresh_token', 'invalid-refresh-token');

      globalThis.fetch = vi.fn().mockResolvedValueOnce({
        ok: false,
        status: 401,
      } as Response);

      await expect(AuthService.refreshToken()).rejects.toThrow('Refresh token expired');

      // Verify tokens are cleared
      expect(localStorage.getItem('auth_token')).toBeNull();
      expect(localStorage.getItem('refresh_token')).toBeNull();
    });

    it('should throw error if no refresh token available', async () => {
      // No refresh token in localStorage
      await expect(AuthService.refreshToken()).rejects.toThrow('No refresh token');
    });

    it('should prevent concurrent refresh requests', async () => {
      // Clear any existing promise first
      (AuthService as any).refreshPromise = null;
      
      localStorage.setItem('refresh_token', 'test-refresh-token');

      const mockResponse = {
        token: 'new-access-token',
        refreshToken: 'new-refresh-token',
        refreshTokenExpiresAt: '2025-10-23T00:00:00Z',
      };

      // Create a delayed fetch mock to simulate slow network
      globalThis.fetch = vi.fn().mockImplementation(
        () =>
          new Promise((resolve) =>
            setTimeout(
              () =>
                resolve({
                  ok: true,
                  json: async () => mockResponse,
                } as Response),
              100
            )
          )
      );

      // Trigger multiple refresh requests simultaneously
      const promise1 = AuthService.refreshToken();
      const promise2 = AuthService.refreshToken();
      const promise3 = AuthService.refreshToken();

      const [result1, result2, result3] = await Promise.all([promise1, promise2, promise3]);

      // All should return the same result
      expect(result1).toBe('new-access-token');
      expect(result2).toBe('new-access-token');
      expect(result3).toBe('new-access-token');

      // Fetch should only be called once
      expect(globalThis.fetch).toHaveBeenCalledTimes(1);
    });
  });

  describe('getValidToken', () => {
    it('should return existing token if not expired', async () => {
      // Create a token that expires in 1 hour
      const futureTimestamp = Math.floor(Date.now() / 1000) + 3600; // 1 hour from now
      const mockToken = `header.${btoa(JSON.stringify({ exp: futureTimestamp }))}.signature`;

      localStorage.setItem('auth_token', mockToken);

      const result = await AuthService.getValidToken();

      expect(result).toBe(mockToken);
      // Should not trigger refresh
      expect(globalThis.fetch).not.toHaveBeenCalled();
    });

    it('should refresh token if expiring soon (less than 5 minutes)', async () => {
      // Clear any existing promise first
      (AuthService as any).refreshPromise = null;
      
      // Create a token that expires in 3 minutes
      const soonTimestamp = Math.floor(Date.now() / 1000) + 180; // 3 minutes from now
      const mockToken = `header.${btoa(JSON.stringify({ exp: soonTimestamp }))}.signature`;

      localStorage.setItem('auth_token', mockToken);
      localStorage.setItem('refresh_token', 'test-refresh-token');

      const mockResponse = {
        token: 'refreshed-access-token',
        refreshToken: 'refreshed-refresh-token',
        refreshTokenExpiresAt: '2025-10-23T00:00:00Z',
      };

      globalThis.fetch = vi.fn().mockResolvedValueOnce({
        ok: true,
        json: async () => mockResponse,
      } as Response);

      const result = await AuthService.getValidToken();

      expect(result).toBe('refreshed-access-token');
      expect(globalThis.fetch).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/refresh'),
        expect.any(Object)
      );
    });

    it('should return null if no token exists', async () => {
      const result = await AuthService.getValidToken();
      expect(result).toBeNull();
    });
  });

  describe('logout', () => {
    it('should revoke refresh token and clear all tokens', async () => {
      localStorage.setItem('auth_token', 'test-access-token');
      localStorage.setItem('refresh_token', 'test-refresh-token');
      localStorage.setItem('refresh_token_expires_at', '2025-10-23T00:00:00Z');

      // Mock revoke endpoint
      globalThis.fetch = vi.fn().mockResolvedValueOnce({
        ok: true,
      } as Response);

      AuthService.logout();

      // Wait a bit for async revoke to complete
      await new Promise((resolve) => setTimeout(resolve, 50));

      // Verify revoke was called
      expect(globalThis.fetch).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/revoke'),
        expect.objectContaining({
          method: 'POST',
          body: JSON.stringify({ refreshToken: 'test-refresh-token' }),
        })
      );

      // Verify all tokens are cleared
      expect(localStorage.getItem('auth_token')).toBeNull();
      expect(localStorage.getItem('refresh_token')).toBeNull();
      expect(localStorage.getItem('refresh_token_expires_at')).toBeNull();
    });

    it('should clear tokens even if revoke fails', async () => {
      localStorage.setItem('auth_token', 'test-access-token');
      localStorage.setItem('refresh_token', 'test-refresh-token');

      // Mock failed revoke
      globalThis.fetch = vi.fn().mockRejectedValueOnce(new Error('Network error'));

      AuthService.logout();

      // Tokens should still be cleared
      expect(localStorage.getItem('auth_token')).toBeNull();
      expect(localStorage.getItem('refresh_token')).toBeNull();
    });
  });

  describe('getToken', () => {
    it('should return stored token', () => {
      localStorage.setItem('auth_token', 'test-token');
      expect(AuthService.getToken()).toBe('test-token');
    });

    it('should return null if no token exists', () => {
      expect(AuthService.getToken()).toBeNull();
    });
  });
});
