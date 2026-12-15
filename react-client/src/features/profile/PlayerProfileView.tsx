import { useState } from 'react';
import { useGalaxyStore, usePlayerStore } from '../../state/stores';
import { getAlienRelationship, type AlienStanding } from '../alien/alienRelationship';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumBadge } from '../../components/ui/SectorumBadge';
import { SectorumEmptyState } from '../../components/ui/SectorumEmptyState';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumPanel } from '../../components/ui/SectorumPanel';
import { SectorumSectionHeader } from '../../components/ui/SectorumSectionHeader';
import { SectorumTabs } from '../../components/ui/SectorumTabs';
import { PersonalAssetsView, type PersonalAssetTab } from './PersonalAssetsView';
import { CommanderPictureCustomization } from '../../components/game/profile/CommanderPictureCustomization';
import { StarNamingCustomization } from '../../components/game/galaxy/StarNamingCustomization';
import { ThemeCustomization } from '../../components/game/profile/ThemeCustomization';
import { CommanderPicture } from '../../components/ui/CommanderPicture';

type PersonalTab = 'relationships' | 'customization' | PersonalAssetTab;

const badgeVariant: Record<AlienStanding, 'danger' | 'success' | 'muted'> = {
  hostile: 'danger',
  friendly: 'success',
  neutral: 'muted',
};

