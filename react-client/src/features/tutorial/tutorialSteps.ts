export interface TutorialStep {
  id: string;
  target: string;
  title: string;
  copy: string;
  position: 'top' | 'bottom' | 'left' | 'right' | 'center' | 'bottom-right' | 'top-right';
  route?: 'sector' | 'comms' | 'cargo' | 'port' | 'planet' | 'map';
}

export const tutorialSteps: TutorialStep[] = [
  {
    id: 'sector-overview',
    target: '[data-tour-target="sector-banner"]',
    title: 'SECTOR OVERVIEW',
    copy: 'Where you are now and the basic sector information.',
    position: 'bottom',
    route: 'sector',
  },
  {
    id: 'warp-conduits',
    target: '[data-tour-target="warps-panel"]',
    title: 'WARP CONDUITS',
    copy: 'Click one of these adjacent sectors to move around your immediate area.',
    position: 'top',
    route: 'sector',
  },
  {
    id: 'ports',
    target: '[data-tour-target="nav-tab-port"]',
    title: 'PORTS',
    copy: 'When a sector contains a starport, this tab becomes active. Dock here to trade commodities and upgrade your ship.',
    position: 'bottom',
    route: 'sector',
  },
  {
    id: 'ship-status',
    target: '[data-tour-target="ship-status"]',
    title: 'SHIP TELEMETRY',
    copy: 'Hull, shields, energy, cargo, credits, and core systems.',
    position: 'right',
  },
  {
    id: 'navigation',
    target: '[data-tour-target="nav-menu"]',
    title: 'COMMANDS',
    copy: 'Main game navigation and controls.',
    position: 'bottom',
  },
  {
    id: 'news-messages',
    target: '[data-tour-target="nav-tab-comms"]',
    title: 'COMMUNICATIONS',
    copy: 'Where game events, news, and messages appear.',
    position: 'bottom',
  },
  {
    id: 'starmap-intro',
    target: '[data-tour-target="nav-tab-map"]',
    title: 'THE STARMAP',
    copy: 'Clicking here brings up the galaxy layout. Let\'s take a look.',
    position: 'bottom',
    route: 'sector',
  },
  {
    id: 'starmap-canvas',
    target: '[data-tour-target="starmap-container"]',
    title: 'NAVIGATING THE MAP',
    copy: 'You can drag the map to pan your view, and use your scroll wheel to zoom in and out. You can also click on any sector to view its details or plot a course.',
    position: 'center',
    route: 'map',
  },
  {
    id: 'starmap-legend',
    target: '[data-tour-target="starmap-legend"]',
    title: 'MAP LEGEND',
    copy: 'If you ever forget what the colors or icons mean, you can check the map legend here.',
    position: 'top-right',
    route: 'map',
  },
  {
    id: 'finish',
    target: 'body',
    title: 'READY TO FLY',
    copy: 'That\'s enough to get you moving. The universe can handle the rest.',
    position: 'center',
    route: 'sector',
  },
];
