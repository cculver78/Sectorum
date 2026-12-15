import React, { useCallback, useEffect, useState } from 'react';
import { useGalaxyStore, usePlayerStore, useSectorStore, useSessionStore } from '../../../state/stores';
import { currentShipFor, Bounty, Player } from '../../../models';
import { SectorumApiError, sectorumApi } from '../../../api/client';
import { ProtocolCodes, isSuccessResponse } from '../../../api/protocolCodes';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { PveContractBoardView } from '../PveContractBoardView';

export function messageForGrantCommissionResult(result: string): string {
  switch (result) {
    case ProtocolCodes.GRANTCOMMISSION_NO_PLAYER:
      return 'Commission denied: the server could not load your player. Try re-entering the galaxy.';
    case ProtocolCodes.GRANTCOMMISSION_NO_SHIP:
      return 'Commission denied: no current ship is recorded. Switch ships or dock again.';
    case ProtocolCodes.GRANTCOMMISSION_NO_SECTOR:
      return 'Commission denied: the server could not load your current sector.';
    case ProtocolCodes.GRANTCOMMISSION_NOT_DOCKED:
      return 'Commission denied: the server does not see you docked here. Leave port and dock again.';
    case ProtocolCodes.GRANTCOMMISSION_NOT_STARDOCK:
      return 'Commission denied: Imperial commissions are granted only at Stardock.';
    case ProtocolCodes.GRANTCOMMISSION_LOW_ALIGNMENT:
      return 'Commission denied: your alignment is below 500.';
    case ProtocolCodes.SESSION_EXPIRED:
      return 'Commission denied: your session expired. Please log in again.';
    case ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE:
      return 'Commission denied: no server connection.';
    case ProtocolCodes.FAILURE:
      return 'Commission denied: the server reported a failure.';
    default:
      return `Commission denied: unexpected response (${result}).`;
  }
}

