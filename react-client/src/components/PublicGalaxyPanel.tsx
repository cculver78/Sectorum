import { useMemo } from 'react';
import { useGalaxyStore } from '../state/stores';
import type { Galaxy } from '../models';

export function PublicGalaxyPanel() {
  const allGalaxies = useGalaxyStore((state) => state.galaxies);
  const status = useGalaxyStore((state) => state.status);
  const error = useGalaxyStore((state) => state.error);
  const load = useGalaxyStore((state) => state.load);
  const galaxies = useMemo(
    () => allGalaxies.filter((galaxy) => !galaxy.closed),
    [allGalaxies],
  );

  return (
    <section className="landing-panel landing-galaxy-panel" aria-labelledby="active-galaxies-heading">
      <header className="landing-panel-header">
        <div className="landing-panel-title">
          <span className="landing-status-dot" aria-hidden="true" />
          <h2 id="active-galaxies-heading">Active galaxies</h2>
          <span className="landing-count">{galaxies.length}</span>
        </div>
        <button
          className="landing-refresh"
          type="button"
          aria-label="Refresh active galaxies"
          onClick={() => void load()}
          disabled={status === 'loading'}
        >
          <RefreshIcon spinning={status === 'loading'} />
        </button>
      </header>

      <div className="landing-panel-scroll">
        {status === 'loading' && galaxies.length === 0 && <p className="landing-empty">Scanning active worlds…</p>}
        {status === 'error' && <p className="landing-empty landing-empty-error">{error}</p>}
        {status === 'ready' && galaxies.length === 0 && <p className="landing-empty">No active galaxies are available.</p>}
        {galaxies.map((galaxy, index) => <GalaxyPreview key={galaxy.galaxyID} galaxy={galaxy} index={index} />)}
      </div>
    </section>
  );
}

function GalaxyPreview({ galaxy, index }: { galaxy: Galaxy; index: number }) {
  const commanders = galaxy.totalPlayers;
  const maximum = galaxy.maxPlayers || 500;
  const fill = Math.min(100, Math.round((commanders / maximum) * 100));

  return (
    <article className="landing-galaxy-card">
      <div className="landing-galaxy-topline">
        <div className="landing-galaxy-name-row">
          <span className="landing-galaxy-index">{String(index + 1).padStart(2, '0')}</span>
          <div>
            <div className="landing-galaxy-name-line">
              <h3>{galaxy.galaxyName}</h3>
              <span className={`landing-mode-pill ${galaxy.pvpEnabled ? 'landing-mode-pvp' : 'landing-mode-pve'}`}>
                {galaxy.pvpEnabled ? 'PVP' : 'PVE'}
              </span>
              {galaxy.isPrivateHosted && galaxy.ownerUsername && (
                <span className="landing-mode-pill landing-mode-hosted">
                  HOSTED BY: {galaxy.ownerUsername.toUpperCase()}
                </span>
              )}
            </div>
            {galaxy.description ? <p>{galaxy.description}</p> : null}
          </div>
        </div>
        <div className="landing-galaxy-age">
          <span>Age</span>
          <strong>{Math.round(galaxy.age)}d</strong>
        </div>
      </div>

      <div className="landing-player-bar">
        <div>
          <span><UsersIcon /> Commanders</span>
          <strong>{commanders}<em>/{maximum}</em></strong>
        </div>
        <span className="landing-progress"><i style={{ width: `${fill}%` }} /></span>
      </div>
    </article>
  );
}

function RefreshIcon({ spinning }: { spinning: boolean }) {
  return (
    <svg className={spinning ? 'landing-icon-spinning' : ''} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d="M20 11a8.1 8.1 0 0 0-14.8-3L3 11" />
      <path d="M3 5v6h6M4 13a8.1 8.1 0 0 0 14.8 3L21 13" />
      <path d="M21 19v-6h-6" />
    </svg>
  );
}

function UsersIcon() {
  return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M16 20a5 5 0 0 0-10 0" /><circle cx="11" cy="8" r="3" /><path d="M18 11a3 3 0 0 0-1.5-5.6M19 20a5 5 0 0 0-3-4.6" /></svg>;
}
