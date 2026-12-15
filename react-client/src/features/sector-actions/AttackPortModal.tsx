import { useSectorActionsStore } from '../../stores/useSectorActionsStore';
import { useSectorStore, usePlayerStore, useGalaxyStore } from '../../state/stores';
import { useCombatStore } from '../../stores/useCombatStore';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { isFailureResponse } from '../../api/protocolCodes';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export function AttackPortModal({ isOpen, onClose }: Props) {
  const attackPort = useSectorActionsStore(state => state.attackPort);
  const working = useSectorActionsStore(state => state.working);
  const sector = useSectorStore(state => state.sector);
  const player = usePlayerStore(state => state.player);
  const processEncounter = useCombatStore(state => state.processAutomaticEncounter);
  const galaxyId = useGalaxyStore(state => state.activeGalaxyId);
  const galaxy = useGalaxyStore(state => state.galaxies.find(g => g.galaxyID === galaxyId));

  if (!sector || !player || !galaxy) return null;

  const turnsRequired = galaxy.turnsToAttackPort || 10;
  const hasTurns = player.turnsLeft >= turnsRequired;

  const handleAttack = async () => {
    const res = await attackPort(sectorumApi);
    if (res && !isFailureResponse(res)) {
      const formattedRes = res.replace('~', '___TWALT___');
      processEncounter(formattedRes, true, 'YOU', sector.port?.portName || 'PORT');
      onClose();
    }
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={onClose}
      title="CONFIRM ATTACK"
      eyebrow="COMBAT SYSTEM"
      maxWidth="500px"
    >
      <div className="sectorum-modal-body">
        <p className="text-bright" style={{ marginBottom: '1rem', textAlign: 'center', fontSize: '18px' }}>
          ATTACK PORT?
        </p>
        <p className="text-muted" style={{ marginBottom: '2rem', textAlign: 'center' }}>
          WARNING: PORTS ARE HEAVILY DEFENDED!
        </p>
        <p className="text-muted" style={{ marginBottom: '2rem', textAlign: 'center' }}>
          This action will cost <strong>{turnsRequired} turns</strong>.
        </p>
        <div className="sectorum-modal-actions" style={{ justifyContent: 'center' }}>
          <SectorumButton onClick={handleAttack} disabled={!hasTurns || working} variant="danger">
            {working ? 'ATTACKING...' : 'YES, ATTACK PORT'}
          </SectorumButton>
          <SectorumButton onClick={onClose}>NO, CANCEL</SectorumButton>
        </div>
        {!hasTurns && <div style={{ color: '#f44336', textAlign: 'center', marginTop: '10px' }}>NOT ENOUGH TURNS REMAINING.</div>}
      </div>
    </SectorumModal>
  );
}
