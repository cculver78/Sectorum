import React, { useState } from 'react';
import { usePlayerStore, useSectorStore, useSessionStore } from '../../../state/stores';
import { currentShipFor } from '../../../models';
import { sectorumApi } from '../../../api/client';
import { ProtocolCodes } from '../../../api/protocolCodes';
import { SectorumButton } from '../../../components/ui/SectorumButton';

export const BankPanel: React.FC = () => {
  const player = usePlayerStore((state) => state.player);
  const sector = useSectorStore((state) => state.sector);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const [amount, setAmount] = useState<number | ''>('');
  const [working, setWorking] = useState(false);
  const [message, setMessage] = useState<string | null>(null);

  if (!player || !sector || !sector.hasPort) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const handleTransaction = async (action: 'deposit' | 'withdraw', overrideAmount?: number) => {
    const val = overrideAmount !== undefined ? overrideAmount : Number(amount);
    if (!val || val <= 0) return;

    if (action === 'deposit' && val > ship.credits) {
      setMessage('Not enough credits on ship.');
      return;
    }
    if (action === 'withdraw' && val > player.bankCredits) {
      setMessage('Not enough credits in bank.');
      return;
    }

    setWorking(true);
    setMessage(null);
    try {
      const result = await sectorumApi.port.transactWithBank(
        player.galaxyID,
        ship.shipID,
        sector.sectorNumber,
        sector.port!.portID,
        action,
        val,
        0,
        sessionGuid
      );
      if (result === ProtocolCodes.SUCCESS) {
        setMessage(`Successfully ${action === 'deposit' ? 'deposited' : 'withdrew'} ${val.toLocaleString()} credits.`);
        setAmount('');
        // Reload player/ship info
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
        <h5>Beetleguse Savings</h5>
        <p style={{ marginBottom: '1rem' }}>Welcome to the Intergalactic Bank. Secure your credits against pirate raids.</p>
        
        <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '0.5rem', color: '#4CAF50' }}>
          <span>Ship Credits:</span>
          <strong>{ship.credits.toLocaleString()}</strong>
        </div>
        <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '1.5rem', color: '#4CAF50' }}>
          <span>Bank Balance:</span>
          <strong>{player.bankCredits.toLocaleString()}</strong>
        </div>

        <div className="sectorum-stardock-actions" style={{ flexDirection: 'column', alignItems: 'stretch', gap: '0.5rem' }}>
          <input
            type="number"
            className="sectorum-form-control sectorum-stardock-quantity"
            value={amount}
            placeholder="Amount"
            min={1}
            onChange={(e) => setAmount(Number(e.target.value) || '')}
            disabled={working}
            style={{ width: '100%', marginBottom: '0.5rem' }}
          />
          <div style={{ display: 'flex', gap: '0.5rem' }}>
            <SectorumButton
              size="sm"
              variant="primary"
              onClick={() => handleTransaction('deposit')}
              disabled={working || !amount || Number(amount) <= 0 || Number(amount) > ship.credits}
              style={{ flex: 1 }}
            >
              Deposit
            </SectorumButton>
            <SectorumButton
              size="sm"
              variant="secondary"
              onClick={() => handleTransaction('withdraw')}
              disabled={working || !amount || Number(amount) <= 0 || Number(amount) > player.bankCredits}
              style={{ flex: 1 }}
            >
              Withdraw
            </SectorumButton>
          </div>
          <div style={{ display: 'flex', gap: '0.5rem' }}>
            <SectorumButton
              size="sm"
              variant="primary"
              onClick={() => handleTransaction('deposit', ship.credits)}
              disabled={working || ship.credits <= 0}
              style={{ flex: 1 }}
            >
              Deposit Max
            </SectorumButton>
            <SectorumButton
              size="sm"
              variant="secondary"
              onClick={() => handleTransaction('withdraw', player.bankCredits)}
              disabled={working || player.bankCredits <= 0}
              style={{ flex: 1 }}
            >
              Withdraw Max
            </SectorumButton>
          </div>
        </div>

        {message && (
          <p style={{ marginTop: '1rem', color: message.includes('Success') ? '#4CAF50' : '#ff5555', fontSize: '0.85rem' }}>
            {message}
          </p>
        )}
      </div>
    </div>
  );
};
