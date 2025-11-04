import { defineStore } from 'pinia'

export const useAppStore = defineStore('app', {
  state: () => ({
    token: (typeof localStorage !== 'undefined' ? localStorage.getItem('auth_token') : null) as string | null,
    username: (typeof localStorage !== 'undefined' ? localStorage.getItem('username') : '') as string,
    darkTheme: false as boolean,
  }),
  actions: {
    setToken(token: string | null) {
      this.token = token
      try {
        if (token) localStorage.setItem('auth_token', token)
        else localStorage.removeItem('auth_token')
      } catch {}
    },
    setUsername(username: string) {
      this.username = username
      try { localStorage.setItem('username', username) } catch {}
    },
    clearAuth() {
      this.token = null
      this.username = ''
      try {
        localStorage.removeItem('auth_token')
      } catch {}
    },
    loadTheme() {
      try { this.darkTheme = localStorage.getItem('darkTheme') === '1' } catch { this.darkTheme = false }
    },
    setDarkTheme(val: boolean) {
      this.darkTheme = val
      try { localStorage.setItem('darkTheme', val ? '1' : '0') } catch {}
    }
  },
  getters: {
    isAuthenticated: (state) => Boolean(state.token && state.username)
  }
})

