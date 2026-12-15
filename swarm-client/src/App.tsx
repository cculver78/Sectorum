import { useEffect } from 'react';
import { useSessionStore } from './state/useSessionStore';
import { LoginDialog } from './views/LoginDialog';
import { GalaxySelection } from './views/GalaxySelection';
import { MainInterface } from './views/MainInterface';
import { SwarmSubscriptionDialog } from './components/billing/SwarmSubscriptionDialog';
import { installBuiltinPackages } from './packages/builtinPackages';

export default function App() {
  const { status, boot } = useSessionStore();

  useEffect(() => {
    boot();
  }, [boot]);

  useEffect(() => {
    void installBuiltinPackages();
  }, []);

  if (status === 'checking') {
    return <div style={{ background: '#008080', height: '100vh' }}></div>;
  }

  if (status === 'anonymous' || status === 'loading') {
    return <LoginDialog />;
  }

  if (status === 'unauthorized') {
    return <SwarmSubscriptionDialog />;
  }

  if (status === 'authenticated-no-galaxy') {
    return <GalaxySelection />;
  }

  return <MainInterface />;
}