export const PolicePanel: React.FC = () => {
  const player = usePlayerStore((state) => state.player);
  const sector = useSectorStore((state) => state.sector);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const galaxy = useGalaxyStore((state) => state.galaxies.find((entry) => entry.galaxyID === state.activeGalaxyId));
  const [bounties, setBounties] = useState<Bounty[]>([]);
  const [loading, setLoading] = useState(false);
  const [working, setWorking] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [commissionWorking, setCommissionWorking] = useState(false);
  const [commissionMessage, setCommissionMessage] = useState<string | null>(null);
  const [playerList, setPlayerList] = useState<Player[]>([]);
  const [contractBoardOpen, setContractBoardOpen] = useState(false);

  // Post Bounty Form State
  const [targetName, setTargetName] = useState('');
  const [reward, setReward] = useState<number | ''>('');
  const [jobDetails, setJobDetails] = useState('');
  const galaxyId = player?.galaxyID;
  const pveContractsAvailable = Boolean(
    galaxy
      && !galaxy.pvpEnabled
      && Number(galaxy.properties?.pveThreatLevel ?? 0) > 0,
  );

  const loadBounties = useCallback(async () => {
    if (!galaxyId) return;
    setLoading(true);
    try {
      const [res, playersRes] = await Promise.all([
        sectorumApi.port.getActiveBounties(galaxyId, false, false),
        sectorumApi.getPlayerList(galaxyId)
      ]);
      if (res && res !== 'failure') {
        setBounties(JSON.parse(res));
      }
      if (playersRes) {
        setPlayerList(playersRes);
      }
    } catch (e: any) {
      console.error('Failed to load bounties or players', e);
    } finally {
      setLoading(false);
    }
  }, [galaxyId]);

  useEffect(() => {
    void loadBounties();
  }, [loadBounties]);

  if (!player || !sector || !sector.hasPort) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const commissionMessageIsSuccess = Boolean(
    commissionMessage
      && (commissionMessage.startsWith('Commission granted') || commissionMessage.startsWith('You are already')),
  );

  const handlePostBounty = async () => {
    const r = Number(reward);
    if (!targetName || !r || r <= 0 || !jobDetails) return;

    if (r > player.bankCredits) {
      setMessage('Not enough credits in bank to post this bounty. Bounties are paid from Beetleguse Savings.');
      return;
    }

    // Resolve partial player name against the loaded playerList
    const lowerInput = targetName.trim().toLowerCase();
    const exactMatch = playerList.find(p => p.playerName.toLowerCase() === lowerInput);
    const partialMatches = playerList.filter(p => p.playerName.toLowerCase().includes(lowerInput));
    
    let resolvedName = targetName.trim();
    if (exactMatch) {
      resolvedName = exactMatch.playerName;
    } else if (partialMatches.length === 1) {
      resolvedName = partialMatches[0].playerName;
    } else if (partialMatches.length > 1) {
      setMessage(`Multiple commanders match "${targetName.trim()}". Please be more specific.`);
      return;
    }

    setWorking(true);
    setMessage(null);
    try {
      const result = await sectorumApi.port.postBounty(
        player.galaxyID,
        ship.shipID,
        sector.sectorNumber,
        1, // BOUNTY_SOURCE_POLICE
        2, // BOUNTY_TYPE_POD_OR_KILL
        r,
        resolvedName,
        30, // expire in 30 days
        jobDetails,
        sessionGuid
      );
      if (result === 'success') {
        setMessage('Bounty successfully posted.');
        setTargetName('');
        setReward('');
        setJobDetails('');
        await usePlayerStore.getState().load(player.galaxyID);
        void loadBounties();
      } else {
        setMessage(`Bounty post failed: ${result}`);
      }
    } catch (e: any) {
      setMessage(`Error: ${e.message}`);
    } finally {
      setWorking(false);
    }
  };

  const handleClaim = async (bountyId: number) => {
    setWorking(true);
    setMessage(null);
    try {
      const result = await sectorumApi.port.claimBounty(player.galaxyID, bountyId);
      if (result === 'success') {
        setMessage('Bounty claimed successfully! Credits deposited into your bank.');
        await usePlayerStore.getState().load(player.galaxyID);
        void loadBounties();
      } else {
        setMessage(`Failed to claim bounty: ${result}`);
      }
    } catch (e: any) {
      setMessage(`Error: ${e.message}`);
    } finally {
      setWorking(false);
    }
  };

  const handleWithdraw = async (bountyId: number) => {
    setWorking(true);
    setMessage(null);
    try {
      const result = await sectorumApi.port.withdrawBounty(player.galaxyID, bountyId);
      if (result === 'success') {
        setMessage('Bounty withdrawn. Credits returned to your bank.');
        await usePlayerStore.getState().load(player.galaxyID);
        void loadBounties();
      } else {
        setMessage(`Failed to withdraw bounty: ${result}`);
      }
    } catch (e: any) {
      setMessage(`Error: ${e.message}`);
    } finally {
      setWorking(false);
    }
  };

  const handleCommission = async () => {
    if (player.commissioned) {
      setCommissionMessage('You are already a commissioned officer.');
      return;
    }
    if (player.alignment < 500) {
      setCommissionMessage('The Command Marshal requires at least 500 alignment before considering your application.');
      return;
    }

    setCommissionWorking(true);
    setCommissionMessage(null);
    try {
      const result = await sectorumApi.port.grantCommission(player.galaxyID, sessionGuid);
      if (isSuccessResponse(result)) {
        await usePlayerStore.getState().load(player.galaxyID);
        setCommissionMessage('Commission granted. Your alignment has been raised to at least 1,000.');
      } else {
        setCommissionMessage(messageForGrantCommissionResult(result));
      }
    } catch (error: unknown) {
      const code = error instanceof SectorumApiError ? error.code : undefined;
      if (code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      setCommissionMessage(code ? messageForGrantCommissionResult(code) : error instanceof Error ? error.message : 'Commission request failed.');
    } finally {
      setCommissionWorking(false);
    }
  };

  return (
    <div>
      {pveContractsAvailable && (
        <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: '1rem' }}>
          <SectorumButton
            variant={contractBoardOpen ? 'primary' : 'secondary'}
            onClick={() => setContractBoardOpen((open) => !open)}
          >
            PVE CONTRACTS
          </SectorumButton>
        </div>
      )}

      {contractBoardOpen ? (
        <PveContractBoardView onClose={() => setContractBoardOpen(false)} />
      ) : (
      <>
      <div className="sectorum-stardock-card" style={{ marginBottom: '1rem' }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '1rem' }}>
          <div>
            <h5>Imperial Commission</h5>
            <p style={{ marginBottom: '0.75rem' }}>
              Apply for Imperial officer status at the Command Marshal. Commission is required for the Imperial Sovereign.
            </p>
          </div>
          <span style={{ color: player.commissioned ? '#4CAF50' : '#79e6ff', fontSize: '0.8rem', fontFamily: 'monospace', whiteSpace: 'nowrap' }}>
            {player.commissioned ? 'COMMISSIONED OFFICER' : `ALIGNMENT: ${player.alignment.toLocaleString()}`}
          </span>
        </div>
        {!player.commissioned && player.alignment < 500 && (
          <p style={{ color: '#e5b868', fontSize: '0.85rem', marginBottom: '0.75rem' }}>
            You need 500 alignment before the Command Marshal will consider the application.
          </p>
        )}
        {commissionMessage && (
          <p style={{ marginBottom: '0.75rem', color: commissionMessageIsSuccess ? '#4CAF50' : '#ff5555', fontSize: '0.85rem' }}>
            {commissionMessage}
          </p>
        )}
        <SectorumButton
          variant={player.commissioned ? 'secondary' : 'primary'}
          onClick={() => void handleCommission()}
          loading={commissionWorking}
          disabled={commissionWorking || Boolean(player.commissioned) || player.alignment < 500}
          title={player.commissioned ? 'You are already commissioned.' : player.alignment < 500 ? 'Requires 500 alignment.' : 'Apply for Imperial commission.'}
        >
          {player.commissioned ? 'COMMISSIONED OFFICER' : 'APPLY FOR COMMISSION'}
        </SectorumButton>
      </div>
      <div className="sectorum-stardock-grid sectorum-stardock-grid-two">
      
      {/* Column 1: Active Bounties */}
      <div className="sectorum-stardock-card">
        <h5>Imperial Police HQ</h5>
        <p style={{ marginBottom: '1rem' }}>Active bounties posted in Imperial space. Fulfill the job details to claim the reward.</p>

        {message && (
          <p style={{ marginBottom: '1rem', color: message.includes('success') ? '#4CAF50' : '#ff5555', fontSize: '0.85rem' }}>
            {message}
          </p>
        )}

        {loading && <p>Loading active bounties...</p>}
        {!loading && bounties.length === 0 && <p style={{ color: '#888' }}>No active bounties at this time.</p>}
        
        {!loading && bounties.length > 0 && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem', marginBottom: '1rem' }}>
            {bounties.map((b) => (
              <div key={b.bountyID} style={{ background: 'rgba(0,0,0,0.3)', padding: '0.75rem', borderRadius: '4px', border: '1px solid #333' }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '0.5rem' }}>
                  <strong style={{ color: '#ff5555' }}>WANTED: {b.targetName}</strong>
                  <strong style={{ color: '#4CAF50' }}>{b.reward.toLocaleString()} cr</strong>
                </div>
                <p style={{ fontSize: '0.85rem', color: '#ccc', marginBottom: '0.5rem' }}>{b.details}</p>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', fontSize: '0.75rem', color: '#888' }}>
                  <span>Posted by: {b.offeringPlayerName || 'Anonymous'}</span>
                  
                  {b.offeringPlayerID === player.playerID && !b.completed && (
                    <SectorumButton size="sm" onClick={() => handleWithdraw(b.bountyID)} disabled={working}>Withdraw</SectorumButton>
                  )}
                  {b.completed && b.rewardReservedForPlayerID === player.playerID && (
                    <SectorumButton size="sm" variant="primary" onClick={() => handleClaim(b.bountyID)} disabled={working}>Claim Reward</SectorumButton>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      {/* Column 2: Post New Bounty */}
      <div className="sectorum-stardock-card">
        <h5>Post New Bounty</h5>
        <p style={{ fontSize: '0.85rem', color: '#aaa', marginBottom: '1rem' }}>
          Post a bounty for the pod or kill of another player. Reward is held in escrow from your Beetleguse Savings account.
        </p>

        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
          <datalist id="player-names-list">
            {playerList.map(p => (
              <option key={p.playerID} value={p.playerName} />
            ))}
          </datalist>
          <input
            type="text"
            className="sectorum-form-control"
            placeholder="Target Name"
            list="player-names-list"
            value={targetName}
            onChange={(e) => setTargetName(e.target.value)}
            disabled={working}
          />
          <input
            type="number"
            className="sectorum-form-control"
            placeholder="Reward Amount"
            value={reward}
            min={1}
            onChange={(e) => setReward(Number(e.target.value) || '')}
            disabled={working}
          />
          <textarea
            className="sectorum-form-control"
            placeholder="Job Details / Instructions"
            value={jobDetails}
            onChange={(e) => setJobDetails(e.target.value)}
            disabled={working}
            style={{ height: '80px', resize: 'vertical' }}
          />
          <SectorumButton
            variant="danger"
            onClick={handlePostBounty}
            disabled={working || !targetName || !reward || !jobDetails || Number(reward) <= 0}
          >
            {working ? 'Processing...' : 'Post Bounty'}
          </SectorumButton>
        </div>
      </div>
      </div>
      </>
      )}
    </div>
  );
};
