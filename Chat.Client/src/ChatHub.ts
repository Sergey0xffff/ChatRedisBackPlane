import { HubConnection, HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { ChatMessage } from "./Models/ChatMessage";
import { AuthService } from "./AuthService";

export interface IChatClient {
  ReceiveHistory: (messages: ChatMessage[]) => void;
  ReceiveMessage: (message: ChatMessage) => void;
}

export interface IChatServer {
  LoadMessages: (
    chatId: string,
    page?: number,
    pageSize?: number,
    search?: string
  ) => Promise<ChatMessage[]>;
  SendMessage: (chatId: string, user: string, text: string) => Promise<void>;
    ClearChat: (chatId: string) => Promise<void>;
}

/**
 * Chat - single class that manages a SignalR HubConnection and exposes a
 * small typed surface for the UI:
 *  - connect(onHistory, onMessage)
 *  - send(chatId, text)
 *  - load(chatId, page, pageSize, search)
 *  - disconnect()
 */
export class ChatHub {
    private connection: HubConnection;

    // static token holder (set after login)
    static token: string | null = null;

    constructor(chatId: string, private user: string) {
        const serverUrl = import.meta.env.VITE_CHAT_SERVER_URL || '';
        // Use /api/chat path directly since nginx routes /api/chat/* to chat-server:5002/chat/*
        const hubUrl = serverUrl ? `${serverUrl}/chat` : '/api/chat';
        console.log('[ChatHub] Connecting to:', `${hubUrl}?chatId=${chatId}`);
        console.log('[ChatHub] VITE_CHAT_SERVER_URL:', import.meta.env.VITE_CHAT_SERVER_URL);
        console.log('[ChatHub] Token available:', !!ChatHub.token);
        this.connection = new HubConnectionBuilder()
            .withUrl(`${hubUrl}?chatId=${chatId}`, {
                accessTokenFactory: async () => {
                    // Use getValidToken to ensure token is fresh
                    const token = await AuthService.getValidToken();
                    if (token) {
                        ChatHub.token = token; // Update static token
                        return token;
                    }
                    return ChatHub.token ?? '';
                },
                withCredentials: true,
            })
            .configureLogging(LogLevel.Information)
            .build();
    }

    /**
     * Strongly-typed registration for client events.
     * Example: hub.on("ReceiveHistory", handler)
     */
    on<T extends keyof IChatClient>(method: T, handler: IChatClient[T]) {
        this.connection.on(method as string, handler as any);
    }

    /**
     * Remove handler; if handler omitted, removes all handlers for the method.
     */
    off<T extends keyof IChatClient>(method: T, handler?: IChatClient[T]) {
        if (handler) this.connection.off(method as string, handler as any);
        else this.connection.off(method as string);
    }

    /**
     * Strongly-typed invoke for server methods.
     * Usage: await hub.invoke("LoadMessages", chatId, page, pageSize, search)
     */
    async invoke<T extends keyof IChatServer>(method: T, ...args: Parameters<IChatServer[T]>) : Promise<Awaited<ReturnType<IChatServer[T]>>> {
        const ensureStarted = async () => {
            if (this.connection.state === 'Disconnected') {
                await this.connection.start();
            } else if (this.connection.state === 'Connecting') {
                // wait a short while for connection to become Connected
                await new Promise<void>((resolve, reject) => {
                    const timeout = setTimeout(() => reject(new Error('Timeout waiting for connection')), 10000);
                    const poll = setInterval(() => {
                        if (this.connection.state === 'Connected') {
                            clearInterval(poll);
                            clearTimeout(timeout);
                            resolve();
                        }
                    }, 100);
                });
            }
        };

        await ensureStarted();
        // await the underlying SignalR invoke and return the result
        return await this.connection.invoke(method as string, ...args) as Awaited<ReturnType<IChatServer[T]>>;
    }

    /**
     * Backwards-compatible connect signature used by UI components.
     * Internally delegates to typed `on` then starts the connection.
     */
    async connect(
        onHistory: (messages: ChatMessage[]) => void,
        onMessage: (message: ChatMessage) => void
    ) {
        // register with typed `on` so names are checked at compile time
        this.on("ReceiveHistory", onHistory);
        this.on("ReceiveMessage", onMessage);

        if (this.connection.state === "Disconnected") {
            await this.connection.start();
            console.log("✅ Chat connected");
        }
    }

    /** Convenience wrapper for SendMessage */
    async send(chatId: string, text: string): Promise<void> {
        return this.invoke("SendMessage", chatId, this.user, text) as Promise<void>;
    }

    /** Convenience wrapper for LoadMessages */
    async load(chatId: string, page = 1, pageSize = 20, search?: string): Promise<ChatMessage[]> {
        return this.invoke("LoadMessages", chatId, page, pageSize, search) as Promise<ChatMessage[]>;
    }

    async disconnect() {
        if (this.connection.state === "Connected") {
            await this.connection.stop();
            console.log("⛔ Chat disconnected");
        }
    }
}

// initialize token from localStorage if available
try {
    const t = localStorage.getItem('auth_token');
    if (t) ChatHub.token = t;
} catch {}