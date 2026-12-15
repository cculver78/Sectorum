import React, { useState } from 'react';
import { isShipDocked, isShipLanded, type GalaxyActivity, type Player, type Sector, type Ship } from '../../models';
import { GameHeader } from './GameHeader';
import { GameNav, type GameNavView } from './GameNav';
import { ShipStatusPanel } from './ShipStatusPanel';
import { GameNotices } from './GameNotices';
import { PortScreen } from './port/PortScreen';
import { PlanetScreen } from './planet/PlanetScreen';
import { SectorumPanel } from '../ui/SectorumPanel';
import { useMessageStore } from '../../state/messageStore';
import { useCorporationStore } from '../../state/useCorporationStore';
import { BattleReportModal } from '../../features/combat/BattleReportModal';
import { useCombatStore } from '../../stores/useCombatStore';
import { SectorumEmptyState } from '../ui/SectorumEmptyState';
import { useCommunicationsStore } from '../../state/useCommunicationsStore';
import { StarmapView } from '../../features/map/StarmapView';
import { QuestView } from '../../features/quests/QuestView';
import { ResearchConsole } from '../../features/research/ResearchConsole';
import { CommunicationsView } from '../../features/communications/CommunicationsView';
import { CorporationScreen } from './corporation/CorporationScreen';
import { IncomingHailModal } from '../../features/communications/hail/IncomingHailModal';
import { LogoutWarningModal } from './LogoutWarningModal';
import { PendingDepartureModal } from './PendingDepartureModal';
import { DangerSectorWarningModal } from './DangerSectorWarningModal';
import { NavSentinelModal } from './NavSentinelModal';
import { AdminDebugModal } from '../../features/admin/AdminDebugModal';
import { LeaderboardModal } from '../../features/leaderboard/LeaderboardModal';
import { useSessionStore } from '../../state/stores';
import { PlayerProfileView } from '../../features/profile/PlayerProfileView';
import { SectorEntryModal } from './SectorEntryModal';
import { useMovementStore } from '../../state/movementStore';
import { ShipOpsView } from './ShipOpsView';
import { LoginEventsModal } from './LoginEventsModal';
import { GalaxyPulseModal } from '../../features/activity/GalaxyPulseModal';
import {
  sectorumApi,
  SectorumApiError,
  type SinceYouWereAwaySummaryDto,
  type GalaxyPulseItemDto,
} from '../../api/client';
import { ProtocolCodes } from '../../api/protocolCodes';
import { useMapStore } from '../../state/mapStore';
import { sortPlanetsForDisplay } from '../../features/planet/planetFormatting';
import { LandedDockingPromptModal } from './LandedDockingPromptModal';
import { FirstFlightQuestOffer } from '../../features/quests/FirstFlightQuestOffer';
import { PlayerFeedbackModal } from '../../features/feedback/PlayerFeedbackModal';

export interface GameShellProps {
  galaxyName?: string;
  player: Player;
  ship: Ship;
  sector: Sector;
  onLogout: () => void;
  onLeaveGalaxy?: () => void;
  activeView?: GameNavView;
  onChangeView?: (view: GameNavView) => void;
  selectedPlanetId?: number | null;
  onSelectPlanetId?: (id: number | null) => void;
  children: React.ReactNode;
}

