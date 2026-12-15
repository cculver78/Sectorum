import React, { useState } from 'react';
import { useCasinoStore } from '../../../stores/useCasinoStore';

type Choice = 'BLORK' | 'FLORK' | 'SCIMITARS';

const CHOICE_ASSETS: Record<Choice, { name: string; img: string; title: string }> = {
  BLORK: {
    name: 'Blork',
    img: '/assets/images/casino/bfs/Blork.png',
    title: 'Blork (Crushes Scimitars)',
  },
  FLORK: {
    name: 'Flork',
    img: '/assets/images/casino/bfs/Flork.png',
    title: 'Flork (Outsmarts Blork)',
  },
  SCIMITARS: {
    name: 'Scimitars',
    img: '/assets/images/casino/bfs/Scimitars.png',
    title: 'Scimitars (Slices Flork)',
  },
};

/**
 * Blork Flork Scimitars — rock-paper-scissors variant with high-res artwork.
 */
export const BlorkFlorkScimitarsGame: React.FC = () => {
  const sendCommand = useCasinoStore(s => s.sendCommand);
  const settleGame = useCasinoStore(s => s.settleGame);
  const loading = useCasinoStore(s => s.loading);
  const error = useCasinoStore(s => s.error);

  const [playerChoice, setPlayerChoice] = useState<Choice | null>(null);
  const [dealerChoice, setDealerChoice] = useState<Choice | null>(null);
  const [outcome, setOutcome] = useState<string | null>(null);
  const [payoutAmount, setPayoutAmount] = useState(0);
  const [revealing, setRevealing] = useState(false);
  const [showHelp, setShowHelp] = useState(false);

  const handlePick = async (choice: Choice) => {
    setRevealing(true);
    const result = await sendCommand(`PICK:${choice}`);
    if (!result) {
      setRevealing(false);
      return;
    }

    // RESULT|playerChoice|dealerChoice|outcome|payout
    const parts = result.split('|');
    if (parts[0] === 'RESULT') {
      const pc = parts[1].toUpperCase() as Choice;
      const dc = parts[2].toUpperCase() as Choice;
      const oc = parts[3]; // WIN, LOSS, TIE
      const po = parseInt(parts[4]) || 0;

      setPlayerChoice(pc);

      // Delay dealer reveal for dramatic effect
      await new Promise(r => setTimeout(r, 600));
      setDealerChoice(dc);

      await new Promise(r => setTimeout(r, 400));
      setOutcome(oc);
      setPayoutAmount(po);
      setRevealing(false);

      // Let the player see the face-off result before the game-over overlay
      await new Promise(r => setTimeout(r, 1500));
      await settleGame(po);
    }
  };

  return (
    <div className="casino-game bfs-game">
      {/* Choice display / Face-off */}
      {(playerChoice || dealerChoice) && (
        <div className="bfs-reveal">
          <div className="bfs-reveal-side">
            <span className="bfs-reveal-label">YOU CHOSE</span>
            <div className="bfs-reveal-card">
              {playerChoice ? (
                <img
                  src={CHOICE_ASSETS[playerChoice].img}
                  alt={CHOICE_ASSETS[playerChoice].name}
                  className="bfs-reveal-img"
                />
              ) : (
                <span className="bfs-placeholder">?</span>
              )}
            </div>
            <span className="bfs-reveal-name">{playerChoice ? CHOICE_ASSETS[playerChoice].name : '...'}</span>
          </div>

          <span className="bfs-vs">VS</span>

          <div className="bfs-reveal-side">
            <span className="bfs-reveal-label">DEALER CHOSE</span>
            <div className="bfs-reveal-card">
              {dealerChoice ? (
                <img
                  src={CHOICE_ASSETS[dealerChoice].img}
                  alt={CHOICE_ASSETS[dealerChoice].name}
                  className="bfs-reveal-img"
                />
              ) : (
                <span className="bfs-placeholder">?</span>
              )}
            </div>
            <span className="bfs-reveal-name">{dealerChoice ? CHOICE_ASSETS[dealerChoice].name : '...'}</span>
          </div>
        </div>
      )}

      {/* Outcome */}
      {outcome && (
        <p className={`casino-status-text casino-status-${outcome === 'WIN' ? 'win' : outcome === 'TIE' ? 'tie' : 'loss'}`}>
          {outcome === 'WIN' && `YOU WIN $${payoutAmount.toLocaleString()}! (2.5x PAYOUT)`}
          {outcome === 'LOSS' && 'DEALER WINS!'}
          {outcome === 'TIE' && 'TIE — WAGER REFUNDED'}
        </p>
      )}

      {error && <p className="casino-error">{error}</p>}

      {/* Choice buttons (hidden after pick) */}
      {!playerChoice && (
        <div className="bfs-choices">
          {(['BLORK', 'FLORK', 'SCIMITARS'] as Choice[]).map(choice => {
            const asset = CHOICE_ASSETS[choice];
            return (
              <button
                key={choice}
                className="bfs-choice-btn"
                onClick={() => handlePick(choice)}
                disabled={loading || revealing}
                title={asset.title}
              >
                <div className="bfs-choice-img-wrap">
                  <img
                    src={asset.img}
                    alt={asset.name}
                    className="bfs-choice-img"
                  />
                </div>
                <span className="bfs-choice-label">{asset.name}</span>
              </button>
            );
          })}
        </div>
      )}

      <button className="casino-help-toggle" onClick={() => setShowHelp(!showHelp)}>
        {showHelp ? 'HIDE RULES' : 'HOW TO PLAY'}
      </button>
      {showHelp && (
        <div className="casino-help-box">
          <p>Pick Blork, Flork, or Scimitars.</p>
          <p><strong>Blork</strong> beats Scimitars.</p>
          <p><strong>Scimitars</strong> beats Flork.</p>
          <p><strong>Flork</strong> beats Blork.</p>
          <p>Win pays 2.5× your wager. Tie refunds wager.</p>
        </div>
      )}
    </div>
  );
};
