import React, { useState } from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { useNoticeStore } from '../../state/noticeStore';
import { useSessionStore, usePlayerStore, useGalaxyStore, useSectorStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { ProtocolCodes } from '../../api/protocolCodes';
import { TW_SEPARATOR } from '../../api/protocol';

export interface AdminDebugModalProps {
  isOpen: boolean;
  onClose: () => void;
}

/**
 * Admin debug menu for privileged users (chuck/mike + isAdmin).
 * All commands are server-side gated by IsPrivilegedAdmin regardless of
 * client-side visibility.
 */
export function AdminDebugModal({ isOpen, onClose }: AdminDebugModalProps) {
  const [working, setWorking] = useState(false);
  const [workingLabel, setWorkingLabel] = useState('');
  const [exturnLog, setExturnLog] = useState<string | null>(null);
  const [serverErrorLog, setServerErrorLog] = useState<any[] | null>(null);
  const [jumpSectorInput, setJumpSectorInput] = useState('');
  const [showJumpInput, setShowJumpInput] = useState(false);
  const [npcShipType, setNpcShipType] = useState<string | null>(null);
  const [inventoryItemKey, setInventoryItemKey] = useState('');
  const [showInventoryInput, setShowInventoryInput] = useState(false);
  const [assumeLoginId, setAssumeLoginId] = useState('');
  const [showAssumeInput, setShowAssumeInput] = useState(false);
  const [showPlanetTypePicker, setShowPlanetTypePicker] = useState(false);

  const sessionGuid = useSessionStore(s => s.sessionGuid);
  const user = useSessionStore(s => s.user);
  const player = usePlayerStore(s => s.player);
  const galaxyId = useGalaxyStore(s => s.activeGalaxyId);
  const planetClasses = usePlayerStore(s => s.planetClasses);

  // Double-gate: must be admin AND must be chuck or mike
  const isAuthorized = user?.isAdmin && user?.loginID &&
    ['chuck', 'mike'].includes(user.loginID.toLowerCase());

  if (!isAuthorized || !isOpen) return null;

  const shipId = player?.currentShipID ?? 0;
  const sectorNumber = player?.currentSectorNumber ?? 0;

  async function execDebugCommand(command: string, data = '', label = '') {
    if (working || !galaxyId) return;
    setWorking(true);
    setWorkingLabel(label || command.toUpperCase());
    try {
      const result = await sectorumApi.admin.executeDebugCommand(
        galaxyId, shipId, sectorNumber, command, data, sessionGuid,
      );
      if (result.startsWith('1')) {
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'DEBUG COMMAND',
          message: `${label || command.toUpperCase()} executed successfully.`,
        });
        // Reload player state to reflect changes
        await usePlayerStore.getState().load(galaxyId);
      } else {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DEBUG COMMAND FAILED',
          message: `${label || command.toUpperCase()} returned: ${result}`,
        });
      }
    } catch (err) {
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'DEBUG ERROR',
        message: err instanceof Error ? err.message : 'Command failed.',
      });
    } finally {
      setWorking(false);
      setWorkingLabel('');
    }
  }

  async function handleJumpToSector() {
    const target = parseInt(jumpSectorInput, 10);
    if (!target || target < 1 || !galaxyId) return;
    setWorking(true);
    setWorkingLabel('JUMPING...');
    try {
      const result = await sectorumApi.admin.placeShip(
        galaxyId, shipId, target, sessionGuid,
      );
      if (result !== '0' && result !== ProtocolCodes.FAILURE) {
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'SHIP MOVED',
          message: `Teleported to Sector #${target}.`,
        });
        await usePlayerStore.getState().load(galaxyId);
        setShowJumpInput(false);
        setJumpSectorInput('');
      } else {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'JUMP FAILED',
          message: 'Unable to move ship to target sector.',
        });
      }
    } catch (err) {
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'JUMP ERROR',
        message: err instanceof Error ? err.message : 'Jump failed.',
      });
    } finally {
      setWorking(false);
      setWorkingLabel('');
    }
  }

  async function handleCheckExturn() {
    if (!galaxyId) return;
    setWorking(true);
    setWorkingLabel('CHECKING EXTURN...');
    try {
      const log = await sectorumApi.admin.checkExturn(galaxyId, sessionGuid);
      const formatted = log
        .replace(/\\r\\n/g, '\n')
        .replace(/\\n/g, '\n')
        .replace(/\\r/g, '\n');
      setExturnLog(formatted);
    } catch (err) {
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'EXTURN ERROR',
        message: err instanceof Error ? err.message : 'Failed to check exturn.',
      });
    } finally {
      setWorking(false);
      setWorkingLabel('');
    }
  }

  async function handleCheckErrorLog() {
    if (!sessionGuid) return;
    setWorking(true);
    setWorkingLabel('FETCHING ERROR LOG...');
    try {
      const now = new Date();
      const end = new Date(now.getTime() + 24 * 60 * 60 * 1000);
      const start = new Date(now.getTime() - 48 * 60 * 60 * 1000);
      
      const formatDt = (d: Date) => `${d.getMonth() + 1}.${d.getDate()}.${d.getFullYear()}`;
      
      const log = await sectorumApi.admin.getErrorLog(formatDt(start), formatDt(end), sessionGuid);
      
      if (log && log !== '0') {
        const parsed = JSON.parse(log);
        setServerErrorLog(parsed);
      } else {
        setServerErrorLog([]);
      }
    } catch (err) {
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'ERROR LOG FAILED',
        message: err instanceof Error ? err.message : 'Failed to check error log.',
      });
    } finally {
      setWorking(false);
      setWorkingLabel('');
    }
  }

  async function handleAddNpcShip(type: string) {
    setNpcShipType(null);
    await execDebugCommand('addnpcship', type, `ADD ${type.toUpperCase()} SHIP`);
    // Reload sector to see the new ship
    if (galaxyId && sectorNumber > 0) {
      await useSectorStore.getState().load(galaxyId, sectorNumber);
    }
  }

  async function handleGiveInventoryItem() {
    if (!inventoryItemKey.trim()) return;
    await execDebugCommand('giveinventoryitem', inventoryItemKey.trim() + '____DEBUG____NONE', 'GIVE INVENTORY ITEM');
    setShowInventoryInput(false);
    setInventoryItemKey('');
  }

  async function handleCreatePlanet(planetClassKey: string) {
    setShowPlanetTypePicker(false);
    await execDebugCommand('createplanet', planetClassKey, `CREATE CLASS ${planetClassKey.toUpperCase()} PLANET`);
    if (galaxyId && sectorNumber > 0) {
      await useSectorStore.getState().load(galaxyId, sectorNumber);
    }
  }

  async function handleAssumePlayer() {
    const loginId = assumeLoginId.trim();
    if (!loginId || !galaxyId) return;
    setWorking(true);
    setWorkingLabel('ASSUMING PLAYER...');
    try {
      const result = await sectorumApi.admin.assumePlayer(galaxyId, loginId, sessionGuid);
      if (result !== '0' && result !== ProtocolCodes.FAILURE) {
        // Response format: sessionGUID___TW___userID___TW___playerID
        const parts = result.split(TW_SEPARATOR);
        const newSessionGuid = parts[0];
        const newUserId = parseInt(parts[1], 10);

        // Swap the session to the assumed player
        useSessionStore.getState().setUser({
          userID: newUserId,
          loginID: loginId,
          sessionGUID: newSessionGuid,
          // An assumed player's session has that player's privileges. The server
          // remains authoritative, and the UI must not manufacture admin status.
          isAdmin: false,
          premiumMember: user?.premiumMember ?? false,
          email: '',
          emailVerified: false,
          galaxies: [],
        });

        // Reload as the assumed player
        await usePlayerStore.getState().load(galaxyId);

        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'PLAYER ASSUMED',
          message: `Now playing as "${loginId}".`,
        });

        setShowAssumeInput(false);
        setAssumeLoginId('');
        onClose();
      } else {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'ASSUME FAILED',
          message: `Could not find player with login ID "${loginId}" in this galaxy.`,
        });
      }
    } catch (err) {
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'ASSUME ERROR',
        message: err instanceof Error ? err.message : 'Assume player failed.',
      });
    } finally {
      setWorking(false);
      setWorkingLabel('');
    }
  }

  // Simple command button
  function CmdBtn({ label, command, data = '', disabled = false, tooltip = '' }: { label: string; command: string; data?: string; disabled?: boolean; tooltip?: string }) {
    return (
      <button
        className="admin-debug-btn"
        disabled={working || disabled}
        onClick={() => execDebugCommand(command, data, label)}
        title={tooltip}
      >
        {working && workingLabel === label ? '...' : label}
      </button>
    );
  }

  const isSuperAdmin = user?.loginID && ['chuck', 'mike'].includes(user.loginID.toLowerCase());

  // Exturn log view
  if (exturnLog !== null) {
    return (
      <SectorumModal isOpen={isOpen} onClose={() => { setExturnLog(null); onClose(); }} title="EXTURN LOG" maxWidth="800px">
        <div className="admin-debug-exturn-log">
          <pre>{exturnLog}</pre>
        </div>
        <div style={{ marginTop: '1rem', textAlign: 'center' }}>
          <SectorumButton variant="quiet" size="sm" onClick={() => setExturnLog(null)}>
            BACK TO DEBUG MENU
          </SectorumButton>
        </div>
      </SectorumModal>
    );
  }

  // Error log view
  if (serverErrorLog !== null) {
    return (
      <SectorumModal isOpen={isOpen} onClose={() => { setServerErrorLog(null); onClose(); }} title="SERVER ERROR LOG" maxWidth="800px">
        <div className="admin-debug-exturn-log" style={{ whiteSpace: 'pre-wrap', fontFamily: 'monospace', maxHeight: '60vh', overflowY: 'auto', textAlign: 'left' }}>
          {serverErrorLog.length === 0 ? 'No errors found in the requested time range.' : (
            serverErrorLog.map((log: any, idx: number) => (
              <div key={idx} style={{ marginBottom: '1.5rem', borderBottom: '1px solid var(--sectorum-border)', paddingBottom: '1rem' }}>
                <strong style={{ color: 'var(--sectorum-danger)' }}>{log.ErrorDate}</strong><br/>
                GalaxyID: {log.GalaxyID}<br/>
                UserID: {log.UserID}<br/>
                PlayerID: {log.PlayerID}<br/>
                URL: {log.URL}<br/>
                <strong>Error Message:</strong> {log.ErrorMessage}<br/>
                <div style={{ marginTop: '0.5rem', opacity: 0.8 }}>
                  <strong>Stack Trace:</strong><br/>
                  {log.StackTrace}
                </div>
              </div>
            ))
          )}
        </div>
        <div style={{ marginTop: '1rem', textAlign: 'center' }}>
          <SectorumButton variant="quiet" size="sm" onClick={() => setServerErrorLog(null)}>
            BACK TO DEBUG MENU
          </SectorumButton>
        </div>
      </SectorumModal>
    );
  }

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="⚙ ADMIN DEBUG MENU" eyebrow="PRIVILEGED ACCESS" maxWidth="640px">
      {working && (
        <div className="admin-debug-working">
          {workingLabel}...
        </div>
      )}

      <div className="admin-debug-grid">
        {/* Give Resources */}
        <div className="admin-debug-section">
          <h4 className="admin-debug-section-title">RESOURCES</h4>
          <div className="admin-debug-btn-grid">
            <CmdBtn label="GIVE CREDITS" command="givecredits" tooltip="Add 1,000,000 credits to current ship" />
            <CmdBtn label="GIVE XPS" command="givexps" tooltip="Add 1,000 experience points to player" />
            <CmdBtn label="GIVE ALIGNMENT" command="givealignment" tooltip="Increase player alignment by 100" />
            <CmdBtn label="TAKE ALIGNMENT" command="takealignment" tooltip="Decrease player alignment by 100" />
            <CmdBtn label="GIVE TURNS" command="giveturns" tooltip="Add 1,000 turns to player" />
            <CmdBtn label="GIVE FUEL/ORE/EQUIP" command="givefuel_ore_equip" tooltip="Fill current ship with fuel ore, organics, and equipment" />
            <CmdBtn label="GIVE COLONISTS" command="givecolonists" tooltip="Fill current ship holds with colonists" />
            <CmdBtn label="GIVE FIGS/SHIELDS/HOLDS" command="givefigs_shields_holds" tooltip="Max out fighters, shields, and holds on current ship" />
            <CmdBtn label="GIVE EQUIPMENT" command="giveequipment" tooltip="Give all ship equipment (genesis torpedo, etc.)" />
            <CmdBtn label="GIVE WEAPONS" command="giveweapons" tooltip="Give weapons like photon missiles, mine disruptors" />
            <CmdBtn label="GIVE ALL CREW" command="giveallcrew" tooltip="Add all available crew members to ship" />
            <button
              className="admin-debug-btn"
              disabled={working}
              onClick={() => setShowInventoryInput(true)}
              title="Add a specific inventory item by key name (e.g. crewChiefEngineer, artifactStarCompass)"
            >
              GIVE INVENTORY ITEM
            </button>
          </div>
        </div>

        {/* Inventory Item Input */}
        {showInventoryInput && (
          <div className="admin-debug-input-section">
            <label className="admin-debug-input-label">INVENTORY ITEM KEY:</label>
            <input
              className="admin-debug-input"
              type="text"
              value={inventoryItemKey}
              onChange={e => setInventoryItemKey(e.target.value)}
              placeholder="e.g. crewChiefEngineer"
              autoFocus
            />
            <div className="admin-debug-input-actions">
              <SectorumButton variant="primary" size="sm" disabled={working || !inventoryItemKey.trim()} onClick={handleGiveInventoryItem}>
                ADD ITEM
              </SectorumButton>
              <SectorumButton variant="quiet" size="sm" onClick={() => { setShowInventoryInput(false); setInventoryItemKey(''); }}>
                CANCEL
              </SectorumButton>
            </div>
          </div>
        )}

        {/* Admin Commands */}
        <div className="admin-debug-section">
          <h4 className="admin-debug-section-title">ADMIN</h4>
          <div className="admin-debug-btn-grid">
            <button
              className="admin-debug-btn"
              disabled={working}
              onClick={() => setShowJumpInput(true)}
              title="Teleport your ship to any sector number instantly"
            >
              JUMP TO SECTOR #
            </button>
            <button
              className="admin-debug-btn"
              disabled={working}
              onClick={() => setNpcShipType('pick')}
              title="Spawn an alien, police, or pirate NPC ship in current sector"
            >
              ADD NPC SHIP
            </button>
            <button
              className="admin-debug-btn"
              disabled={working}
              onClick={handleCheckExturn}
              title="View the most recent exturn processing log"
            >
              CHECK EXTURN
            </button>
            <button
              className="admin-debug-btn"
              disabled={working}
              onClick={handleCheckErrorLog}
              title="View the server error log for the last 48 hours"
            >
              ERROR LOG
            </button>
            <CmdBtn label="RUN EXTURN" command="runexturn" tooltip="Manually trigger exturn processing for this galaxy" />
            <CmdBtn label="ADD NAVHAZ" command="addnavhaz" tooltip="Add a navigation hazard to the current sector" />
            <CmdBtn label="MAP SECTORS 1-10" command="mapsectors1-10" tooltip="Reveal sectors 1 through 10 on your starmap" />
            <CmdBtn label="MAP GALAXY" command="mapgalaxy" tooltip="Reveal every numbered sector in this galaxy on your starmap" />
            <CmdBtn label="ADD CITADEL LEVEL" command="addcitadellevel" tooltip="Add a citadel level to the planet in current sector" />
            <CmdBtn label="CREATE DIS-SHIP" command="createdis-ship" tooltip="Create a disabled ship in the current sector" />
            <button
              className="admin-debug-btn"
              disabled={working}
              onClick={() => setShowPlanetTypePicker(true)}
              title="Choose a planet class, then create that planet in the current sector"
            >
              CREATE PLANET
            </button>
            <CmdBtn label="FILL PLANET" command="fillplanet" tooltip="Fill planet resources (colonists, fuel, organics, equipment)" />
          </div>
        </div>

        {showPlanetTypePicker && (
          <div className="admin-debug-input-section">
            <label className="admin-debug-input-label">SELECT PLANET TYPE:</label>
            <div className="admin-debug-btn-grid">
              {Object.values(planetClasses)
                .sort((left, right) => left.classKey.localeCompare(right.classKey))
                .map((planetClass) => (
                  <button
                    key={planetClass.classKey}
                    className="admin-debug-btn"
                    disabled={working}
                    onClick={() => void handleCreatePlanet(planetClass.classKey)}
                    title={planetClass.classDescription || planetClass.className}
                  >
                    CLASS {planetClass.classKey.toUpperCase()} — {planetClass.className || 'PLANET'}
                  </button>
                ))}
            </div>
            {Object.keys(planetClasses).length === 0 && (
              <div className="sectorum-form-error">No planet classes are available for this galaxy.</div>
            )}
            <div className="admin-debug-input-actions">
              <SectorumButton variant="quiet" size="sm" onClick={() => setShowPlanetTypePicker(false)}>
                CANCEL
              </SectorumButton>
            </div>
          </div>
        )}

        {/* Jump to Sector Input */}
        {showJumpInput && (
          <div className="admin-debug-input-section">
            <label className="admin-debug-input-label">JUMP TO SECTOR #:</label>
            <input
              className="admin-debug-input"
              type="number"
              min="1"
              value={jumpSectorInput}
              onChange={e => setJumpSectorInput(e.target.value)}
              placeholder="Sector number"
              autoFocus
              onKeyDown={e => e.key === 'Enter' && handleJumpToSector()}
            />
            <div className="admin-debug-input-actions">
              <SectorumButton variant="primary" size="sm" disabled={working || !jumpSectorInput} onClick={handleJumpToSector}>
                JUMP
              </SectorumButton>
              <SectorumButton variant="quiet" size="sm" onClick={() => { setShowJumpInput(false); setJumpSectorInput(''); }}>
                CANCEL
              </SectorumButton>
            </div>
          </div>
        )}

        {/* NPC Ship Type Picker */}
        {npcShipType === 'pick' && (
          <div className="admin-debug-input-section">
            <label className="admin-debug-input-label">SELECT NPC SHIP TYPE:</label>
            <div className="admin-debug-input-actions">
              <SectorumButton variant="primary" size="sm" onClick={() => handleAddNpcShip('ALIEN')}>ALIEN</SectorumButton>
              <SectorumButton variant="primary" size="sm" onClick={() => handleAddNpcShip('POLICE')}>POLICE</SectorumButton>
              <SectorumButton variant="primary" size="sm" onClick={() => handleAddNpcShip('PIRATE')}>PIRATE</SectorumButton>
              <SectorumButton variant="quiet" size="sm" onClick={() => setNpcShipType(null)}>CANCEL</SectorumButton>
            </div>
          </div>
        )}

        {/* Super Admin Commands */}
        {isSuperAdmin && (
          <div className="admin-debug-section">
            <h4 className="admin-debug-section-title">SUPER ADMIN</h4>
            <div className="admin-debug-btn-grid">
              <CmdBtn label="MAKE GOD" command="makegod" tooltip="Max out all ship stats, resources, equipment, and crew" />
              <CmdBtn label="DO HOUSEKEEPING" command="dohousekeeping" tooltip="Run server housekeeping tasks (cleanup, maintenance)" />
              <button
                className="admin-debug-btn"
                disabled={working}
                onClick={() => setShowAssumeInput(true)}
                title="Take over another player's session by their login ID"
              >
                ASSUME PLAYER
              </button>
            </div>
          </div>
        )}

        {/* Assume Player Input */}
        {showAssumeInput && (
          <div className="admin-debug-input-section">
            <label className="admin-debug-input-label">USER LOGIN ID:</label>
            <input
              className="admin-debug-input"
              type="text"
              value={assumeLoginId}
              onChange={e => setAssumeLoginId(e.target.value)}
              placeholder="Login ID to assume"
              autoFocus
              onKeyDown={e => e.key === 'Enter' && handleAssumePlayer()}
            />
            <div className="admin-debug-input-actions">
              <SectorumButton variant="danger" size="sm" disabled={working || !assumeLoginId.trim()} onClick={handleAssumePlayer}>
                ASSUME
              </SectorumButton>
              <SectorumButton variant="quiet" size="sm" onClick={() => { setShowAssumeInput(false); setAssumeLoginId(''); }}>
                CANCEL
              </SectorumButton>
            </div>
          </div>
        )}
      </div>
    </SectorumModal>
  );
}
