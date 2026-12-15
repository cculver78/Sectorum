import { useState } from 'react';
import { GoogleLogin } from '@react-oauth/google';
import { Win31Window } from '../components/Win31Window';
import { Win31Button } from '../components/Win31Button';
import { useSessionStore } from '../state/useSessionStore';

export function LoginDialog() {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [googleError, setGoogleError] = useState('');
  
  const login = useSessionStore(state => state.login);
  const loginWithGoogle = useSessionStore(state => state.loginWithGoogle);
  const status = useSessionStore(state => state.status);
  const error = useSessionStore(state => state.error);
  const googleClientId = import.meta.env.VITE_GOOGLE_CLIENT_ID || '';

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (username && password) {
      await login(username, password);
    }
  };

  return (
    <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh', background: '#008080' }}>
      <Win31Window title="Sectorum - S.W.A.R.M. Login" active={true} style={{ width: '400px' }}>
        <form onSubmit={handleSubmit}>
          <div style={{ marginBottom: '15px' }}>
            Enter your commander credentials to access the Advanced Command Interface.
          </div>
          
          <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <label>Username:</label>
              <input 
                className="win31-input"
                type="text" 
                value={username}
                onChange={e => setUsername(e.target.value)}
                autoFocus
                style={{ width: '260px' }}
              />
            </div>
            
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <label>Password:</label>
              <input 
                className="win31-input"
                type="password" 
                value={password}
                onChange={e => setPassword(e.target.value)}
                style={{ width: '260px' }}
              />
            </div>
          </div>

          {(error || googleError) && (
            <div style={{ color: 'maroon', marginTop: '10px', fontWeight: 'bold' }}>
              {error || googleError}
            </div>
          )}

          <div style={{ display: 'flex', justifyContent: 'center', marginTop: '20px' }}>
            <Win31Button type="submit" disabled={status === 'loading'}>
              {status === 'loading' ? 'Authenticating...' : 'OK'}
            </Win31Button>
          </div>
        </form>

        <div className="swarm-login-divider" aria-hidden="true"><span>or</span></div>

        <div className="swarm-google-login">
          {googleClientId ? (
            <GoogleLogin
              onSuccess={async (credentialResponse) => {
                if (!credentialResponse.credential) {
                  setGoogleError('Google did not return a usable identity credential.');
                  return;
                }
                setGoogleError('');
                await loginWithGoogle(credentialResponse.credential);
              }}
              onError={() => setGoogleError('Google sign-in could not be completed. Please try again.')}
              theme="filled_black"
              shape="rectangular"
              text="signin_with"
              size="large"
              use_fedcm_for_button
            />
          ) : (
            <span className="swarm-google-unavailable">Google sign-in is not configured for this build.</span>
          )}
        </div>
      </Win31Window>
    </div>
  );
}