export function PlayerProfileView({ onNavigateToMap }: { onNavigateToMap?: () => void }) {
  const { player, alienClasses } = usePlayerStore();
  const resetCharacter = useGalaxyStore((state) => state.resetCharacter);
  const resetError = useGalaxyStore((state) => state.error);
  const [showResetConfirmation, setShowResetConfirmation] = useState(false);
  const [resetConfirmationText, setResetConfirmationText] = useState('');
  const [resettingCharacter, setResettingCharacter] = useState(false);
  const [activeTab, setActiveTab] = useState<PersonalTab>('relationships');
  if (!player) return null;

  const ship = player.ships[String(player.currentShipID)];
  const aliens = Object.values(alienClasses).sort((a, b) =>
    a.alienClassName.localeCompare(b.alienClassName));
  const canResetCharacter = resetConfirmationText.trim().toUpperCase() === 'RESET';

  const submitCharacterReset = async () => {
    if (!canResetCharacter || player.corporationID > 0 || resettingCharacter) return;
    setResettingCharacter(true);
    try {
      const succeeded = await resetCharacter();
      if (succeeded) {
        setShowResetConfirmation(false);
      }
    } finally {
      setResettingCharacter(false);
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '1.25rem' }}>
      <div className="sectorum-game-content-header">
        <h2 className="sectorum-view-title font-display" style={{ margin: '0 0 1rem' }}>PERSONAL COMMAND</h2>
        <SectorumTabs
          variant="underline"
          activeTab={activeTab}
          onChange={setActiveTab}
          tabs={[
            { id: 'relationships', label: 'Alien Relationships' },
            { id: 'customization', label: 'Customization' },
            { id: 'planets', label: 'Planets' },
            { id: 'mines', label: 'Mines' },
            { id: 'fighters', label: 'Fighters' },
          ]}
        />
      </div>
      <div className="sectorum-personal-bank-panel" aria-label="Personal bank balance">
        <div className="sectorum-personal-bank-copy">
          <span className="sectorum-eyebrow">PERSONAL FINANCES</span>
          <span className="sectorum-personal-bank-label">BANK BALANCE</span>
        </div>
        <strong className="sectorum-personal-bank-value font-mono">
          ${player.bankCredits.toLocaleString()}
        </strong>
      </div>
      {activeTab === 'customization' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '1.25rem' }}>
          <ThemeCustomization />
          <CommanderPictureCustomization />
          <StarNamingCustomization onNavigateToMap={onNavigateToMap} />
        </div>
      )}
      {activeTab === 'relationships' && (
      <SectorumPanel className="sectorum-placeholder-panel" corners>
      <div style={{ display: 'flex', alignItems: 'center', gap: '1.25rem', marginBottom: '1.25rem' }}>
        <CommanderPicture
          userId={player.userID}
          hasCustom={Boolean(player.hasCustomPlayerPicture)}
          revision={player.playerPictureRevision}
          size={56}
          alt={player.playerName}
        />
        <div style={{ flex: 1 }}>
          <SectorumSectionHeader
            eyebrow="COMMANDER RECORD // DIPLOMATIC INTELLIGENCE"
            title={`${player.playerName} Personal Record`}
            dot
          />
        </div>
      </div>
      <div className="sectorum-profile-summary">
        <span>LEVEL <strong>{player.currentLevel}</strong></span>
        <span>EXPERIENCE <strong>{player.experience.toLocaleString()}</strong></span>
        <span>ALIGNMENT <strong>{player.alignment.toLocaleString()}</strong></span>
        <span>CORPORATION <strong>{player.corporationName || 'NONE'}</strong></span>
      </div>

      <h3 className="sectorum-inventory-group-title font-display">Alien Relationships</h3>
      <p className="sectorum-profile-help">
        Base standing is your persistent relationship and controls how your planets and deployed defenses treat alien ships.
        Ship's current behavior includes temporary protection supplied by your active ship.
      </p>
      {aliens.length === 0 ? (
        <SectorumEmptyState title="ALIEN DATABANK UNAVAILABLE" description="Relationship telemetry could not be loaded." />
      ) : (
        <div className="sectorum-relationship-grid">
          {aliens.map(alien => {
            const relationship = getAlienRelationship(player, alien, ship);
            const modified = relationship.effective !== relationship.underlying;
            return (
              <div className="sectorum-relationship-row" key={alien.alienClassKey}>
                <div>
                  <strong>{alien.alienClassName}</strong>
                  <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center', marginTop: '0.125rem' }}>
                    <span className="sectorum-relationship-key">{alien.alienClassKey}</span>
                    <span style={{ fontSize: '0.75em', color: 'var(--sectorum-text-muted)' }}>
                      • {alien.alignment.toUpperCase()} ALIGNMENT
                    </span>
                  </div>
                </div>
                <div className="sectorum-relationship-status">
                  <span>BASE STANDING</span>
                  <SectorumBadge variant={badgeVariant[relationship.underlying]} size="sm">
                    {relationship.underlying.toUpperCase()}
                  </SectorumBadge>
                </div>
                <div className="sectorum-relationship-status">
                  <span>SHIP'S CURRENT BEHAVIOR</span>
                  <SectorumBadge variant={badgeVariant[relationship.effective]} size="sm">
                    {relationship.effective.toUpperCase()}{modified ? ' — MODIFIED' : ''}
                  </SectorumBadge>
                </div>
                <div className="sectorum-relationship-reason">
                  {relationship.modifiers.length > 0
                    ? relationship.modifiers.join('; ')
                    : 'No active ship-specific modifiers'}
                  {(player.alienDebts?.[alien.alienClassKey.toLowerCase()] ?? 0) > 0 ? (
                    <div style={{ marginTop: '0.25rem', color: 'var(--sectorum-danger)', fontSize: '0.85em' }}>
                      Hostility remaining: {player.alienDebts![alien.alienClassKey.toLowerCase()]} {player.alienDebts![alien.alienClassKey.toLowerCase()] === 1 ? 'day' : 'days'}
                    </div>
                  ) : relationship.underlying === 'hostile' && (
                    <div style={{ marginTop: '0.25rem', color: 'var(--sectorum-text-muted)', fontSize: '0.85em' }}>
                      Naturally hostile to your alignment
                    </div>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}
      </SectorumPanel>
      )}
      {activeTab !== 'relationships' && activeTab !== 'customization' && <PersonalAssetsView tab={activeTab} />}
      <SectorumPanel className="sectorum-placeholder-panel" corners>
        <SectorumSectionHeader eyebrow="CURRENT GALAXY ONLY" title="Reset Character in This Galaxy" dot />
        <p className="sectorum-profile-help">
          Start over in this galaxy. Your Sectorum account, characters in other galaxies, and cosmetic unlocks (such as Custom Corporation Logo and Custom Player Picture) stay intact.
        </p>
        {player.corporationID > 0 && (
          <p role="alert" style={{ color: 'var(--sectorum-warning)' }}>
            You cannot reset your character while you are a member of a corporation. Leave the corporation first, or dissolve it if you are the only member, then try again.
          </p>
        )}
        <SectorumButton
          variant="danger"
          onClick={() => {
            useGalaxyStore.setState({ error: '' });
            setResetConfirmationText('');
            setShowResetConfirmation(true);
          }}
        >
          Reset Character in This Galaxy
        </SectorumButton>
      </SectorumPanel>
      <SectorumModal
        isOpen={showResetConfirmation}
        onClose={() => {
          if (!resettingCharacter) setShowResetConfirmation(false);
        }}
        title="Reset Character in This Galaxy"
        eyebrow="PERMANENT CHARACTER DELETION"
        maxWidth="640px"
        disableBackdropClose={resettingCharacter}
      >
        <div style={{ padding: '1rem', display: 'flex', flexDirection: 'column', gap: '1rem' }}>
          <p style={{ margin: 0, whiteSpace: 'pre-line' }}>
            This permanently erases your character and progress in this galaxy, including your ships, credits, experience, planets, deployed defenses, quests, and map progress.
            {'\n\n'}Your Sectorum account and characters in other galaxies will not be affected. Purchased galaxy cosmetic entitlements (such as Custom Corporation Logo), account cosmetics (such as Custom Player Picture), and active subscriptions are preserved and will remain available to your new character in this galaxy.
            {'\n\n'}This cannot be undone.
          </p>
          {player.corporationID > 0 && (
            <p role="alert" style={{ margin: 0, color: 'var(--sectorum-warning)' }}>
              You cannot reset your character while you are a member of a corporation. Leave the corporation first, or dissolve it if you are the only member, then try again.
            </p>
          )}
          {resetError && <p role="alert" style={{ margin: 0, color: 'var(--sectorum-danger)' }}>{resetError}</p>}
          <label style={{ display: 'flex', flexDirection: 'column', gap: '0.4rem' }}>
            Type RESET to confirm
            <input
              autoComplete="off"
              value={resetConfirmationText}
              onChange={(event) => setResetConfirmationText(event.target.value)}
              aria-label="Type RESET to confirm"
              disabled={resettingCharacter}
            />
          </label>
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '0.5rem' }}>
            <SectorumButton variant="ghost" onClick={() => setShowResetConfirmation(false)} disabled={resettingCharacter}>
              Cancel
            </SectorumButton>
            <SectorumButton
              variant="danger"
              onClick={() => void submitCharacterReset()}
              disabled={!canResetCharacter || player.corporationID > 0 || resettingCharacter}
              loading={resettingCharacter}
            >
              Permanently Reset Character
            </SectorumButton>
          </div>
        </div>
      </SectorumModal>
    </div>
  );
}
