import React, { useState, useEffect } from "react";
import ReactDOM from "react-dom/client";
import { ChatComponent } from "./ChatComponent";
import Login from "./Login";
import { AuthService } from "./AuthService";
import { Button, Layout, Switch, ConfigProvider, theme as antdTheme } from "antd";

const { Content, Header } = Layout;

// Debug: Log environment variables at app startup
console.log('[App Init] Environment Variables:', {
  VITE_AUTH_SERVER_URL: import.meta.env.VITE_AUTH_SERVER_URL,
  VITE_CHAT_SERVER_URL: import.meta.env.VITE_CHAT_SERVER_URL,
  MODE: import.meta.env.MODE,
  DEV: import.meta.env.DEV,
});

const App: React.FC = () => {
  const [userId, setUserId] = useState<string>(() => {
    try {
      return localStorage.getItem("userId") || "";
    } catch (e) {
      // localStorage might be unavailable in some test environments
      return "";
    }
  });

  useEffect(() => {
    if (!userId) {
      console.log("User name not set yet");
    }
  }, [userId]);

  const [dark, setDark] = useState<boolean>(() => {
    try {
      return localStorage.getItem("darkTheme") === "1";
    } catch (e) {
      return false;
    }
  });

  useEffect(() => {
    try {
      localStorage.setItem("darkTheme", dark ? "1" : "0");
    } catch (e) {
      // ignore
    }
  }, [dark]);

  return (
    <ConfigProvider theme={{ algorithm: dark ? antdTheme.darkAlgorithm : antdTheme.defaultAlgorithm }}>
      <Layout style={{ minHeight: "100vh" }}>
      <Header style={{ background: "#fff", padding: "0 24px", display: "flex", alignItems: "center", justifyContent: "space-between" }}>
        <div style={{ fontSize: 18, fontWeight: 600 }}>Chat</div>
        <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
          {/* Theme switch */}
          <div style={{ display: "flex", alignItems: "center", gap: 8 }} title={dark ? "Dark theme" : "Light theme"}>
            <span style={{ fontSize: 12, color: "rgba(0,0,0,0.45)" }}>{dark ? "Dark" : "Light"}</span>
            <Switch checked={dark} onChange={(val) => setDark(!!val)} />
          </div>

          {userId && <div style={{ color: "#1890ff" }}>User: {userId}</div>}

          {userId && (
            <Button
              danger
              onClick={() => {
                // Use AuthService.logout to properly clear all tokens
                AuthService.logout();
                try {
                  localStorage.removeItem("userId");
                } catch (e) {
                  // ignore
                }
                setUserId("");
              }}
            >
              Sign out
            </Button>
          )}
        </div>
      </Header>

      <Content style={{ padding: "24px", display: "flex", justifyContent: "center" }}>
        {userId ? (
          <div style={{ width: 800 }}>
            <ChatComponent chatId="global" userId={userId} />
          </div>
        ) : (
          <div style={{ width: 420 }}>
            <Login initial={""} onAuthenticated={(id) => setUserId(id)} />
          </div>
        )}
      </Content>
      </Layout>
    </ConfigProvider>
  );
};

ReactDOM.createRoot(document.getElementById("root")!).render(<App />);