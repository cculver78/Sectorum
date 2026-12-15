import React, { useEffect, useState } from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumBadge } from '../../components/ui/SectorumBadge';
import { sectorumApi } from '../../api/client';
import { useGalaxyStore, useSessionStore } from '../../state/stores';
import { useCommunicationsStore } from '../../state/useCommunicationsStore';
import { type Player } from '../../models';

export interface LeaderboardModalProps {
  isOpen: boolean;
  onClose: () => void;
}

export function LeaderboardModal({ isOpen, onClose }: LeaderboardModalProps) {
  const [players, setPlayers] = useState<Player[]>([]);
  const [loading, setLoading] = useState(false);
  const galaxyId = useGalaxyStore((state) => state.activeGalaxyId);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);

  useEffect(() => {
    if (isOpen && galaxyId && sessionGuid) {
      setLoading(true);
      sectorumApi.getPlayerList(galaxyId, sessionGuid)
        .then((data) => {
          // Filter out NPCs using flags or name fallbacks
          const sorted = data
            .filter(p => !p.npc && !p.isAlien && !p.playerName.match(/^(Police |Pirate |Alien |Service Drone Theta|Karen|Scraps|Tinfoil Tom|Blorp|Lenny)/i))
            .sort((a, b) => b.experience - a.experience);
          setPlayers(sorted);
        })
        .catch((err) => console.error(err))
        .finally(() => setLoading(false));
    }
  }, [isOpen, galaxyId, sessionGuid]);

  const handleMessage = (playerName: string) => {
    useCommunicationsStore.getState().openComposer({ toPlayerName: playerName });
    onClose();
  };

  const getAlignmentLabel = (val: number) => {
    if (val > 100) return 'GOOD';
    if (val < -100) return 'EVIL';
    return 'NEUTRAL';
  };

  const getAlignmentVariant = (val: number) => {
    if (val > 100) return 'info';
    if (val < -100) return 'danger';
    return 'muted';
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={onClose}
      title="GALACTIC LEADERBOARD"
      maxWidth="800px"
    >
      <div style={{ padding: '1rem', maxHeight: '70vh', overflowY: 'auto' }}>
        {loading ? (
          <div className="font-mono text-muted text-center py-8">FETCHING TELEMETRY...</div>
        ) : (
          <table className="sectorum-table" style={{ width: '100%', borderCollapse: 'collapse' }}>
            <thead>
              <tr style={{ borderBottom: '1px solid rgba(0, 255, 255, 0.2)', textAlign: 'left' }}>
                <th style={{ padding: '0.75rem 0.5rem', width: '40px' }} className="font-mono text-muted">#</th>
                <th style={{ padding: '0.75rem 0.5rem' }} className="font-mono text-muted">PLAYER NAME</th>
                <th style={{ padding: '0.75rem 0.5rem', width: '100px' }} className="font-mono text-muted">ALIGNMENT</th>
                <th style={{ padding: '0.75rem 0.5rem', width: '60px', textAlign: 'center' }} className="font-mono text-muted">LVL</th>
                <th style={{ padding: '0.75rem 0.5rem', width: '120px', textAlign: 'right' }} className="font-mono text-muted">EXPERIENCE</th>
                <th style={{ padding: '0.75rem 0.5rem', width: '60px' }}></th>
              </tr>
            </thead>
            <tbody>
              {players.map((p, i) => (
                <tr key={p.playerID} style={{ borderBottom: '1px solid rgba(255, 255, 255, 0.05)' }}>
                  <td style={{ padding: '0.75rem 0.5rem' }} className="font-mono text-muted">{i + 1}.</td>
                  <td style={{ padding: '0.75rem 0.5rem' }}>
                    <button 
                      onClick={() => handleMessage(p.playerName)}
                      className="text-bright hover-text-cyan"
                      style={{ 
                        background: 'transparent', 
                        border: 'none', 
                        cursor: 'pointer',
                        textAlign: 'left',
                        fontFamily: 'inherit',
                        fontSize: 'inherit',
                        color: 'inherit',
                        padding: 0
                      }}
                    >
                      {p.playerName}
                    </button>
                  </td>
                  <td style={{ padding: '0.75rem 0.5rem' }}>
                    <SectorumBadge variant={getAlignmentVariant(p.alignment)} size="sm">
                      {getAlignmentLabel(p.alignment)}
                    </SectorumBadge>
                  </td>
                  <td style={{ padding: '0.75rem 0.5rem', textAlign: 'center' }} className="font-mono">{p.currentLevel}</td>
                  <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right' }} className="font-mono text-info">{p.experience.toLocaleString()}</td>
                  <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right' }}>
                    <button 
                      onClick={() => handleMessage(p.playerName)}
                      style={{ background: 'none', border: 'none', cursor: 'pointer', color: 'rgba(0, 255, 255, 0.6)' }}
                      title={`Message ${p.playerName}`}
                    >
                      ✉️
                    </button>
                  </td>
                </tr>
              ))}
              {players.length === 0 && (
                <tr>
                  <td colSpan={6} style={{ padding: '2rem', textAlign: 'center' }} className="font-mono text-muted">
                    NO PLAYERS FOUND
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        )}
      </div>
    </SectorumModal>
  );
}
