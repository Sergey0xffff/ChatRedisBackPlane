/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_AUTH_SERVER_URL?: string
  readonly VITE_CHAT_SERVER_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}

// Vue SFC type support for .vue files
declare module '*.vue' {
  import type { DefineComponent } from 'vue'
  const component: DefineComponent<{}, {}, any>
  export default component
}
