export class AuthService {
  static base = import.meta.env.VITE_AUTH_SERVER_URL || ''
  private static refreshPromise: Promise<string> | null = null
  private static token: string | null = localStorage.getItem('auth_token')

  static setToken(token: string | null) { this.token = token }

  static async register(username: string, password: string, roles?: string[]) {
    const res = await fetch(`${this.base}/api/auth/register`, {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ username, password, roles })
    })
    if (!res.ok) throw new Error(`Register failed: ${res.status}`)
  }

  static async login(username: string, password: string) {
    const res = await fetch(`${this.base}/api/auth/login`, {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ username, password })
    })
    if (!res.ok) throw new Error('Login failed')
    const data = await res.json()
    const token = data.token as string
    const refreshToken = data.refreshToken as string
    const refreshTokenExpiresAt = data.refreshTokenExpiresAt as string
    localStorage.setItem('auth_token', token)
    localStorage.setItem('refresh_token', refreshToken)
    localStorage.setItem('refresh_token_expires_at', refreshTokenExpiresAt)
    this.token = token
    return token
  }

  static async logout() {
    try { await this.revoke() } catch {}
    localStorage.removeItem('auth_token')
    localStorage.removeItem('refresh_token')
    localStorage.removeItem('refresh_token_expires_at')
    this.token = null
  }

  private static async revoke() {
    const refreshToken = localStorage.getItem('refresh_token')
    if (!refreshToken) return
    await fetch(`${this.base}/api/auth/revoke`, {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken })
    })
  }

  static async refreshToken() {
    if (this.refreshPromise) return this.refreshPromise
    this.refreshPromise = (async () => {
      try {
        const refreshToken = localStorage.getItem('refresh_token')
        if (!refreshToken) throw new Error('No refresh token')
        const res = await fetch(`${this.base}/api/auth/refresh`, {
          method: 'POST', headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ refreshToken })
        })
        if (!res.ok) throw new Error('Refresh failed')
        const data = await res.json()
        const newToken = data.token as string
        const newRefreshToken = data.refreshToken as string
        const refreshTokenExpiresAt = data.refreshTokenExpiresAt as string
        localStorage.setItem('auth_token', newToken)
        localStorage.setItem('refresh_token', newRefreshToken)
        localStorage.setItem('refresh_token_expires_at', refreshTokenExpiresAt)
        this.token = newToken
        return newToken
      } finally { this.refreshPromise = null }
    })()
    return this.refreshPromise
  }

  static async getValidToken(): Promise<string | null> {
    const token = localStorage.getItem('auth_token')
    if (!token) return null
    try {
      const payload = JSON.parse(atob(token.split('.')[1]))
      const exp = payload.exp * 1000
      const now = Date.now()
      if (exp - now < 5 * 60 * 1000) {
        return await this.refreshToken()
      }
      return token
    } catch {
      try { return await this.refreshToken() } catch { return token }
    }
  }
}

