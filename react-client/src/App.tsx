import { useEffect, useRef } from 'react';
import { useGalaxyStore, usePlayerStore, useSectorStore, useSessionStore } from './state/stores';
import { useTutorialStore } from './state/tutorialStore';
import { GalaxyScreen } from './components/GalaxyScreen';
import { LoginScreen } from './components/LoginScreen';
import { SectorScreen } from './components/SectorScreen';
import { SectorumPanel } from './components/ui/SectorumPanel';
import { SectorumLoadingState } from './components/ui/SectorumLoadingState';
import { TutorialOverlay } from './components/ui/TutorialOverlay';

export default function App() {
  const bootStarted = useRef(false);
  const sessionStatus = useSessionStore((state) => state.status);
  const user = useSessionStore((state) => state.user);
  const galaxyStatus = useGalaxyStore((state) => state.status);
  const activeGalaxyId = useGalaxyStore((state) => state.activeGalaxyId);
  const playerStatus = usePlayerStore((state) => state.status);
  const sectorStatus = useSectorStore((state) => state.status);
  const tutorialStatus = useTutorialStore((state) => state.status);
  const startTour = useTutorialStore((state) => state.startTour);

  useEffect(() => {
    if (bootStarted.current) return;
    bootStarted.current = true;
    void useSessionStore.getState().boot();
  }, []);

  useEffect(() => {
    if (sessionStatus === 'authenticated' && galaxyStatus === 'idle') {
      void useGalaxyStore.getState().load();
    }
  }, [sessionStatus, galaxyStatus]);

  useEffect(() => {
    if (sessionStatus === 'authenticated' && activeGalaxyId && playerStatus === 'idle') {
      void usePlayerStore.getState().load(activeGalaxyId);
    }
  }, [sessionStatus, activeGalaxyId, playerStatus]);

  useEffect(() => {
    // Auto-start tutorial if we are in SectorScreen, player is ready, and tutorial hasn't been completed or skipped
    if (activeGalaxyId && playerStatus === 'ready' && sectorStatus === 'ready') {
      if (tutorialStatus === 'idle') {
        startTour(false);
      }
    }
  }, [activeGalaxyId, playerStatus, sectorStatus, tutorialStatus, startTour]);

  if (sessionStatus === 'checking') {
    return <FullPageMessage title="SECTORUM QUANTUM LINK" message="Restoring authenticated commander session…" />;
  }

  if (sessionStatus === 'anonymous' || !user) {
    return <LoginScreen />;
  }

  if (activeGalaxyId) {
    if (playerStatus === 'error' || sectorStatus === 'error') {
      // If there's a fatal error loading the game state, drop back to galaxy selection
      return <GalaxyScreen />;
    }
    // Render the SectorScreen. If data is still loading, SectorScreen will handle the loading state
    // or retain the previous state during a warp.
    return (
      <>
        <SectorScreen />
        <TutorialOverlay />
      </>
    );
  }

  return <GalaxyScreen />;
}

export function FullPageMessage({ title, message }: { title: string; message: string }) {
  return (
    <main className="sectorum-game-experience">
      <div className="login-backdrop" aria-hidden="true" />
      <div className="login-vignette" aria-hidden="true" />
      <div className="login-grid-lines" aria-hidden="true" />
      <div className="sectorum-loading-centered">
        <SectorumPanel className="sectorum-loading-card" corners>
          <span className="sectorum-eyebrow">SECTORUM</span>
          <h2 className="sectorum-entity-title" style={{ marginTop: '6px', marginBottom: '14px' }}>{title}</h2>
          <SectorumLoadingState message={message} size="md" />
        </SectorumPanel>
      </div>
    </main>
  );
}
