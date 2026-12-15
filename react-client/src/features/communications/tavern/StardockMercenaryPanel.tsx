import React, { useMemo, useState } from 'react';
import type { PortSummary, Ship } from '../../../models';
import { usePortStore } from '../../../state/portStore';
import { usePlayerStore } from '../../../state/stores';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { SectorumConfirmModal } from '../../../components/ui/SectorumConfirmModal';
import { parseStardockMercenaries, type StardockMercenary } from '../../../features/port/utils/stardockMercenaries';

export interface StardockMercenaryPanelProps {
  port: PortSummary;
  ship: Ship;
}

export const StardockMercenaryPanel: React.FC<StardockMercenaryPanelProps> = ({ port, ship }) => {
  const player = usePlayerStore((state) => state.player);
  const hireMercenary = usePortStore((state) => state.hireMercenary);
  const submittingTrade = usePortStore((state) => state.submittingTrade);
  const [selectedMercenary, setSelectedMercenary] = useState<StardockMercenary | null>(null);

  const mercenaries = useMemo(() => parseStardockMercenaries(port.mercs), [port.mercs]);
  const playerAlreadyHired = mercenaries.some((mercenary) => mercenary.purchasedBy === player?.playerID);
  const availableMercenaries = mercenaries.filter((mercenary) => mercenary.purchasedBy === 0);

  if (port.portType !== 3 || mercenaries.length === 0) return null;

  const handleConfirmHire = async () => {
    if (!selectedMercenary) return;
    const hired = await hireMercenary(
      selectedMercenary.itemKey,
      selectedMercenary.name,
      selectedMercenary.price,
    );
    if (hired) setSelectedMercenary(null);
  };

  return (
    <>
      <section
        aria-labelledby="mercenaries-for-hire-heading"
        style={{
          background: '#0b0f19',
          border: '1px solid rgba(255,255,255,0.12)',
          padding: '1rem',
          marginBottom: '1rem',
        }}
      >
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'baseline', gap: '1rem', marginBottom: '0.75rem' }}>
          <div>
            <h5 id="mercenaries-for-hire-heading" className="sectorum-entity-title font-display" style={{ margin: 0 }}>
              MERCENARIES FOR HIRE
            </h5>
            <span className="font-mono text-muted" style={{ fontSize: '0.75rem' }}>
              The Rebel Android // One crew hire per day
            </span>
          </div>
          <span className="font-mono text-primary" style={{ fontSize: '0.75rem' }}>
            SHIP CREDITS: ${ship.credits.toLocaleString()}
          </span>
        </div>

        {playerAlreadyHired ? (
          <p className="font-mono text-muted" style={{ margin: 0 }}>
            You have already hired a mercenary today. Check back after the next roster refresh.
          </p>
        ) : availableMercenaries.length === 0 ? (
          <p className="font-mono text-muted" style={{ margin: 0 }}>
            The daily mercenary roster has already been claimed.
          </p>
        ) : (
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: '0.75rem' }}>
            {availableMercenaries.map((mercenary) => {
              const canAfford = ship.credits >= mercenary.price;
              return (
                <article
                  key={`${mercenary.itemKey}-${mercenary.name}`}
                  style={{ border: '1px solid rgba(255,255,255,0.1)', padding: '0.75rem', display: 'flex', gap: '0.75rem', alignItems: 'flex-start' }}
                >
                  <img
                    src={`/assets/images/aliens/${mercenary.race.toLowerCase()}_portrait.png`}
                    alt={`${mercenary.race} mercenary`}
                    style={{ width: '72px', height: '72px', objectFit: 'cover', border: '1px solid var(--sectorum-border)' }}
                    onError={(event) => {
                      event.currentTarget.src = '/assets/images/aliens/craw_portrait.png';
                    }}
                  />
                  <div style={{ minWidth: 0, flex: 1 }}>
                    <strong className="font-mono text-bright" style={{ display: 'block' }}>{mercenary.name}</strong>
                    <span className="font-mono text-primary" style={{ display: 'block', fontSize: '0.8rem' }}>{mercenary.role}</span>
                    <span className="font-mono text-muted" style={{ display: 'block', fontSize: '0.75rem' }}>{mercenary.race}</span>
                    <p className="font-mono text-dim" style={{ fontSize: '0.75rem', margin: '0.5rem 0' }}>{mercenary.description}</p>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '0.5rem' }}>
                      <strong className="font-mono text-amber">${mercenary.price.toLocaleString()}</strong>
                      <SectorumButton
                        size="sm"
                        variant="primary"
                        disabled={!canAfford || submittingTrade}
                        onClick={() => setSelectedMercenary(mercenary)}
                      >
                        {canAfford ? 'Hire' : 'Insufficient Credits'}
                      </SectorumButton>
                    </div>
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </section>

      <SectorumConfirmModal
        isOpen={!!selectedMercenary}
        onClose={() => setSelectedMercenary(null)}
        onConfirm={() => void handleConfirmHire()}
        title="CONFIRM CREW HIRE"
        message={selectedMercenary
          ? `Hire ${selectedMercenary.name}, a ${selectedMercenary.role}, for $${selectedMercenary.price.toLocaleString()}?\n\n${selectedMercenary.description}`
          : ''}
        confirmLabel="HIRE MERCENARY"
        loading={submittingTrade}
      />
    </>
  );
};

