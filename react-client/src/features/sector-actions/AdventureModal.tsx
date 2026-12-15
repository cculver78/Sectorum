import React from 'react';
import {
  useAdventureStore,
  ADVENTURE_TYPE_NAMES,
  ADVENTURE_TYPE_DESCRIPTIONS,
} from '../../state/adventureStore';
import { usePlayerStore, useSectorStore } from '../../state/stores';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

export function AdventureModal() {
  const {
    adventureType,
    adventureContext,
    resultText,
    inProgress,
    startAdventure,
    close,
  } = useAdventureStore();

  const player = usePlayerStore((s) => s.player);
  const sector = useSectorStore((s) => s.sector);

  if (!adventureType) return null;

  const title =
    adventureContext === 'result'
      ? 'Exploration Results!'
      : adventureType === 'navhaz'
        ? `Nav Haz (${Math.min(sector?.navHaz ?? 0, 100).toFixed(1)}%)`
      : ADVENTURE_TYPE_NAMES[adventureType] ?? adventureType;

  const description = ADVENTURE_TYPE_DESCRIPTIONS[adventureType] ?? '';

  const turnsAvailable = player?.turnsLeft ?? 0;
  const canAccept = turnsAvailable >= 50;



  return (
    <SectorumModal
      isOpen={!!adventureType}
      onClose={close}
      title={title}
      eyebrow="ADVENTURE"
      maxWidth="560px"
    >
      {adventureContext === 'start' ? (
        <div style={{ textAlign: 'center' }}>
          <div
            className="font-mono text-muted text-sm"
            style={{ marginBottom: '1rem', whiteSpace: 'pre-wrap', lineHeight: 1.6 }}
          >
            {description}
          </div>
          <div
            className="font-mono text-bright text-xs"
            style={{ marginBottom: '1.5rem' }}
          >
            Exploring this {ADVENTURE_TYPE_NAMES[adventureType] ?? adventureType} will take{' '}
            <span className="text-amber">50 turns</span> and grant{' '}
            <span className="text-info">100 XP</span>. Do you wish to continue?
          </div>
          {!canAccept && (
            <div
              className="font-mono text-xs"
              style={{
                color: 'var(--sectorum-danger, #ff4444)',
                marginBottom: '1rem',
              }}
            >
              YOU DO NOT HAVE ENOUGH TURNS ({turnsAvailable} / 50)
            </div>
          )}
          <div style={{ display: 'flex', gap: '0.75rem', justifyContent: 'center' }}>
            <SectorumButton
              variant="primary"
              disabled={!canAccept}
              loading={inProgress}
              onClick={startAdventure}
            >
              ACCEPT
            </SectorumButton>
            <SectorumButton variant="secondary" onClick={close}>
              CLOSE
            </SectorumButton>
          </div>
        </div>
      ) : (
        <div style={{ textAlign: 'center' }}>

          <div
            className="font-mono text-bright text-sm"
            style={{ whiteSpace: 'pre-wrap', lineHeight: 1.6, marginBottom: '1.5rem' }}
          >
            {resultText}
          </div>
          <div
            className="font-mono text-muted text-xs"
            style={{ marginBottom: '1.5rem' }}
          >
            50 TURNS USED • 100 XP EARNED • TURNS REMAINING: {player?.turnsLeft ?? 0}
          </div>
          <div style={{ display: 'flex', justifyContent: 'center' }}>
            <SectorumButton variant="secondary" onClick={close}>
              CLOSE
            </SectorumButton>
          </div>
        </div>
      )}
    </SectorumModal>
  );
}
