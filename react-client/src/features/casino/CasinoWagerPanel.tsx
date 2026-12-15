import React, { useState } from 'react';
import { useCasinoStore, CASINO_GAMES } from '../../stores/useCasinoStore';
import { usePlayerStore } from '../../state/stores';
import { currentShipFor } from '../../models';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { CASINO_WAGER_LIMITS, getEffectiveMaxWager } from './casinoConfig';

export const CasinoWagerPanel: React.FC = () => {
  const activeGame = useCasinoStore(s => s.activeGame);
  const startGame = useCasinoStore(s => s.startGame);
  const startPractice = useCasinoStore(s => s.startPractice);
  const quitToSelector = useCasinoStore(s => s.quitToSelector);
  const loading = useCasinoStore(s => s.loading);
  const error = useCasinoStore(s => s.error);

  const player = usePlayerStore(s => s.player);
  const ship = player ? currentShipFor(player) : null;

  const [amount, setAmount] = useState<number | ''>(100);

  if (!activeGame || !ship) return null;

  const meta = CASINO_GAMES.find(g => g.key === activeGame);
  const limits = CASINO_WAGER_LIMITS[activeGame];
  const maxWager = getEffectiveMaxWager(activeGame, ship.credits);
  const minWager = limits?.min || 100;

  const handleConfirm = async () => {
    const val = Number(amount);
    if (val < minWager || val > maxWager) return;
    await startGame(val);
  };

  if (meta?.practiceOnly) {
    return (
      <div className="casino-wager-panel">
        <h3 className="casino-wager-title">{meta.name}</h3>
        <p className="casino-wager-subtitle">PRACTICE MODE ONLY</p>
        <div className="casino-practice-section">
          <p>Wagering is temporarily disabled while Procyon gameplay is being tested.</p>
          <SectorumButton size="sm" variant="primary" onClick={startPractice} disabled={loading}>
            START PRACTICE GAME
          </SectorumButton>
          <SectorumButton size="sm" variant="secondary" onClick={quitToSelector} disabled={loading}>
            CANCEL
          </SectorumButton>
        </div>
      </div>
    );
  }

  return (
    <div className="casino-wager-panel">
      <h3 className="casino-wager-title">{meta?.name || 'Casino'}</h3>
      <p className="casino-wager-subtitle">ENTER YOUR WAGER</p>

      <div className="casino-wager-credits">
        Available: ${ship.credits.toLocaleString()}
      </div>
      <div className="casino-wager-limit">
        MAX WAGER: ${limits.max.toLocaleString()}
      </div>

      <input
        type="number"
        className="sectorum-form-control casino-wager-input"
        value={amount}
        min={minWager}
        max={maxWager}
        onChange={e => setAmount(Number(e.target.value) || '')}
        disabled={loading}
        placeholder={`$${minWager.toLocaleString()} minimum`}
      />

      {error && (
        <p className="casino-error">{error}</p>
      )}

      <div className="casino-wager-buttons">
        <SectorumButton
          size="sm"
          variant="primary"
          onClick={handleConfirm}
          disabled={loading || !amount || Number(amount) < minWager || Number(amount) > maxWager}
        >
          {loading ? 'STARTING...' : 'PLACE WAGER'}
        </SectorumButton>
        <SectorumButton size="sm" variant="secondary" onClick={quitToSelector} disabled={loading}>
          CANCEL
        </SectorumButton>
      </div>

    </div>
  );
};
