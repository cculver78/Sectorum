import React from 'react';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumButton } from '../../ui/SectorumButton';
import { SectorumBadge } from '../../ui/SectorumBadge';
import { usePlanetStore } from '../../../state/planetStore';
import { usePlayerStore } from '../../../state/stores';

export function getOwnershipTransferOptions({
  isPersonalClaim,
  isCorporateClaim,
  hasCorporation,
}: {
  isPersonalClaim: boolean;
  isCorporateClaim: boolean;
  hasCorporation: boolean;
}) {
  return {
    // Show the personal action whenever the current record is not purely
    // personal. This also repairs legacy records carrying both owner IDs.
    personal: !isPersonalClaim || isCorporateClaim,
    // Likewise, a corporate member must be able to normalize a personal or
    // dual-owned record to corporation ownership.
    corporate: hasCorporation && (!isCorporateClaim || isPersonalClaim),
  };
}

export function PlanetAdminTab() {
  const { landedPlanet, savingClaim, savePlanetClaim } = usePlanetStore();
  const player = usePlayerStore((s) => s.player);

  if (!landedPlanet || !player) return null;

  const isPersonalClaim = landedPlanet.owningPlayerID > 0;
  const isCorporateClaim = landedPlanet.owningCorporationID > 0;
  const isClaimed = isPersonalClaim || isCorporateClaim;
  const hasCorporation = player.corporationID > 0;

  // Ownership label
  let ownershipLabel = 'Unclaimed';
  if (isPersonalClaim && isCorporateClaim) {
    ownershipLabel = `Owned by ${landedPlanet.owningCorporationName || 'Corporation'} (Corporate)`;
  } else if (isPersonalClaim) {
    ownershipLabel = `Owned by ${landedPlanet.owningPlayerName || 'Unknown'} (Personal)`;
  } else if (isCorporateClaim) {
    ownershipLabel = `Owned by ${landedPlanet.owningCorporationName || 'Corporation'} (Corporate)`;
  }

  // Is this player the owner (or corporation member who owns it)?
  const isPersonalOwner = landedPlanet.owningPlayerID === player.playerID;
  const isCorporateOwner = isCorporateClaim && landedPlanet.owningCorporationID === player.corporationID;
  const isOwner = isPersonalOwner || isCorporateOwner;
  const transferOptions = getOwnershipTransferOptions({
    isPersonalClaim,
    isCorporateClaim,
    hasCorporation,
  });

  const handleClaimPersonal = () => {
    savePlanetClaim(true, false);
  };

  const handleClaimCorporate = () => {
    savePlanetClaim(false, true);
  };

  const handleAbandon = () => {
    savePlanetClaim(false, false);
  };

  return (
    <div className="sectorum-planet-tab-content">
      <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem' }}>
        <SectorumSectionHeader
          eyebrow="ADMINISTRATION // TERRITORY"
          title="Planetary Sovereignty"
          dot
          dotColor={isClaimed ? "amber" : "info"}
        />
        <div style={{ padding: '1rem' }}>
          
          <div className="sectorum-planet-resource-card" style={{ marginBottom: '1rem', display: 'flex', flexDirection: 'column', textAlign: 'center', padding: '1.5rem' }}>
            <div className="sectorum-section-header" style={{ display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '0.5rem' }}>
              {ownershipLabel}
              {isClaimed && (
                <SectorumBadge
                  variant={isCorporateClaim ? 'purple' : 'info'}
                  size="sm"
                >
                  {isCorporateClaim ? 'CORPORATE' : 'PERSONAL'}
                </SectorumBadge>
              )}
            </div>
            <div className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
              {isClaimed
                ? isOwner
                  ? 'Abandoning this planet will relinquish control and any installed Citadel features.'
                  : 'This planet is currently claimed by another entity. You may attempt to conquer and claim sovereignty.'
                : 'Claim this planet to establish a colony, build a Citadel, and produce resources.'}
            </div>
            
            <div style={{ display: 'flex', gap: '0.75rem', justifyContent: 'center', flexWrap: 'wrap' }}>
              {isOwner ? (
                <>
                  <SectorumButton
                    variant="danger"
                    loading={savingClaim}
                    onClick={handleAbandon}
                  >
                    ABANDON PLANET
                  </SectorumButton>
                  {transferOptions.personal && (
                    <SectorumButton
                      variant="primary"
                      loading={savingClaim}
                      onClick={handleClaimPersonal}
                    >
                      TRANSFER TO PERSONAL
                    </SectorumButton>
                  )}
                  {transferOptions.corporate && (
                    <SectorumButton
                      variant="primary"
                      loading={savingClaim}
                      onClick={handleClaimCorporate}
                    >
                      TRANSFER TO CORPORATION
                    </SectorumButton>
                  )}
                </>
              ) : (
                <>
                  <SectorumButton
                    variant="primary"
                    loading={savingClaim}
                    onClick={handleClaimPersonal}
                  >
                    {isClaimed ? 'CONQUER AS PERSONAL' : 'CLAIM AS PERSONAL'}
                  </SectorumButton>
                  {hasCorporation && (
                    <SectorumButton
                      variant="primary"
                      loading={savingClaim}
                      onClick={handleClaimCorporate}
                    >
                      {isClaimed ? 'CONQUER FOR CORPORATION' : 'CLAIM FOR CORPORATION'}
                    </SectorumButton>
                  )}
                </>
              )}
            </div>
          </div>
          
        </div>
      </SectorumPanel>
    </div>
  );
}
