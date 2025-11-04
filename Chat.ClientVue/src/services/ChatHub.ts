import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { AuthService } from './AuthService'
import type { ChatMessage } from '../types/ChatMessage'

export interface IChatClient {
  ReceiveHistory: (messages: ChatMessage[]) => void
  ReceiveMessage: (message: ChatMessage) => void
}

export interface IChatServer {
  LoadMessages: (chatId: string, page?: number, pageSize?: number, search?: string) => Promise<ChatMessage[]>
  SendMessage: (chatId: string, user: string, text: string) => Promise<void>
  ClearChat: (chatId: string) => Promise<void>
}

export class ChatHub {
  private connection: HubConnection

  constructor(private chatId: string, private user: string) {
    const serverUrl = import.meta.env.VITE_CHAT_SERVER_URL || ''
    const hubUrl = serverUrl ? `${serverUrl}/chat` : '/api/chat'
    this.connection = new HubConnectionBuilder()
      .withUrl(`${hubUrl}?chatId=${chatId}`, {
        accessTokenFactory: async () => (await AuthService.getValidToken()) ?? ''
      })
      .configureLogging(LogLevel.Information)
      .build()
  }

  on<T extends keyof IChatClient>(method: T, handler: IChatClient[T]) {
    this.connection.on(method as string, handler as any)
  }

  off<T extends keyof IChatClient>(method: T, handler?: IChatClient[T]) {
    if (handler) this.connection.off(method as string, handler as any)
    else this.connection.off(method as string)
  }

  async invoke<T extends keyof IChatServer>(method: T, ...args: Parameters<IChatServer[T]>): Promise<Awaited<ReturnType<IChatServer[T]>>> {
    const ensureStarted = async () => {
      if (this.connection.state === 'Disconnected') {
        await this.connection.start()
      } else if (this.connection.state === 'Connecting') {
        await new Promise<void>((resolve, reject) => {
          const timeout = setTimeout(() => reject(new Error('Timeout waiting for connection')), 10000)
          const poll = setInterval(() => {
            if (this.connection.state === 'Connected') {
              clearInterval(poll); clearTimeout(timeout); resolve()
            }
          }, 100)
        })
      }
    }
    await ensureStarted()
    return await this.connection.invoke(method as string, ...args) as Awaited<ReturnType<IChatServer[T]>>
  }

  async connect(onHistory: (messages: ChatMessage[]) => void, onMessage: (message: ChatMessage) => void) {
    this.on('ReceiveHistory', onHistory)
    this.on('ReceiveMessage', onMessage)
    if (this.connection.state === 'Disconnected') {
      await this.connection.start()
    }
  }

  async send(chatId: string, text: string) { return this.invoke('SendMessage', chatId, this.user, text) }
  async load(chatId: string, page = 1, pageSize = 20, search?: string) { return this.invoke('LoadMessages', chatId, page, pageSize, search) }
  async disconnect() { if (this.connection.state === 'Connected') await this.connection.stop() }
}

