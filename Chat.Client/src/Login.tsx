import React, { useState } from 'react';
import { Button, Input, Form, message, Card, Typography } from 'antd';
import { AuthService } from './AuthService';
import { ChatHub } from './ChatHub';

const { Title } = Typography;

export type LoginProps = {
  initial?: string;
  onLoggedIn?: (token: string) => void;
  onAuthenticated?: (userId: string) => void;
};

const Login: React.FC<LoginProps> = ({ initial = '', onLoggedIn, onAuthenticated }) => {
  const [loading, setLoading] = useState(false);

  const onFinishLogin = async (values: any) => {
    setLoading(true);
    try {
      const token = await AuthService.login(values.username, values.password);
      // Get valid token (will be the same as just logged in, but ensures consistency)
      const validToken = await AuthService.getValidToken();
      ChatHub.token = validToken;
      message.success('Logged in');
      onLoggedIn?.(validToken || token);
      // persist userId so App can pick it up and navigate to chat
      try { localStorage.setItem('userId', values.username); } catch {}
      // notify parent that user is authenticated (set userId -> navigate to chat)
      onAuthenticated?.(values.username);
    } catch (err: any) {
      console.error(err);
      message.error(err.message || 'Login failed');
    } finally {
      setLoading(false);
    }
  };

  const onFinishRegister = async (values: any) => {
    setLoading(true);
    try {
      const rolesInput = (values.roles || '').toString();
      const roles = rolesInput
        .split(',')
        .map((r: string) => r.trim())
        .filter((r: string) => r.length > 0);

      await AuthService.register(values.username, values.password, roles);
      message.success('Registered — logging in...');

      // auto-login after register
      const token = await AuthService.login(values.username, values.password);
      // Get valid token (will be the same as just logged in, but ensures consistency)
      const validToken = await AuthService.getValidToken();
      ChatHub.token = validToken;
      onLoggedIn?.(validToken || token);
      try { localStorage.setItem('userId', values.username); } catch {}
      // notify parent that user is authenticated
      onAuthenticated?.(values.username);
    } catch (err: any) {
      console.error(err);
      message.error(err.message || 'Register failed');
    } finally {
      setLoading(false);
    }
  };

  // removed local nickname flow

  return (
    <div style={{ maxWidth: 520, margin: '24px auto' }}>
      <Card style={{ marginBottom: 16 }}>
        <Title level={4}>Register a new account</Title>
        <Form name="register" onFinish={onFinishRegister} layout="vertical" initialValues={{ username: initial }}>
          <Form.Item name="username" label="Username" rules={[{ required: true }]}> 
            <Input placeholder="Username" />
          </Form.Item>
          <Form.Item name="password" label="Password" rules={[{ required: true }]}> 
            <Input.Password placeholder="Password" />
          </Form.Item>
          <Form.Item name="roles" label="Roles (comma-separated)">
            <Input placeholder="e.g. User,Admin" />
          </Form.Item>
          <Form.Item>
            <Button type="default" htmlType="submit" loading={loading}>Register & Sign in</Button>
          </Form.Item>
        </Form>
      </Card>

      <Card style={{ marginTop: 16 }}>
        <Title level={4}>Login with credentials</Title>
        <Form name="login" onFinish={onFinishLogin} layout="vertical" initialValues={{ username: initial }}>
          <Form.Item name="username" label="Username" rules={[{ required: true }]}> 
            <Input placeholder="Username" />
          </Form.Item>
          <Form.Item name="password" label="Password" rules={[{ required: true }]}> 
            <Input.Password placeholder="Password" />
          </Form.Item>
          <Form.Item>
            <Button type="primary" htmlType="submit" loading={loading}>Log in</Button>
          </Form.Item>
        </Form>
      </Card>

      {/* local nickname flow removed — only register/login remain */}
    </div>
  );
};

export default Login;
