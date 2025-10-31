import React, { useEffect, useState, useRef } from "react";
import { ChatHub } from "./ChatHub";
import { ChatMessage } from "./Models/ChatMessage";
import {
  Input, Button, Typography, List, Pagination, Space
} from "antd";

const { Text } = Typography;

export type ChatComponentProps = { chatId: string; userId: string }

export const ChatComponent: React.FC<ChatComponentProps> = ({chatId, userId}) => {
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [chat] = useState(() => new ChatHub(chatId, userId));
  const [connected, setConnected] = useState(false);
  const [connecting, setConnecting] = useState(false);
  const [errors, setErrors] = useState<string[]>([]);
  const [page, setPage] = useState(1);
  const [pageSize] = useState(10);
  const [search, setSearch] = useState("");
  const [newMessage, setNewMessage] = useState("");
  const listRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    // connect handlers: history replaces the list, new messages append
    let mounted = true;
    (async () => {
      try {
        setConnecting(true);
        await chat.connect(
          history => {
            const sorted = [...history].sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime());
            if (mounted) setMessages(sorted);
          },
          msg => {
            if (mounted) setMessages(prev => {
              const next = [...prev, msg];
              next.sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime());
              return next;
            });
          }
        );
        if (mounted) {
          setConnected(true);
          setConnecting(false);
        }
      } catch (err: any) {
        console.error('Failed to start chat connection', err);
        if (mounted) {
          setConnecting(false);
          addError(err?.message || String(err));
        }
      }
    })();

    return () => {
      mounted = false;
      void chat.disconnect();
      setConnected(false);
      setConnecting(false);
    };
  }, [chat]);

  useEffect(() => {
    let mounted = true;
    if (!connected) return;
    (async () => {
      try {
        const history = await chat.load(chatId, page, pageSize, search);
        const sorted = [...history].sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime());
        if (mounted) setMessages(sorted);
      } catch (err: any) {
        console.error('Failed to load chat history', err);
        if (mounted) addError(err?.message || String(err));
      }
    })();

    return () => { mounted = false; };
  }, [chat, chatId, page, pageSize, search, connected]);

  // scroll to bottom whenever messages change (show newest at bottom)
  useEffect(() => {
    const el = listRef.current;
    if (el) {
      requestAnimationFrame(() => {
        el.scrollTop = el.scrollHeight;
      });
    }
  }, [messages]);

  const handleSend = async () => {
    if (!connected) {
      // shouldn't happen because button is disabled, but guard anyway
      console.warn('Send attempted while not connected');
      return;
    }
    if (newMessage.trim()) {
      try {
        await chat.send(chatId, newMessage);
        setNewMessage("");
      } catch (err) {
        console.error('Failed to send message', err);
        addError((err as any)?.message || String(err));
      }
    }
  };

  function addError(msg: string) {
    const ts = new Date().toLocaleTimeString();
    setErrors(prev => {
      const next = [`[${ts}] ${msg}`, ...prev];
      return next.slice(0, 20);
    });
  }

  return (
    <div style={{ maxWidth: 600, margin: "0 auto", padding: 20 }}>
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
        <Typography.Title level={3} style={{ margin: 0 }}>Chat</Typography.Title>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          <div style={{ width: 10, height: 10, borderRadius: 12, background: connected ? '#52c41a' : (connecting ? '#faad14' : '#ff4d4f') }} />
          <div style={{ fontSize: 13, color: '#595959' }}>{connected ? 'Connected' : (connecting ? 'Connecting...' : 'Disconnected')}</div>
        </div>
      </div>

      <Input.Search
        placeholder="Search messages..."
        value={search}
        onChange={e => {
          setPage(1);
          setSearch(e.target.value);
        }}
        style={{ marginBottom: 16 }}
      />

      <div ref={listRef} style={{ height: 300, overflowY: "auto", marginBottom: 16 }}>
        <List
          bordered
          dataSource={messages}
          renderItem={msg => (
            <List.Item>
              <Text strong>{msg.senderId}</Text>: {msg.text}
              <Text type="secondary" style={{ marginLeft: 8 }}>
                {new Date(msg.createdAt).toLocaleTimeString()}
              </Text>
            </List.Item>
          )}
        />
      </div>

      <Pagination
        current={page}
        pageSize={pageSize}
        onChange={p => setPage(p)}
        style={{ textAlign: "center", marginBottom: 16 }}
      />

      <Space.Compact style={{ width: "100%" }}>
        <Input
          value={newMessage}
          onChange={e => setNewMessage(e.target.value)}
          placeholder="Type your message..."
        />
        <Button type="primary" onClick={handleSend} disabled={!connected}>Send</Button>
      </Space.Compact>

      {/* Errors / footer */}
      <div style={{ marginTop: 12, borderTop: '1px dashed #f0f0f0', paddingTop: 12 }}>
        {errors.length > 0 ? (
          <div style={{ color: '#a8071a' }}>
            <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
              <strong>Errors:</strong>
              <div>
                <Button size="small" onClick={() => setErrors([])}>Clear errors</Button>
              </div>
            </div>
            <ul style={{ marginTop: 8, paddingLeft: 18 }}>
              {errors.map((e, i) => (
                <li key={i} style={{ fontSize: 12 }}>{e}</li>
              ))}
            </ul>
          </div>
        ) : (
          <div style={{ color: '#8c8c8c', fontSize: 12 }}>No recent errors.</div>
        )}
      </div>
    </div>
  );
};
