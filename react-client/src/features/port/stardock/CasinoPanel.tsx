import React, { useState } from 'react';
import { usePlayerStore, useGalaxyStore, useSessionStore } from '../../../state/stores';
import { currentShipFor } from '../../../models';
import { sectorumApi } from '../../../api/client';
import { ProtocolCodes } from '../../../api/protocolCodes';
import { SectorumButton } from '../../../components/ui/SectorumButton';

export interface CasinoPanelProps {
  onGoToBank: () => void;
}

export const CasinoPanel: React.FC<CasinoPanelProps> = ({ onGoToBank }) => {
  const player = usePlayerStore((state) => state.player);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const activeGalaxyId = useGalaxyStore((state) => state.activeGalaxyId);
  const galaxies = useGalaxyStore((state) => state.galaxies);
  const galaxy = galaxies.find((g) => g.galaxyID === activeGalaxyId);

  const [working, setWorking] = useState(false);
  const [message, setMessage] = useState<string | null>(null);

  // States for prompts
  const [actionPrompt, setActionPrompt] = useState<'take' | 'repay' | null>(null);
  const [amount, setAmount] = useState<number | ''>('');

  if (!player) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const casinoInterestRate = Number(galaxy?.properties?.['casinoInterestRate'] || 0);
  const immediateInterestRate = casinoInterestRate * 3;

  const handleAction = async (action: 'take' | 'repay') => {
    const val = Number(amount);
    if (!val || val <= 0) return;

    if (action === 'repay' && val > ship.credits) {
      setMessage('Not enough credits on ship to repay that amount.');
      return;
    }

    setWorking(true);
    setMessage(null);
    try {
      let result;
      if (action === 'take') {
        result = await sectorumApi.port.takeLoan(player.galaxyID, val, sessionGuid);
      } else {
        result = await sectorumApi.port.repayLoan(player.galaxyID, val, sessionGuid);
      }

      if (result === ProtocolCodes.SUCCESS) {
        setMessage(`Successfully ${action === 'take' ? 'took' : 'repaid'} a loan of $${val.toLocaleString()}.`);
        setAmount('');
        setActionPrompt(null);
        await usePlayerStore.getState().load(player.galaxyID);
      } else {
        setMessage(`Transaction failed: ${result}`);
      }
    } catch (e: any) {
      setMessage(`Error: ${e.message}`);
    } finally {
      setWorking(false);
    }
  };

  return (
    <div className="sectorum-stardock-grid sectorum-stardock-grid-two">
      <div className="sectorum-stardock-card">
        <h5 style={{ textAlign: 'center', marginBottom: '1rem', color: '#79e6ff', letterSpacing: '0.1em' }}>
          CREDITS: ${ship.credits.toLocaleString()} / LOANS: ${player.outstandingLoanBalance.toLocaleString()}
        </h5>
        
        <p style={{ textAlign: 'center', marginBottom: '1.5rem', lineHeight: '1.6' }}>
          Need more money? Why not try the bank?<br />
          Or even better, how about a 'friendly' house loan?
        </p>

        <p style={{ textAlign: 'center', marginBottom: '2rem', fontStyle: 'italic', color: '#9aafc2' }}>
          Interest rate: {casinoInterestRate > 0 ? `${casinoInterestRate}%` : 'Fuggedaboutit'}
        </p>

        <div style={{ display: 'flex', justifyContent: 'center', gap: '1rem', flexWrap: 'wrap' }}>
          <SectorumButton size="sm" variant="secondary" onClick={onGoToBank}>
            BANK
          </SectorumButton>
          <SectorumButton size="sm" variant="primary" onClick={() => setActionPrompt('take')}>
            TAKE LOAN
          </SectorumButton>
          {player.outstandingLoanBalance > 0 && (
            <SectorumButton size="sm" variant="secondary" onClick={() => setActionPrompt('repay')}>
              REPAY LOAN
            </SectorumButton>
          )}
        </div>

        {message && (
          <p style={{ marginTop: '1.5rem', textAlign: 'center', color: message.includes('Success') ? '#4CAF50' : '#ff5555', fontSize: '0.85rem' }}>
            {message}
          </p>
        )}
      </div>

      {actionPrompt !== null && (
        <div className="sectorum-stardock-card">
          <div style={{ marginTop: '1rem', background: 'var(--sectorum-surface-input)', padding: '1rem', borderRadius: '5px' }}>
            {actionPrompt === 'take' && casinoInterestRate > 0 && (
              <div style={{ textAlign: 'center', marginBottom: '1rem' }}>
                <strong style={{ color: '#ffcc00' }}>CONFIRM</strong>
                <p>You will be in debt to the casino!</p>
                <p>{immediateInterestRate.toFixed(1)}% immediately. {casinoInterestRate.toFixed(1)}% every day thereafter.</p>
              </div>
            )}
            
            <div style={{ display: 'flex', gap: '0.5rem', marginBottom: '1rem' }}>
              {actionPrompt === 'repay' && (
                <SectorumButton
                  size="sm"
                  variant="secondary"
                  onClick={() => setAmount(Math.min(ship.credits, player.outstandingLoanBalance))}
                  disabled={working}
                  style={{ whiteSpace: 'nowrap' }}
                >
                  MAX
                </SectorumButton>
              )}
              <input
                type="number"
                className="sectorum-form-control sectorum-stardock-quantity"
                value={amount}
                placeholder={`Amount to ${actionPrompt}`}
                min={1}
                max={actionPrompt === 'repay' ? Math.min(ship.credits, player.outstandingLoanBalance) : undefined}
                onChange={(e) => setAmount(Number(e.target.value) || '')}
                disabled={working}
                style={{ flex: 1 }}
              />
            </div>
            <div style={{ display: 'flex', justifyContent: 'center', gap: '0.5rem' }}>
              <SectorumButton
                size="sm"
                variant="primary"
                onClick={() => handleAction(actionPrompt)}
                disabled={working || !amount || Number(amount) <= 0}
              >
                YES
              </SectorumButton>
              <SectorumButton
                size="sm"
                variant="secondary"
                onClick={() => {
                  setActionPrompt(null);
                  setAmount('');
                  setMessage(null);
                }}
                disabled={working}
              >
                NO
              </SectorumButton>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
