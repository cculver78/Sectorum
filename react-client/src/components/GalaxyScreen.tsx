import { useEffect, useState, type FormEvent } from 'react';
import type { Galaxy } from '../models';
import { useGalaxyStore, type JoinInput, useSessionStore } from '../state/stores';
import { useHostingStore } from '../stores/useHostingStore';
import { SectorumPanel } from './ui/SectorumPanel';
import { SectorumCard } from './ui/SectorumCard';
import { SectorumButton } from './ui/SectorumButton';
import { SectorumBadge } from './ui/SectorumBadge';
import { SectorumProgress } from './ui/SectorumProgress';
import { SectorumModal } from './ui/SectorumModal';
import { SectorumErrorState } from './ui/SectorumErrorState';
import { SectorumLoadingState } from './ui/SectorumLoadingState';
import { SectorumEmptyState } from './ui/SectorumEmptyState';
import { SectorumSectionHeader } from './ui/SectorumSectionHeader';
import { AdminGalaxyConfigModal } from './admin/AdminGalaxyConfigModal';
import { PrivateHostingPanel } from './hosting/PrivateHostingPanel';
import { PrivateGalaxyCreateModal } from './hosting/PrivateGalaxyCreateModal';
import { PrivateGalaxyDashboardModal } from './hosting/PrivateGalaxyDashboardModal';
import { sectorumApi } from '../api/client';

