import React, { useState } from 'react';
import { Ship } from '../../models';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton as Button } from '../../components/ui/SectorumButton';

interface AttackConfigModalProps {
  ship: Ship;
  maxFightersAvailable: number;
  maxFightersPerAttack: number;
  raidCooldownSecondsRemaining: number;
  onAttack: (fighters: number) => void;
  onRaid: () => void;
  onClose: () => void;
}

export function clampFighterAmount(value: number, maximum: number, minimum = 0): number {
  if (!Number.isFinite(value)) return 0;
  const safeMaximum = Math.max(0, Math.floor(maximum));
  const safeMinimum = Math.max(0, Math.min(safeMaximum, Math.floor(minimum)));
  return Math.min(safeMaximum, Math.max(safeMinimum, Math.floor(value)));
}

export const AttackConfigModal: React.FC<AttackConfigModalProps> = ({
  ship,
  maxFightersAvailable,
  maxFightersPerAttack,
  raidCooldownSecondsRemaining,
  onAttack,
  onRaid,
  onClose,
}) => {
  const defaultFighters = clampFighterAmount(Math.min(maxFightersAvailable, maxFightersPerAttack), Number.MAX_SAFE_INTEGER);
  const minFighters = defaultFighters > 0 ? 1 : 0;
  const [fighters, setFighters] = useState<number>(defaultFighters);
  const [fighterInput, setFighterInput] = useState<string>(String(defaultFighters));

  const setFighterAmount = (value: number) => {
    const next = clampFighterAmount(value, defaultFighters, minFighters);
    setFighters(next);
    setFighterInput(String(next));
  };

  const applyFighterInput = (value: string) => {
    setFighterInput(value);
    if (value === '') {
      setFighters(0);
      return;
    }

    const parsed = Number(value);
    if (Number.isFinite(parsed)) {
      const next = clampFighterAmount(parsed, defaultFighters, 0);
      setFighters(next);
      if (parsed !== next) setFighterInput(String(next));
    }
  };

  const handleSliderChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setFighterAmount(Number(e.target.value));
  };

  const handleInputChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    applyFighterInput(e.target.value.replace(/[^0-9]/g, ''));
  };

  const handleInputBlur = () => {
    const next = clampFighterAmount(fighters, defaultFighters, minFighters);
    setFighters(next);
    setFighterInput(String(next));
  };

  const handleKeypadClick = (key: string) => {
    if (key === 'C') {
      applyFighterInput('');
      return;
    }

    if (key === 'DEL') {
      applyFighterInput(fighterInput.slice(0, -1));
      return;
    }

    const maxDigits = String(defaultFighters).length;
    if (fighterInput.length < maxDigits) {
      applyFighterInput(`${fighterInput}${key}`);
    }
  };

  const noFightersAvailable = defaultFighters === 0;

  return (
    <SectorumModal isOpen={true} title={`ATTACK PROTOCOLS - ${ship.shipName.toUpperCase()}`} onClose={onClose} maxWidth="500px">
      <div style={{ display: 'flex', flexDirection: 'column', gap: '1.5rem', color: 'rgba(42,246,255,0.8)' }}>
        
        <div>
          <div style={{ fontSize: '0.875rem', fontWeight: 'bold', marginBottom: '0.5rem', letterSpacing: '0.1em' }}>FIGHTERS TO DEPLOY: {fighters.toLocaleString()}</div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.75rem', marginBottom: '0.75rem' }}>
            <label htmlFor="attack-fighter-count" style={{ fontSize: '0.75rem', textTransform: 'uppercase', whiteSpace: 'nowrap' }}>
              Exact amount
            </label>
            <input
              id="attack-fighter-count"
              aria-label="Exact fighters to deploy"
              type="number"
              inputMode="numeric"
              min={minFighters}
              max={defaultFighters}
              step={1}
              value={fighterInput}
              onChange={handleInputChange}
              onBlur={handleInputBlur}
              disabled={noFightersAvailable}
              className="sectorum-input"
              style={{ width: '7rem', textAlign: 'right' }}
            />
            <span style={{ fontSize: '0.75rem', opacity: 0.7 }}>{minFighters}–{defaultFighters.toLocaleString()}</span>
          </div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '1rem' }}>
            <Button variant="ghost" onClick={() => setFighterAmount(minFighters)} disabled={noFightersAvailable}>MIN</Button>
            <input 
              type="range" 
              min={minFighters}
              max={defaultFighters} 
              value={fighters} 
              onChange={handleSliderChange}
              style={{ flex: 1, accentColor: 'rgba(42,246,255,1)' }}
              disabled={noFightersAvailable}
            />
            <Button variant="ghost" onClick={() => setFighterAmount(defaultFighters)} disabled={noFightersAvailable}>MAX</Button>
          </div>
          <div
            aria-label="Fighter amount keypad"
            style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: '0.35rem', marginTop: '0.75rem' }}
          >
            {['1', '2', '3', '4', '5', '6', '7', '8', '9', 'C', '0', 'DEL'].map((key) => (
              <Button
                key={key}
                type="button"
                variant="secondary"
                size="sm"
                onClick={() => handleKeypadClick(key)}
                disabled={noFightersAvailable}
                aria-label={key === 'C' ? 'Clear fighter amount' : key === 'DEL' ? 'Delete last fighter digit' : `Enter fighter digit ${key}`}
              >
                {key}
              </Button>
            ))}
          </div>
          <div style={{ fontSize: '0.7rem', opacity: 0.6, marginTop: '0.5rem' }}>
            Note: Fighters are only deployed during a full ATTACK, not during a RAID.
          </div>
        </div>

        <div style={{ display: 'flex', gap: '1rem', justifyContent: 'center', marginTop: '1rem' }}>
          <Button 
            variant="danger" 
            onClick={() => onAttack(fighters)}
            disabled={noFightersAvailable || fighters < minFighters}
          >
            ATTACK
          </Button>

          <Button 
            variant="secondary" 
            onClick={onRaid}
            disabled={raidCooldownSecondsRemaining > 0}
          >
            {raidCooldownSecondsRemaining > 0 ? `RAID (COOLDOWN: ${raidCooldownSecondsRemaining}s)` : 'RAID'}
          </Button>
          
          <Button variant="ghost" onClick={onClose}>CANCEL</Button>
        </div>

      </div>
    </SectorumModal>
  );
};
