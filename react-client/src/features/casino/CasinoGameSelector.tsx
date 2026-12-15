import React from 'react';
import { useCasinoStore, CASINO_GAMES, type CasinoGameKey } from '../../stores/useCasinoStore';

interface CasinoGameSelectorProps {
  onGoToBank: () => void;
}

const GAME_IMAGES: Record<CasinoGameKey, string> = {
  korvasvault: '/assets/images/casino/korvasvault.png',
  zygonsgambit: '/assets/images/casino/zygonsgambit.png',
  driftracer: '/assets/images/casino/driftracer.png',
  blorkflorkscimitars: '/assets/images/casino/blorkflorkscimitars.png',
  zetronawheel: '/assets/images/casino/zetronawheel.png',
  procyon: '/assets/images/casino/procyon.png',
};

export const CasinoGameSelector: React.FC<CasinoGameSelectorProps> = ({ onGoToBank: _onGoToBank }) => {
  const selectGame = useCasinoStore(s => s.selectGame);

  return (
    <div className="casino-selector">
      <h3 className="casino-selector-title">THE HARD LUCK CASINO</h3>
      <p className="casino-selector-subtitle">CHOOSE YOUR GAME</p>
      
      <div className="casino-game-grid">
        {CASINO_GAMES.map(game => (
          <button
            key={game.key}
            className="casino-game-tile"
            onClick={() => selectGame(game.key)}
          >
            <div className="casino-tile-image-wrap">
              <img
                src={GAME_IMAGES[game.key]}
                alt={game.name}
                className="casino-tile-image"
                onError={(e) => {
                  (e.currentTarget as HTMLElement).style.display = 'none';
                }}
              />
            </div>
            <span className="casino-tile-name">{game.name}</span>
            <span className="casino-tile-desc">{game.description}</span>
          </button>
        ))}
      </div>
    </div>
  );
};