export function GalaxyScreen() {
  const user = useSessionStore((state) => state.user);
  const logout = useSessionStore((state) => state.logout);
  const galaxies = useGalaxyStore((state) => state.galaxies);
  const status = useGalaxyStore((state) => state.status);
  const error = useGalaxyStore((state) => state.error);
  const joinStatus = useGalaxyStore((state) => state.joinStatus);
  const enter = useGalaxyStore((state) => state.enter);
  const join = useGalaxyStore((state) => state.join);
  const load = useGalaxyStore((state) => state.load);
  const hasKnockedOutCharacter = user?.galaxies.some((galaxyId) => galaxyId < 0) ?? false;
  const [joining, setJoining] = useState<Galaxy | null>(null);
  const [configuringGalaxy, setConfiguringGalaxy] = useState<Galaxy | null>(null);
  const [showCreateModal, setShowCreateModal] = useState(false);
  const [showDashboardModal, setShowDashboardModal] = useState(false);
  const hostedGalaxy = useHostingStore((s) => s.hostedGalaxy);
  const loadHostingStatus = useHostingStore((s) => s.loadHostingStatus);
  const isPrivilegedAdmin = Boolean(
    user?.isAdmin && user.loginID && ['chuck', 'mike'].includes(user.loginID.toLowerCase()),
  );

  useEffect(() => {
    if (!hasKnockedOutCharacter) return;
    const refreshInterval = window.setInterval(() => void load(), 5 * 60 * 1000);
    return () => window.clearInterval(refreshInterval);
  }, [hasKnockedOutCharacter, load]);

  const handleCreateGalaxy = async () => {
    if (!isPrivilegedAdmin || !user || !window.confirm('Create a new galaxy?')) return;
    try {
      const result = await sectorumApi.admin.createGalaxy('New Galaxy', user.sessionGUID);
      if (result !== '1') throw new Error(result || 'Error creating galaxy.');
      await load();
    } catch (error: unknown) {
      alert(error instanceof Error ? error.message : 'Error creating galaxy.');
    }
  };

  const handleResetServerCache = async () => {
    if (!isPrivilegedAdmin || !user || !window.confirm('Reset global server cache?')) return;
    try {
      const result = await sectorumApi.admin.resetServerCache(user.sessionGUID);
      if (result !== '1') throw new Error(result || 'Error resetting cache.');
      alert('Cache reset successfully');
      logout();
    } catch (error: unknown) {
      alert(error instanceof Error ? error.message : 'Error resetting cache.');
    }
  };

  return (
    <main className="sectorum-game-experience">
      <div className="login-backdrop" aria-hidden="true" />
      <div className="login-vignette" aria-hidden="true" />
      <div className="login-grid-lines" aria-hidden="true" />

      <div className="sectorum-game-layout">
        {/* Galaxy Select Header */}
        <header className="sectorum-game-header">
          <div className="sectorum-game-header-brand">
            <a href="/" className="sectorum-game-brand-link" aria-label="Sectorum Home">
              <span className="login-brand-mark" aria-hidden="true">
                <span className="login-brand-ring login-brand-ring-outer" />
                <span className="login-brand-ring login-brand-ring-inner" />
                <span className="login-brand-core" />
              </span>
              <span className="sectorum-game-brand-title">SECTORUM</span>
            </a>
            <div className="sectorum-game-context-pill">
              <span className="sectorum-context-galaxy">GALAXY SELECTION</span>
            </div>
          </div>

          <div className="sectorum-game-header-user">
            <div className="sectorum-commander-tag">
              <span className="sectorum-commander-label">CALLSIGN</span>
              <strong className="sectorum-commander-name">{user?.loginID || 'Commander'}</strong>
            </div>
            <SectorumButton variant="ghost" size="sm" onClick={logout}>
              Log Out
            </SectorumButton>
          </div>
        </header>

        {/* Main Content Area */}
        <SectorumPanel className="sectorum-galaxy-select-panel" corners>
          <SectorumSectionHeader
            eyebrow="AVAILABLE STAR REALMS // AUTHORITATIVE CLUSTER"
            title="Select or Join a Galaxy"
            dot
            dotColor="primary"
            actions={
              <div style={{ display: 'flex', gap: '8px' }}>
                {isPrivilegedAdmin && (
                  <>
                    <SectorumButton
                      variant="primary"
                      size="sm"
                      onClick={handleCreateGalaxy}
                    >
                      CREATE GALAXY
                    </SectorumButton>
                    <SectorumButton
                      variant="quiet"
                      size="sm"
                      onClick={handleResetServerCache}
                    >
                      RESET SERVER CACHE
                    </SectorumButton>
                  </>
                )}
                <SectorumButton
                  variant="quiet"
                  size="sm"
                  onClick={() => void load()}
                  loading={status === 'loading'}
                  disabled={status === 'loading'}
                >
                  {status === 'loading' ? 'SCANNING WORLDS…' : 'REFRESH LIST'}
                </SectorumButton>
              </div>
            }
          />

          {error && (
            <SectorumErrorState
              title="Galaxy Telemetry Error"
              error={error}
              onRetry={() => void load()}
              className="sectorum-galaxy-error-banner"
            />
          )}

          {status === 'loading' && galaxies.length === 0 && (
            <SectorumLoadingState
              message="SCANNING SECTORUM GALAXY CLUSTERS…"
              hint="Querying authoritative server for active game universes"
            />
          )}

          {status !== 'loading' && galaxies.length === 0 && (
            <SectorumEmptyState
              title="NO ACTIVE GALAXIES AVAILABLE"
              description="There are currently no reachable galaxies in this cluster. Try refreshing telemetry."
              actionLabel="Refresh Galaxy List"
              onAction={() => void load()}
            />
          )}

        <div className="sectorum-galaxy-main-layout">
          {/* Galaxy grid */}
          <div className="sectorum-galaxy-main-content">
          <div className="sectorum-galaxy-selection-grid">
            {galaxies.map((galaxy, index) => {
              const isDead = user?.galaxies.includes(-galaxy.galaxyID) ?? false;
              const joined = (user?.galaxies.includes(galaxy.galaxyID) || isDead) ?? false;
              const isLocked = galaxy.locked || galaxy.lockedForBilling;
              const isBillingLocked = galaxy.isPrivateHosted && galaxy.lockedForBilling;
              const unavailable =
                !galaxy.active ||
                galaxy.closed ||
                isLocked ||
                (!joined && !galaxy.readyForJoin);
              const commanders = galaxy.totalPlayers;
              const maxPlayers = galaxy.maxPlayers || 500;

              return (
                <SectorumCard
                  key={galaxy.galaxyID}
                  className={`sectorum-galaxy-selection-card ${joined ? 'sectorum-card-active' : ''}`}
                >
                  <div className="sectorum-galaxy-card-top">
                    <div className="sectorum-galaxy-card-title-group">
                      <span className="sectorum-galaxy-card-index font-mono">
                        {String(index + 1).padStart(2, '0')}
                      </span>
                      <div>
                        <div className="sectorum-galaxy-card-name-row">
                          <h3 className="sectorum-galaxy-card-name">{galaxy.galaxyName}</h3>
                          <SectorumBadge
                            variant={isDead ? 'warning' : joined ? 'success' : galaxy.pvpEnabled ? 'danger' : 'info'}
                            size="sm"
                            dot={joined && !isDead}
                          >
                            {isDead ? 'KNOCKED OUT' : joined ? 'ENLISTED' : galaxy.pvpEnabled ? 'PVP' : 'PVE'}
                          </SectorumBadge>
                          {galaxy.privateGame && (
                            <SectorumBadge variant="warning" size="sm">
                              PRIVATE
                            </SectorumBadge>
                          )}
                          {galaxy.isPrivateHosted && galaxy.ownerUsername && (
                            <SectorumBadge variant="purple" size="sm">
                              HOSTED BY: {galaxy.ownerUsername.toUpperCase()}
                            </SectorumBadge>
                          )}
                          {isBillingLocked && (
                            <SectorumBadge variant="danger" size="sm">
                              LOCKED FOR BILLING
                            </SectorumBadge>
                          )}
                        </div>
                        <p className="sectorum-galaxy-card-desc">
                          {galaxy.description || 'Exploration, trade, and star empire conquest.'}
                        </p>
                      </div>
                    </div>

                    <div className="sectorum-galaxy-card-age font-mono">
                      <span>Age</span>
                      <strong>{Math.round(galaxy.age)}d</strong>
                    </div>
                  </div>

                  {/* Player capacity progress bar */}
                  <div className="sectorum-galaxy-card-capacity">
                    <SectorumProgress
                      value={commanders}
                      max={maxPlayers}
                      label="Active Fleet Population"
                      valueDisplay={`${commanders.toLocaleString()} / ${maxPlayers.toLocaleString()}`}
                      variant={isDead ? 'warning' : joined ? 'success' : 'primary'}
                      size="sm"
                    />
                  </div>

                  {/* Grid details */}
                  <div className="sectorum-galaxy-card-meta-grid">
                    <div className="sectorum-galaxy-meta-item">
                      <span>Number of Sectors</span>
                      <strong className="font-mono">{galaxy.numberOfSectors.toLocaleString()}</strong>
                    </div>
                    <div className="sectorum-galaxy-meta-item">
                      <span>Active Pilots</span>
                      <strong className="font-mono">{galaxy.activePlayers.toLocaleString()}</strong>
                    </div>
                    <div className="sectorum-galaxy-meta-item">
                      <span>Galaxy ID</span>
                      <strong className="font-mono">#{galaxy.galaxyID}</strong>
                    </div>
                  </div>

                  {/* Billing lock message */}
                  {isBillingLocked && (
                    <p className="sectorum-galaxy-billing-lock-msg">
                      This hosted galaxy is currently unavailable because its hosting subscription is inactive.
                    </p>
                  )}

                  {/* Knockout message */}
                  {isDead && (
                    <div
                      className="sectorum-galaxy-knockout-msg"
                      style={{
                        marginTop: '12px',
                        padding: '10px 12px',
                        background: 'rgba(234, 179, 8, 0.08)',
                        border: '1px solid rgba(234, 179, 8, 0.3)',
                        borderRadius: '4px',
                        fontSize: '0.85rem',
                        color: '#fbbf24',
                        lineHeight: '1.4',
                      }}
                    >
                      <div
                        style={{
                          fontWeight: 600,
                          marginBottom: '2px',
                          display: 'flex',
                          alignItems: 'center',
                          gap: '6px',
                          letterSpacing: '0.05em',
                        }}
                      >
                        <span>COMMANDER DOWN // TEMPORARY KNOCKOUT</span>
                      </div>
                      <span>
                        Your ship was destroyed in combat. Starfleet rescue recovered your commander to Sector 1 with all character progress, level, and bank credits preserved. Flight clearance will resume after the next daily exturn.
                      </span>
                    </div>
                  )}

                  {/* Action button */}
                  <div className="sectorum-galaxy-card-actions" style={{ display: 'flex', gap: '8px' }}>
                    {isPrivilegedAdmin && (
                      <SectorumButton
                        variant="quiet"
                        className="sectorum-galaxy-btn"
                        onClick={() => setConfiguringGalaxy(galaxy)}
                      >
                        CONFIGURE
                      </SectorumButton>
                    )}
                    <SectorumButton
                      variant={isDead ? 'quiet' : joined ? 'primary' : 'quiet'}
                      disabled={unavailable || isDead || joinStatus === 'loading'}
                      loading={joinStatus === 'loading' && joining?.galaxyID === galaxy.galaxyID}
                      onClick={() => {
                        if (isDead) {
                          return;
                        }
                        if (joined) {
                          void enter(galaxy.galaxyID);
                        } else {
                          setJoining(galaxy);
                        }
                      }}
                      className="sectorum-galaxy-btn"
                    >
                      {isLocked
                        ? 'LOCKED'
                        : isDead
                          ? 'KNOCKED OUT UNTIL NEXT EXTURN'
                          : joined
                            ? 'ENTER GALAXY'
                            : unavailable
                              ? 'UNAVAILABLE'
                              : galaxy.privateGame
                                ? 'JOIN PRIVATE REALM'
                                : 'JOIN GALAXY'}
                    </SectorumButton>
                  </div>
                </SectorumCard>
              );
            })}
          </div>
          </div>

          {/* Private Hosting sidebar */}
          <aside className="sectorum-galaxy-sidebar">
            <PrivateHostingPanel
              onOpenCreateModal={() => setShowCreateModal(true)}
              onOpenDashboardModal={() => setShowDashboardModal(true)}
            />
          </aside>
        </div>
        </SectorumPanel>
      </div>

      {/* Join Galaxy Dialog */}
      <SectorumModal
        isOpen={Boolean(joining)}
        onClose={() => setJoining(null)}
        eyebrow="NEW COMMANDER REGISTRATION"
        title={null}
        maxWidth="1000px"
      >
        {joining && (
          <JoinGalaxyForm
            galaxy={joining}
            onCancel={() => setJoining(null)}
            onJoin={async (input) => {
              const succeeded = await join(input);
              if (succeeded) setJoining(null);
            }}
            loading={joinStatus === 'loading'}
          />
        )}
      </SectorumModal>

      {/* Admin Configure Galaxy Dialog */}
      {configuringGalaxy && (
        <AdminGalaxyConfigModal
          galaxy={configuringGalaxy}
          onClose={() => setConfiguringGalaxy(null)}
          onRefresh={() => load()}
        />
      )}

      {/* Private Hosting: Create Galaxy */}
      <PrivateGalaxyCreateModal
        isOpen={showCreateModal}
        onClose={() => setShowCreateModal(false)}
        onSuccess={() => {
          setShowCreateModal(false);
          void loadHostingStatus();
          void load();
        }}
      />

      {/* Private Hosting: Dashboard */}
      {hostedGalaxy && (
        <PrivateGalaxyDashboardModal
          isOpen={showDashboardModal}
          onClose={() => setShowDashboardModal(false)}
          statusData={hostedGalaxy}
        />
      )}
    </main>
  );
}

