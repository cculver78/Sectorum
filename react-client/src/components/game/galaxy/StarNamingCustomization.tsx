import React, { useEffect } from 'react';
import { useStarNamingStore } from '../../../stores/useStarNamingStore';
import { useGalaxyStore } from '../../../state/stores';
import { useMapStore } from '../../../state/mapStore';

export function StarNamingCustomization({ onNavigateToMap }: { onNavigateToMap?: () => void }) {
  const { activeGalaxyId: galaxyId, galaxies } = useGalaxyStore();
  const galaxyName = galaxies.find((galaxy) => galaxy.galaxyID === galaxyId)?.galaxyName;
  const {
    creditsAvailable,
    activeNamedStars,
    isLoading,
    isConfirmingPayment,
    checkoutTimedOut,
    error,
    fetchStatus,
    startCheckout,
    setNamingModeActive,
    resetCheckoutState,
  } = useStarNamingStore();

  useEffect(() => {
    if (galaxyId) {
      void fetchStatus(galaxyId);
    }
  }, [galaxyId, fetchStatus]);

  if (!galaxyId) return null;

  return (
    <div className="sectorum-panel" style={{ padding: '1.25rem', border: '1px solid var(--sectorum-border)', borderRadius: '6px' }}>
      <div style={{ marginBottom: '1rem' }}>
        <h3 className="sectorum-eyebrow" style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)' }}>GALAXY COSMETICS</h3>
        <h4 className="font-display" style={{ margin: '0.5rem 0', fontSize: '1.25rem', color: 'var(--sectorum-accent)' }}>Name a Star</h4>
        <p style={{ margin: 0, fontSize: '0.875rem', lineHeight: '1.4', color: 'var(--sectorum-text-secondary)' }}>
          Credits apply only in {galaxyName ?? 'this galaxy'} and cannot be used after it closes. Leave a permanent legacy by naming an unclaimed decorative star on the starmap.
          Your claimed star will display your custom name and be visible to all players.
        </p>
      </div>

      {error && <p role="alert" style={{ color: 'var(--sectorum-danger)', fontSize: '0.875rem' }}>{error}</p>}
      {checkoutTimedOut && (
        <div role="alert" style={{ padding: '0.75rem', border: '1px solid var(--sectorum-warning)', borderRadius: '4px', marginBottom: '1rem' }}>
          <p style={{ margin: '0 0 0.5rem', color: 'var(--sectorum-warning)', fontSize: '0.875rem' }}>We're still waiting for confirmation from Stripe.</p>
          <button className="sectorum-btn sectorum-btn-ghost" onClick={resetCheckoutState} style={{ fontSize: '0.75rem' }}>Dismiss</button>
        </div>
      )}

      <div style={{ display: 'flex', alignItems: 'center', gap: '1rem', marginBottom: '1.5rem', padding: '1rem', background: 'rgba(0,0,0,0.2)', borderRadius: '4px' }}>
        <div style={{ flex: 1 }}>
          <div style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)' }}>AVAILABLE CREDITS</div>
          <div className="font-mono" style={{ fontSize: '1.5rem', fontWeight: 'bold' }}>{creditsAvailable}</div>
        </div>
        <div style={{ display: 'flex', gap: '0.5rem' }}>
          <button
            className="sectorum-btn sectorum-btn-outline"
            onClick={() => void startCheckout(galaxyId, 1)}
            disabled={isLoading || isConfirmingPayment}
          >
            Buy 1 Credit ($1.00)
          </button>
          <button
            className="sectorum-btn sectorum-btn-outline"
            onClick={() => void startCheckout(galaxyId, 5)}
            disabled={isLoading || isConfirmingPayment}
          >
            Buy 5 Credits ($4.00)
          </button>
          <button
            className="sectorum-btn sectorum-btn-primary"
            onClick={() => {
              setNamingModeActive(true);
              onNavigateToMap?.();
            }}
            disabled={isLoading || creditsAvailable <= 0}
          >
            Enter Star Naming Mode
          </button>
        </div>
      </div>

      {activeNamedStars.length > 0 && (
        <div>
          <h5 style={{ margin: '0 0 0.5rem', fontSize: '0.875rem', color: 'var(--sectorum-text-muted)' }}>Your Named Stars</h5>
          <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
            {activeNamedStars.map(star => (
              <div key={star.NamedStarID} style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '1rem', padding: '0.75rem', background: 'rgba(255,255,255,0.02)', border: '1px solid rgba(255,255,255,0.05)', borderRadius: '4px' }}>
                <div>
                  <div style={{ fontWeight: 'bold', fontSize: '1rem' }}>{star.CustomName}</div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)', marginTop: '0.25rem' }}>
                    Grid ({star.Col}, {star.Row}) • Class {star.SpectralClass} • Named {new Date(star.CreatedDate).toLocaleDateString()}
                  </div>
                </div>
                <div style={{ display: 'flex', alignItems: 'center', gap: '0.6rem' }}>
                  {star.ModerationStatus !== 'Approved' && (
                    <span style={{ fontSize: '0.75rem', color: 'var(--sectorum-warning)', padding: '0.25rem 0.5rem', background: 'rgba(255,165,0,0.1)', borderRadius: '4px' }}>
                      {star.ModerationStatus.toUpperCase()}
                    </span>
                  )}
                  <button
                    className="sectorum-btn sectorum-btn-ghost"
                    onClick={() => {
                      const map = useMapStore.getState();
                      map.setShowStars(true);
                      map.requestNamedStarFocus({
                        galaxyId,
                        col: star.Col,
                        row: star.Row,
                        subColOffset: star.SubColOffset,
                        subRowOffset: star.SubRowOffset,
                      });
                      onNavigateToMap?.();
                    }}
                  >
                    Locate on Map
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

    </div>
  );
}
