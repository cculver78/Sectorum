import { useState, useEffect } from 'react';
import { Win31Window } from '../components/Win31Window';
import { Win31Button } from '../components/Win31Button';
import { SectorumApiError, sectorumApi } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import { useSessionStore } from '../state/useSessionStore';
import { type Galaxy } from '../models';

export function GalaxySelection() {
  const [galaxies, setGalaxies] = useState<Galaxy[]>([]);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [isConnecting, setIsConnecting] = useState(false);
  const [error, setError] = useState('');
  const [reloadToken, setReloadToken] = useState(0);
  
  const user = useSessionStore(state => state.user);
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const sessionError = useSessionStore(state => state.error);
  const enterGalaxy = useSessionStore(state => state.enterGalaxy);
  const logout = useSessionStore(state => state.logout);

  useEffect(() => {
    let cancelled = false;

    const loadGalaxies = async () => {
      setIsLoading(true);
      setError('');
      setGalaxies([]);
      try {
        const availableGalaxies = await sectorumApi.getGalaxies(sessionGuid);
        if (!cancelled) {
          const assignedGalaxyIDs = new Set(user?.galaxies ?? []);
          setGalaxies(availableGalaxies.filter(galaxy => assignedGalaxyIDs.has(galaxy.galaxyID)));
        }
      } catch (loadError) {
        if (cancelled) return;
        if (loadError instanceof SectorumApiError && loadError.code === ProtocolCodes.SESSION_EXPIRED) {
          useSessionStore.getState().handleExpired();
          return;
        }
        if (loadError instanceof SectorumApiError && loadError.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
          useSessionStore.getState().handleUnauthorized();
          return;
        }
        setError(loadError instanceof Error ? loadError.message : 'The galaxy list could not be loaded.');
      } finally {
        if (!cancelled) setIsLoading(false);
      }
    };

    void loadGalaxies();
    return () => {
      cancelled = true;
    };
  }, [sessionGuid, user?.galaxies, reloadToken]);

  const handleRefresh = () => {
    if (isLoading || isConnecting) return;
    setSelectedId(null);
    setReloadToken((token) => token + 1);
  };

  const handleJoin = async () => {
    if (selectedId === null || isConnecting) return;
    setIsConnecting(true);
    await enterGalaxy(selectedId);
    setIsConnecting(false);
  };

  return (
    <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh', background: '#008080' }}>
      <Win31Window title="Select Galaxy Target" active={true} style={{ width: '500px' }}>
        <div style={{ marginBottom: '10px' }}>
          Available Galaxies:
        </div>
        
        <div style={{ background: '#fff', border: 'inset 2px', padding: '2px', height: '150px', overflowY: 'scroll', marginBottom: '15px' }}>
          {galaxies.map(g => (
            <div 
              key={g.galaxyID} 
              onClick={() => setSelectedId(g.galaxyID)}
              style={{ 
                padding: '2px 5px', 
                background: selectedId === g.galaxyID ? '#000080' : 'transparent',
                color: selectedId === g.galaxyID ? '#fff' : '#000',
                cursor: 'pointer'
              }}
            >
              {g.galaxyName}
            </div>
          ))}
          {isLoading && <div style={{ padding: '5px' }}>Scanning for assigned galaxies...</div>}
          {!isLoading && !error && galaxies.length === 0 && <div style={{ padding: '5px' }}>No assigned galaxies are available.</div>}
          {(error || sessionError) && <div style={{ padding: '5px', color: '#800000' }}>{error || sessionError}</div>}
        </div>

        <div style={{ display: 'flex', justifyContent: 'space-between', gap: '8px' }}>
          <div style={{ display: 'flex', gap: '6px' }}>
            <Win31Button type="button" onClick={logout}>Cancel / Logout</Win31Button>
            <Win31Button type="button" onClick={handleRefresh} disabled={isLoading || isConnecting}>
              {isLoading ? 'Refreshing...' : 'Refresh'}
            </Win31Button>
          </div>
          <Win31Button type="button" onClick={handleJoin} disabled={selectedId === null || isConnecting || isLoading}>
            {isConnecting ? 'Connecting...' : 'Connect'}
          </Win31Button>
        </div>
      </Win31Window>
    </div>
  );
}