function JoinGalaxyForm({
  galaxy,
  onCancel,
  onJoin,
  loading,
}: {
  galaxy: Galaxy;
  onCancel: () => void;
  onJoin: (input: JoinInput) => Promise<void>;
  loading: boolean;
}) {
  const [playerName, setPlayerName] = useState('');
  const [shipName, setShipName] = useState('');
  const [password, setPassword] = useState('');
  const [originStory, setOriginStory] = useState<JoinInput['originStory']>('standard');

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    await onJoin({
      galaxyId: galaxy.galaxyID,
      playerName,
      shipName,
      password,
      originStory,
    });
  }

  return (
    <form className="sectorum-join-form" onSubmit={submit} style={{ padding: '4px' }}>
      <div style={{ display: 'flex', gap: '1rem' }}>
        <div className="login-field" style={{ flex: 1 }}>
          <label htmlFor="join-player-name">Player Callsign</label>
          <div className="login-input-wrap">
            <input
              id="join-player-name"
              maxLength={25}
              value={playerName}
              onChange={(event) => setPlayerName(event.target.value)}
              placeholder="Enter commander callsign"
              style={{ paddingLeft: '13px' }}
              required
            />
          </div>
        </div>

        <div className="login-field" style={{ flex: 1 }}>
          <label htmlFor="join-ship-name">Flagship Name</label>
          <div className="login-input-wrap">
            <input
              id="join-ship-name"
              maxLength={25}
              value={shipName}
              onChange={(event) => setShipName(event.target.value)}
              placeholder="Name your starting cruiser"
              style={{ paddingLeft: '13px' }}
              required
            />
          </div>
        </div>
      </div>

      {galaxy.privateGame && (
        <div className="login-field" style={{ marginTop: '0.5rem' }}>
          <label htmlFor="join-galaxy-password">Galaxy Security Password</label>
          <div className="login-input-wrap">
            <input
              id="join-galaxy-password"
              type="password"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              placeholder="Enter private realm password"
              style={{ paddingLeft: '13px' }}
              required
            />
          </div>
        </div>
      )}

      <div className="login-field" style={{ gridColumn: '1 / -1', marginTop: '1rem' }}>
        <div style={{ textAlign: 'center', marginBottom: '1.5rem' }}>
          <h4 style={{ color: 'var(--sectorum-warning)', textTransform: 'uppercase', margin: '0 0 0.5rem', letterSpacing: '0.1em' }}>Choose Your Origin Story</h4>
          <p style={{ color: 'var(--sectorum-text-muted)', fontSize: '0.85rem', margin: 0 }}>
            Lenny Loomis from the Repo Depot offers you a kickstart in exchange for early debt. Do you accept?
          </p>
        </div>
        
        <div className="sectorum-origin-cards">
          <button
            type="button"
            className={`sectorum-origin-card ${originStory === 'standard' ? 'active theme-cyan' : ''}`}
            onClick={() => setOriginStory('standard')}
          >
            <div className="origin-card-header">Standard Start</div>
            <div className="origin-card-image">
              <img src="/assets/images/ships/galacticmarauder.png" alt="Galactic Marauder" />
              <div className="origin-ship-name">Galactic Marauder</div>
            </div>
            <div className="origin-card-stats">
              <div className="origin-stat-row"><span>Holds:</span><strong>30</strong></div>
              <div className="origin-stat-row"><span>Max Fighters:</span><strong>3,000</strong></div>
              <div className="origin-stat-row"><span>Combat Odds:</span><strong>1x</strong></div>
              <div className="origin-stat-row"><span>Starting Credits:</span><strong>10,000</strong></div>
            </div>
            <div className="origin-card-desc">
              Classic start. Clean record with 0 debt. Perfect for a safe, traditional rise to power.
            </div>
          </button>

          <button
            type="button"
            className={`sectorum-origin-card ${originStory === 'smuggler' ? 'active theme-gold' : ''}`}
            onClick={() => setOriginStory('smuggler')}
          >
            <div className="origin-card-header">The Smuggler</div>
            <div className="origin-card-image">
              <img src="/assets/images/ships/galacticfreighter.png" alt="Galactic Freighter" />
              <div className="origin-ship-name">Galactic Freighter</div>
            </div>
            <div className="origin-card-stats">
              <div className="origin-stat-row"><span>Holds:</span><strong>250</strong></div>
              <div className="origin-stat-row"><span>Max Fighters:</span><strong>300</strong></div>
              <div className="origin-stat-row"><span>Combat Odds:</span><strong>0.5x</strong></div>
              <div className="origin-stat-row"><span>Starting Credits:</span><strong>10,000 (50k Debt)</strong></div>
            </div>
            <div className="origin-card-desc">
              Massive trading cargo ship. Starts with 10,000 credits and 50,000 debt to Lenny. Repay in 3 days or it gets repossessed!
            </div>
          </button>

          <button
            type="button"
            className={`sectorum-origin-card ${originStory === 'merc' ? 'active theme-red' : ''}`}
            onClick={() => setOriginStory('merc')}
          >
            <div className="origin-card-header">The Mercenary</div>
            <div className="origin-card-image">
              <img src="/assets/images/ships/nebulasprinter.png" alt="Nebula Sprinter" />
              <div className="origin-ship-name">Nebula Sprinter</div>
            </div>
            <div className="origin-card-stats">
              <div className="origin-stat-row"><span>Holds:</span><strong>80</strong></div>
              <div className="origin-stat-row"><span>Max Fighters:</span><strong>7,500</strong></div>
              <div className="origin-stat-row"><span>Combat Odds:</span><strong>1.4x</strong></div>
              <div className="origin-stat-row"><span>Starting Credits:</span><strong>10,000 <br/>(50k Debt, 100 Ftrs)</strong></div>
            </div>
            <div className="origin-card-desc">
              Heavy combat capabilities, fast engines, 100 fighters, 10,000 credits, and 50,000 debt to Lenny. 3-day repo timer!
            </div>
          </button>
        </div>
      </div>

      <div className="sectorum-modal-actions">
        <SectorumButton variant="ghost" type="button" onClick={onCancel} disabled={loading}>
          Cancel
        </SectorumButton>
        <SectorumButton variant="primary" type="submit" loading={loading} disabled={loading}>
          {loading ? 'ENLISTING COMMANDER…' : 'SELECT & LAUNCH'}
        </SectorumButton>
      </div>
    </form>
  );
}
