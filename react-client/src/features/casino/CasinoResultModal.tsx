import React from 'react';
import { useCasinoStore } from '../../stores/useCasinoStore';
import { SectorumButton } from '../../components/ui/SectorumButton';

export const CasinoResultModal: React.FC = () => {
  const lastResult = useCasinoStore(s => s.lastResult);
  const quitToSelector = useCasinoStore(s => s.quitToSelector);
  const selectGame = useCasinoStore(s => s.selectGame);

  if (!lastResult) return null;

  let outcomeClass = '';
  let outcomeText = '';

  if (lastResult.outcome === 'win') {
    outcomeClass = 'casino-result-win';
    outcomeText = lastResult.customText || `WON $${lastResult.creditsWon.toLocaleString()}`;
  } else if (lastResult.outcome === 'tie') {
    outcomeClass = 'casino-result-tie';
    outcomeText = lastResult.customText || 'TIE — WAGER REFUNDED';
  } else {
    outcomeClass = 'casino-result-loss';
    outcomeText = lastResult.customText || 'LOST';
  }

  return (
    <div className="casino-result-inline" style={{ marginTop: '1rem' }}>
      <p className={`casino-status-text ${outcomeClass}`} style={{ textAlign: 'center', fontSize: '1.25rem', marginBottom: '1rem', fontWeight: 'bold' }}>
        {outcomeText}
      </p>
      <div className="casino-action-buttons">
        <SectorumButton
          size="sm"
          variant="primary"
          onClick={() => selectGame(lastResult.game)}
        >
          PLAY AGAIN
        </SectorumButton>
        <SectorumButton size="sm" variant="secondary" onClick={quitToSelector}>
          EXIT CASINO
        </SectorumButton>
      </div>
    </div>
  );
};
