import React, { useState } from 'react';
import { SectorumModal } from '../ui/SectorumModal';
import { SectorumButton } from '../ui/SectorumButton';
import { usePlanetStore } from '../../state/planetStore';
import { usePortStore } from '../../state/portStore';

export function LandedDockingPromptModal() {
  const promptOpen = usePortStore((state) => state.landedDockingPrompt);
  const clearPrompt = usePortStore((state) => state.clearLandedDockingPrompt);
  const dock = usePortStore((state) => state.dock);
  const docking = usePortStore((state) => state.docking);
  const launch = usePlanetStore((state) => state.launch);
  const launching = usePlanetStore((state) => state.launching);
  const [working, setWorking] = useState(false);

  const launchAndDock = async () => {
    if (working || launching || docking) return;
    setWorking(true);
    const launched = await launch();
    if (launched) {
      clearPrompt();
      await dock();
    }
    setWorking(false);
  };

  const busy = working || launching || docking;

  return (
    <SectorumModal
      isOpen={promptOpen}
      onClose={busy ? () => undefined : clearPrompt}
      title="LEAVE PLANET BEFORE DOCKING"
      eyebrow="ORBITAL STARPORT // DOCKING REQUEST"
      maxWidth="460px"
    >
      <div className="sectorum-modal-body">
        <p className="text-bright">
          Your vessel is currently landed on a planet and cannot request orbital docking from the surface.
        </p>
        <p className="text-muted">
          Leave the planetary surface now, then automatically submit the docking request to the starport in this sector?
        </p>
        <div className="sectorum-modal-actions" style={{ justifyContent: 'center' }}>
          <SectorumButton
            variant="primary"
            loading={busy}
            onClick={() => void launchAndDock()}
          >
            LEAVE PLANET &amp; DOCK
          </SectorumButton>
          <SectorumButton variant="ghost" onClick={clearPrompt} disabled={busy}>
            CANCEL
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
}
