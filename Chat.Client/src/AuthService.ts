export class AuthService {
    static base = import.meta.env.VITE_AUTH_SERVER_URL || '';
    private static refreshPromise: Promise<string> | null = null;

    static async login(username: string, password: string) {
        const res = await fetch(`${this.base}/api/auth/login`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ username, password })
        });
        if (!res.ok) throw new Error('Login failed');
        const data = await res.json();
        const token = data.token;
        const refreshToken = data.refreshToken;
        const refreshTokenExpiresAt = data.refreshTokenExpiresAt;
        
        // store tokens
        localStorage.setItem('auth_token', token);
        localStorage.setItem('refresh_token', refreshToken);
        localStorage.setItem('refresh_token_expires_at', refreshTokenExpiresAt);
        
        // also set ChatHub.token if ChatHub is loaded
        try { const ch = (await import('./ChatHub')).ChatHub; ch.token = token; } catch { }
        return token;
    }

    static async register(username: string, password: string, roles?: string[]) {
        const res = await fetch(`${this.base}/api/auth/register`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ username, password, roles })
        });
        if (!res.ok) {
            const txt = await res.text();
            throw new Error(`Register failed: ${res.status} ${txt}`);
        }
        return res;
    }

    static async refreshToken() {
        // Prevent multiple simultaneous refresh requests
        if (this.refreshPromise) {
            return this.refreshPromise;
        }

        this.refreshPromise = (async () => {
            try {
                const refreshToken = localStorage.getItem('refresh_token');
                if (!refreshToken) throw new Error('No refresh token');

                const res = await fetch(`${this.base}/api/auth/refresh`, {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ refreshToken })
                });

                if (!res.ok) {
                    // Refresh token expired or invalid - logout
                    this.logout();
                    throw new Error('Refresh token expired');
                }

                const data = await res.json();
                const newToken = data.token;
                const newRefreshToken = data.refreshToken;
                const refreshTokenExpiresAt = data.refreshTokenExpiresAt;

                // Update stored tokens
                localStorage.setItem('auth_token', newToken);
                localStorage.setItem('refresh_token', newRefreshToken);
                localStorage.setItem('refresh_token_expires_at', refreshTokenExpiresAt);

                // Update ChatHub token
                try { const ch = (await import('./ChatHub')).ChatHub; ch.token = newToken; } catch { }

                return newToken;
            } finally {
                this.refreshPromise = null;
            }
        })();

        return this.refreshPromise;
    }

    static async getValidToken(): Promise<string | null> {
        const token = localStorage.getItem('auth_token');
        if (!token) return null;

        // Check if token is expired (simple check - you might want to decode JWT)
        try {
            const payload = JSON.parse(atob(token.split('.')[1]));
            const exp = payload.exp * 1000; // Convert to milliseconds
            const now = Date.now();
            
            // If token expires in less than 5 minutes, refresh it
            if (exp - now < 5 * 60 * 1000) {
                console.log('[AuthService] Token expiring soon, refreshing...');
                return await this.refreshToken();
            }
            
            return token;
        } catch {
            // If we can't decode token, try to refresh
            try {
                return await this.refreshToken();
            } catch {
                return token; // Return original token as fallback
            }
        }
    }

    static getToken() {
        return localStorage.getItem('auth_token');
    }

    static async revokeRefreshToken() {
        const refreshToken = localStorage.getItem('refresh_token');
        if (!refreshToken) return;

        try {
            await fetch(`${this.base}/api/auth/revoke`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ refreshToken })
            });
        } catch (err) {
            console.error('Failed to revoke refresh token:', err);
        }
    }

    static logout() {
        // Revoke refresh token on server
        this.revokeRefreshToken().catch(() => {});
        
        // Clear local storage
        localStorage.removeItem('auth_token');
        localStorage.removeItem('refresh_token');
        localStorage.removeItem('refresh_token_expires_at');
        
        try { const ch = (globalThis as any).ChatHub; if (ch) ch.token = null; } catch {}
    }
}