export function GameShell({
  galaxyName,
  player,
  ship,
  sector,
  onLogout,
  onLeaveGalaxy,
  activeView: controlledActiveView,
  onChangeView: controlledOnChangeView,
  selectedPlanetId,
  onSelectPlanetId,
  children,
}: GameShellProps) {
  const [internalView, setInternalView] = useState<GameNavView>(() => {
    if (isShipLanded(ship)) return 'planet';
    if (isShipDocked(ship)) return 'port';
    return 'sector';
  });
  const activeView = controlledActiveView ?? internalView;
  const setView = controlledOnChangeView ?? setInternalView;

  const composeContext = useCommunicationsStore(state => state.composeContext);
  const activeHailContact = useCommunicationsStore(state => state.activeHailContact);
  const unreadMailCount = useCommunicationsStore(state => state.unreadCount);

  const [logoutAction, setLogoutAction] = useState<'logout' | 'leave' | null>(null);
  const [debugOpen, setDebugOpen] = useState(false);
  const [leaderboardOpen, setLeaderboardOpen] = useState(false);
  const [feedbackOpen, setFeedbackOpen] = useState(false);
  const [loginEventsOpen, setLoginEventsOpen] = useState(false);
  const [shipSecurityRequest, setShipSecurityRequest] = useState(0);

  const openShipSecurity = () => {
    setShipSecurityRequest((request) => request + 1);
    setView('ship');
  };

  const sessionUser = useSessionStore(s => s.user);
  const entryPrompt = useMovementStore(s => s.entryPrompt);
  const movementInProgress = useMovementStore(s => s.moving);
  const continueMove = useMovementStore(s => s.continueMove);
  const clearEntryPrompt = useMovementStore(s => s.clearEntryPrompt);
  const isDebugUser = !!(sessionUser?.isAdmin && sessionUser?.loginID &&
    ['chuck', 'mike'].includes(sessionUser.loginID.toLowerCase()));
  const automaticBattleReport = useCombatStore(s =>
    s.targetShipId === undefined && s.showBattleReport ? s.lastReport : undefined
  );
  const clearBattleReport = useCombatStore(s => s.clearReport);
  const loadMapData = useMapStore(s => s.loadMapData);

  const [loginEvents, setLoginEvents] = useState<GalaxyActivity[]>([]);
  const [awaySummary, setAwaySummary] = useState<SinceYouWereAwaySummaryDto | null>(null);
  const [pulseModalOpen, setPulseModalOpen] = useState(false);
  const [galaxyPulseCount, setGalaxyPulseCount] = useState<number>(0);
  const checkedLoginNewsGalaxyRef = React.useRef<number | null>(null);
  const loginNewsRequestGalaxyRef = React.useRef<number | null>(null);

  React.useEffect(() => {
    const galaxyId = player.galaxyID;
    const sessionGuid = useSessionStore.getState().sessionGuid;

    // Flutter defers this request while an actionable entry report is open.
    // The server marks these records viewed when it returns them, so do not
    // fetch until the commander can actually see the startup log.
    if (
      !galaxyId
      || !sessionGuid
      || entryPrompt
      || checkedLoginNewsGalaxyRef.current === galaxyId
      || loginNewsRequestGalaxyRef.current === galaxyId
    ) {
      return;
    }

    loginNewsRequestGalaxyRef.current = galaxyId;
    void Promise.allSettled([
      sectorumApi.getNewsSinceLastLogin(galaxyId, sessionGuid),
      sectorumApi.getSinceYouWereAwaySummary(galaxyId, sessionGuid),
      sectorumApi.getGalaxyPulse(galaxyId, sessionGuid),
    ])
      .then(([newsResult, awayResult, pulseResult]) => {
        const requestResults = [newsResult, awayResult, pulseResult];
        const sessionExpired = requestResults.some(
          (result) => result.status === 'rejected'
            && result.reason instanceof SectorumApiError
            && result.reason.code === ProtocolCodes.SESSION_EXPIRED,
        );
        if (sessionExpired) {
          useSessionStore.getState().handleExpired();
          return;
        }

        checkedLoginNewsGalaxyRef.current = galaxyId;
        const events = newsResult.status === 'fulfilled' ? newsResult.value : [];
        const away = awayResult.status === 'fulfilled' ? awayResult.value : null;
        const pulse = pulseResult.status === 'fulfilled' ? pulseResult.value : [];

        setLoginEvents(events);
        setAwaySummary(away);
        setGalaxyPulseCount(pulse.length);

        const hasNews = events.length > 0;
        const hasAway = Boolean(away && away.items && away.items.length > 0);
        setLoginEventsOpen(hasNews || hasAway);
      })
      .catch((error) => {
        if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
          useSessionStore.getState().handleExpired();
        }
      })
      .finally(() => {
        loginNewsRequestGalaxyRef.current = null;
      });
  }, [entryPrompt, player.galaxyID]);

  const previousViewRef = React.useRef<GameNavView>('sector');
  const wasInCommsRef = React.useRef(false);
  const lastMajorViewRef = React.useRef<GameNavView>('sector');

  React.useEffect(() => {
    if (activeView !== 'port' && activeView !== 'planet' && activeView !== 'comms') {
      lastMajorViewRef.current = activeView;
    }
  }, [activeView]);

  React.useEffect(() => {
    const isCommsActive = !!(composeContext || activeHailContact);
    
    if (isCommsActive && !wasInCommsRef.current) {
      if (activeView !== 'comms') {
        previousViewRef.current = activeView;
      }
      setView('comms');
      wasInCommsRef.current = true;
    } else if (!isCommsActive && wasInCommsRef.current) {
      if (activeView === 'comms') {
        setView(previousViewRef.current);
      }
      wasInCommsRef.current = false;
    }
  }, [composeContext, activeHailContact, activeView, setView]);

  React.useEffect(() => {
    useMessageStore.getState().startMonitor();
    useCommunicationsStore.getState().startMailboxMonitor();
    void useCorporationStore.getState().loadInvites();
    return () => {
      useMessageStore.getState().stopMonitor();
      useCommunicationsStore.getState().stopMailboxMonitor();
    };
  }, []);

  // Map data is shared by the Starmap and Ship Ops' Celestial Compass. Load
  // it when the game shell mounts so the compass does not depend on the
  // Starmap having been opened first.
  React.useEffect(() => {
    void loadMapData();
  }, [loadMapData, player.galaxyID]);

  const [mobileVitalsOpen, setMobileVitalsOpen] = useState(false);

  const isDocked = isShipDocked(ship);
  const isLanded = isShipLanded(ship);
  const hasPort = Boolean(sector.hasPort || sector.port || isDocked);
  const hasPlanet = Boolean(sector.planets.length > 0 || isLanded);
  const orderedPlanets = sortPlanetsForDisplay(sector.planets);

  // Derive target planet if landed
  let activePlanet = null;
  if (isLanded && sector.planets.length > 0) {
    activePlanet = orderedPlanets.find((p) => p.planetID === ship.currentPlanetID) || orderedPlanets[0];
  } else if (selectedPlanetId) {
    activePlanet = orderedPlanets.find(p => p.planetID === selectedPlanetId) || orderedPlanets[0];
  } else {
    activePlanet = orderedPlanets[0] || null;
  }

  return (
    <div className="gameshell-container">
      <IncomingHailModal onRespond={() => setView('comms')} />
      <FirstFlightQuestOffer galaxyId={player.galaxyID} playerId={player.playerID} />
      <LoginEventsModal
        events={loginEvents}
        awaySummary={awaySummary}
        isOpen={loginEventsOpen}
        onClose={() => setLoginEventsOpen(false)}
        onOpenGalaxyPulse={() => {
          setLoginEventsOpen(false);
          setPulseModalOpen(true);
        }}
      />
      <GalaxyPulseModal
        isOpen={pulseModalOpen}
        onClose={() => setPulseModalOpen(false)}
      />
      {automaticBattleReport && (
        <BattleReportModal report={automaticBattleReport} onClose={clearBattleReport} onContinue={clearBattleReport} />
      )}
      {/* Background layer consistent with login */}
      <div className="login-backdrop" aria-hidden="true" />
      <div className="login-vignette" aria-hidden="true" />
      <div className="login-grid-lines" aria-hidden="true" />

      <div className="sectorum-game-layout">
        {/* Persistent Top Header */}
        <GameHeader
          galaxyName={galaxyName}
          playerName={player.playerName}
          currentSectorNumber={sector.sectorNumber}
          hasShipPassword={Boolean(ship.password)}
          onOpenShipSecurity={openShipSecurity}
          onLogout={() => setLogoutAction('logout')}
          onLeaveGalaxy={onLeaveGalaxy ? () => setLogoutAction('leave') : undefined}
          onOpenFeedback={() => setFeedbackOpen(true)}
          onOpenLeaderboard={() => setLeaderboardOpen(true)}
          loginNewsCount={loginEvents.length + (awaySummary?.items?.length || 0)}
          onOpenLoginNews={() => setLoginEventsOpen(true)}
          onOpenGalaxyPulse={() => setPulseModalOpen(true)}
          galaxyPulseCount={galaxyPulseCount}
          isDebugUser={isDebugUser}
          onOpenDebug={() => setDebugOpen(true)}
        />

        <LeaderboardModal isOpen={leaderboardOpen} onClose={() => setLeaderboardOpen(false)} />
        <PlayerFeedbackModal isOpen={feedbackOpen} galaxyId={player.galaxyID} onClose={() => setFeedbackOpen(false)} />
        <AdminDebugModal isOpen={debugOpen} onClose={() => setDebugOpen(false)} />

        {entryPrompt && (
          <SectorEntryModal
            prompt={entryPrompt}
            playerCredits={ship.credits}
            playerTurns={player.turnsLeft}
            moving={movementInProgress}
            onAction={continueMove}
            onClose={() => void clearEntryPrompt()}
          />
        )}

        <LogoutWarningModal
          show={logoutAction !== null}
          action={logoutAction || 'logout'}
          player={player}
          ship={ship}
          sector={sector}
          onProceed={() => {
            if (logoutAction === 'logout') onLogout();
            if (logoutAction === 'leave' && onLeaveGalaxy) onLeaveGalaxy();
            setLogoutAction(null);
          }}
          onCancel={() => setLogoutAction(null)}
        />

        <LandedDockingPromptModal />

        {/* Central Game Telemetry & Feedback System */}
        <div data-tour-target="comms-panel" style={{ display: 'contents' }}>
          <GameNotices />
        </div>

        {/* Mobile Vitals Toggle Strip */}
        <div className="sectorum-mobile-vitals-strip">
          <div className="sectorum-mobile-vitals-summary">
            <span className="font-mono">TURNS: <strong>{player.turnsLeft}</strong></span>
            <span className="font-mono">CREDS: <strong>{ship.credits.toLocaleString()}</strong></span>
            <span className="font-mono">SHIELDS: <strong>{ship.shields}</strong></span>
          </div>
          <button
            type="button"
            className="sectorum-mobile-vitals-btn"
            onClick={() => setMobileVitalsOpen(!mobileVitalsOpen)}
          >
            {mobileVitalsOpen ? 'Hide Ship Vitals' : 'Show Ship Vitals'}
          </button>
        </div>

        {/* Authoritative Navigation Bar */}
        <GameNav
          activeView={activeView}
          onChangeView={setView}
          isDocked={isDocked}
          isLanded={isLanded}
          hasPort={hasPort}
          hasPlanet={hasPlanet}
          unreadMailCount={unreadMailCount}
        />

        {/* Main Cockpit Area (Telemetry + Main View) */}
        <div className="sectorum-cockpit-grid">
          {/* Left Column: Persistent Ship & Commander Status */}
          <aside className={`sectorum-sidebar-status ${mobileVitalsOpen ? 'mobile-open' : ''}`}>
            <SectorumPanel className="sectorum-sidebar-panel" corners>
              <ShipStatusPanel
                player={player}
                ship={ship}
                sector={sector}
                onLocationActionComplete={() => setView('sector')}
                onOpenStarmap={(targetSector) => {
                  useMapStore.getState().selectSector(targetSector);
                  setView('map');
                }}
              />
            </SectorumPanel>
          </aside>

          {/* Right Column: Main Game View Content */}
          <main className="sectorum-main-game-column">
            {activeView === 'sector' && children}
            {activeView === 'ship' && (
              <ShipOpsView
                ship={ship}
                player={player}
                securityRequest={shipSecurityRequest}
                onCompassComplete={() => setView('sector')}
              />
            )}
            {activeView === 'profile' && <PlayerProfileView onNavigateToMap={() => setView('map')} />}
            {activeView === 'port' && (
              sector.port ? (
                <PortScreen 
                  port={sector.port} 
                  ship={ship} 
                  playerTurns={player.turnsLeft} 
                  onLeave={() => setView(lastMajorViewRef.current)} 
                />
              ) : (
                <SectorumPanel className="sectorum-placeholder-panel" corners>
                  <SectorumEmptyState
                    title="NO STARPORT PRESENT"
                    description="There is no orbital starport facility located in this sector."
                    actionLabel="Return to Sector View"
                    onAction={() => setView('sector')}
                  />
                </SectorumPanel>
              )
            )}
            {activeView === 'planet' && (
              activePlanet ? (
                <PlanetScreen 
                  planetSummary={activePlanet} 
                  allPlanets={orderedPlanets}
                  onSelectPlanet={(id) => onSelectPlanetId?.(id)}
                  ship={ship} 
                  playerTurns={player.turnsLeft} 
                  onLeave={() => setView('sector')}
                />
              ) : (
                <SectorumPanel className="sectorum-placeholder-panel" corners>
                  <SectorumEmptyState
                    title="NO PLANETS IN RANGE"
                    description="There are no planetary bodies detected within this sector."
                    actionLabel="Return to Sector View"
                    onAction={() => setView('sector')}
                  />
                </SectorumPanel>
              )
            )}
            {activeView === 'map' && (
              <StarmapView onWarpComplete={() => setView('sector')} />
            )}
            {activeView === 'quests' && <QuestView />}
            {activeView === 'research' && <ResearchConsole />}
            {activeView === 'comms' && <CommunicationsView />}
            {activeView === 'corporation' && <CorporationScreen />}
            {activeView !== 'sector' && activeView !== 'ship' && activeView !== 'profile' && activeView !== 'port' && activeView !== 'planet' && activeView !== 'map' && activeView !== 'quests' && activeView !== 'research' && activeView !== 'comms' && activeView !== 'corporation' && (
              <SectorumPanel className="sectorum-placeholder-panel">
                <SectorumEmptyState
                  title={`${activeView.toUpperCase()} VIEW UNDER ACTIVE DEVELOPMENT`}
                  description="This display mode will be migrated in the next React phase. Use the Sector view to manage your current location."
                  actionLabel="Return to Sector View"
                  onAction={() => setView('sector')}
                />
              </SectorumPanel>
            )}
          </main>
          <PendingDepartureModal onWarpComplete={() => setView('sector')} />
          <DangerSectorWarningModal />
          <NavSentinelModal />
        </div>
      </div>
    </div>
  );
}
