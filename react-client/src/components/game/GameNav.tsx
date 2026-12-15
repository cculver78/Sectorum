import React from 'react';
import { SectorumTabs, type TabItem } from '../ui/SectorumTabs';

export type GameNavView = 'sector' | 'ship' | 'profile' | 'port' | 'planet' | 'map' | 'quests' | 'research' | 'operations' | 'comms' | 'corporation';

export interface GameNavProps {
  activeView: GameNavView;
  onChangeView: (view: GameNavView) => void;
  isDocked?: boolean;
  isLanded?: boolean;
  hasPort?: boolean;
  hasPlanet?: boolean;
  unreadMailCount?: number;
  className?: string;
}

export function GameNav({
  activeView,
  onChangeView,
  isDocked = false,
  isLanded = false,
  hasPort = false,
  hasPlanet = false,
  unreadMailCount = 0,
  className = '',
}: GameNavProps) {
  const tabs: TabItem<GameNavView>[] = [
    {
      id: 'sector',
      label: 'Sector',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <circle cx="12" cy="12" r="10" />
          <line x1="2" y1="12" x2="22" y2="12" />
          <path d="M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z" />
        </svg>
      ),
    },
    {
      id: 'map',
      label: 'Starmap',
      tourTarget: 'nav-tab-map',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <polygon points="3 6 9 3 15 6 21 3 21 18 15 21 9 18 3 21" />
          <line x1="9" y1="3" x2="9" y2="18" />
          <line x1="15" y1="6" x2="15" y2="21" />
        </svg>
      ),
    },
    {
      id: 'ship',
      label: 'Ship Ops',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <polygon points="12 2 19 21 12 17 5 21 12 2" />
        </svg>
      ),
    },
    {
      id: 'port',
      label: 'Port',
      disabled: !hasPort && !isDocked,
      badge: isDocked ? 'Docked' : hasPort ? 'In Sector' : undefined,
      tourTarget: 'nav-tab-port',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <polygon points="12 2 2 7 12 12 22 7 12 2" />
          <polyline points="2 17 12 22 22 17" />
          <polyline points="2 12 12 17 22 12" />
        </svg>
      ),
    },
    {
      id: 'planet',
      label: 'Planet',
      disabled: !hasPlanet && !isLanded,
      badge: isLanded ? 'Landed' : hasPlanet ? 'In Sector' : undefined,
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <circle cx="12" cy="12" r="9" />
          <path d="M3.6 9h16.8M3.6 15h16.8" />
        </svg>
      ),
    },
    {
      id: 'corporation',
      label: 'Corp',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
          <circle cx="9" cy="7" r="4" />
          <path d="M22 21v-2a4 4 0 0 0-3-3.87" />
          <path d="M16 3.13a4 4 0 0 1 0 7.75" />
        </svg>
      ),
    },
    {
      id: 'profile',
      label: 'Personal',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <circle cx="12" cy="8" r="4" />
          <path d="M4 21a8 8 0 0 1 16 0" />
        </svg>
      ),
    },
    {
      id: 'quests',
      label: 'Quests',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <path d="M12 2L2 7l10 5 10-5-10-5z" />
          <path d="M2 17l10 5 10-5" />
          <path d="M2 12l10 5 10-5" />
        </svg>
      ),
    },
    {
      id: 'research',
      label: 'Research',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <path d="M9 3h6M10 3v6l-5 9a2 2 0 0 0 1.7 3h10.6A2 2 0 0 0 19 18l-5-9V3" />
          <path d="M8 15h8M10 12h4" />
        </svg>
      ),
    },
    {
      id: 'comms',
      label: 'Comms',
      badge: unreadMailCount > 0 ? unreadMailCount : undefined,
      tourTarget: 'nav-tab-comms',
      icon: (
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <circle cx="12" cy="12" r="4" />
          <path d="M16 8v5a3 3 0 0 0 6 0v-1a10 10 0 1 0-3.92 7.94" />
        </svg>
      ),
    },
  ];

  return (
    <div className={`sectorum-game-nav-wrap ${className}`} data-tour-target="nav-menu">
      <SectorumTabs tabs={tabs} activeTab={activeView} onChange={onChangeView} />
    </div>
  );
}
