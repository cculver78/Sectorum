import type { GalaxyActivity } from '../../models';

export type ActivityCategory =
  | 'TRAVEL'
  | 'ECONOMY'
  | 'CONSTRUCTION'
  | 'COMBAT'
  | 'DESTRUCTION'
  | 'DEFENSE'
  | 'EXPLORATION'
  | 'PLANET'
  | 'CORPORATION'
  | 'CASINO'
  | 'SYSTEM'
  | 'UNKNOWN';

export type ActivityTone = 'primary' | 'success' | 'warning' | 'danger' | 'info' | 'muted';

export interface ActivityPresentation {
  category: ActivityCategory;
  icon: string;
  tone: ActivityTone;
  label: string;
}

export function getActivityPresentation(event: Pick<GalaxyActivity, 'message'>): ActivityPresentation {
  const lower = event.message.toLowerCase();

  if (lower.startsWith('market advisory:')) {
    return { category: 'ECONOMY', icon: 'market', tone: 'warning', label: 'Galaxy Director: Market Price Event' };
  }

  if (lower.startsWith('exploration dispatch:')) {
    return { category: 'EXPLORATION', icon: 'radar', tone: 'info', label: 'Galaxy Director: New Discovery' };
  }

  // 0. SWARM Login
  if (/(logged in via s\.w\.a\.r\.m\.)/.test(lower)) {
    return { category: 'SYSTEM', icon: 'star', tone: 'success', label: 'SWARM Login' };
  }

  // Galaxy names are free text, so classify the join action before matching words in the name.
  if (/\bhas joined the\b.*\bgalaxy\b/.test(lower)) {
    return { category: 'TRAVEL', icon: 'rocket', tone: 'primary', label: 'Travel/Entry' };
  }

  // 1. Destruction (Most specific, requires danger tone)
  if (/(destroyed|killed|deactivates the red matter|destroyed the|destroyed!)/.test(lower)) {
    return { category: 'DESTRUCTION', icon: 'explosion', tone: 'danger', label: 'Destruction' };
  }

  // 2. Planet Events
  if (/(planet|homeworld|colonists|conquers|claims ownership)/.test(lower)) {
    return { category: 'PLANET', icon: 'globe', tone: 'primary', label: 'Planet Event' };
  }

  // 3. Corporation Events
  if (/(corporation|ceo)/.test(lower)) {
    return { category: 'CORPORATION', icon: 'building', tone: 'primary', label: 'Corporation Event' };
  }

  // 4. Casino Events
  if (/(casino|wins \$.* at|loses \$.* at|ties a game of)/.test(lower)) {
    return { category: 'CASINO', icon: 'casino', tone: 'warning', label: 'Casino Event' };
  }

  // 5. Construction
  if (/(builds a new port|builds a citadel|upgrades a port|upgrades a citadel)/.test(lower)) {
    return { category: 'CONSTRUCTION', icon: 'wrench', tone: 'warning', label: 'Construction' };
  }

  // 6. Economy
  if (/(buys a port|sells a port|trade agreement|sold an artifact|withdraws port-owner profit)/.test(lower)) {
    return { category: 'ECONOMY', icon: 'money', tone: 'warning', label: 'Economy' };
  }

  // 7. Defense / Tactical
  if (/(deploy|red matter device)/.test(lower)) {
    return { category: 'DEFENSE', icon: 'shield', tone: 'info', label: 'Defense/Tactical' };
  }

  // 8. Combat (Attacks, Raids, Bounties, Stealing, Robbing, PvE threat clears)
  if (/\b(?:attack(?:s|ed|ing)?|raid(?:s|ed|ing)?|bount(?:y|ies)|robs?|robbing|combat|fires?|fired|firing|missiles?|pve threat objectives?|steal(?:s|ing)?)\b/.test(lower)) {
    return { category: 'COMBAT', icon: 'crosshair', tone: 'danger', label: 'Combat' };
  }

  // 9. Travel / Entry
  if (/(joins|joined|enters|entered|warp|arrival|arrives|arrived|moves|materializes|streaks|sublight|entry|entrance|appears|glides|drifts|cruises|emerges|fled|escape pod|floats in|slips through a rift|rises from the stellar dust|descends like a comet from the outer rim|teleport)/.test(lower)) {
    return { category: 'TRAVEL', icon: 'rocket', tone: 'primary', label: 'Travel/Entry' };
  }

  // 10. System
  if (/(system|drone|wormhole|stabilized|scan|hail|changes its name)/.test(lower)) {
    return { category: 'SYSTEM', icon: 'system', tone: 'success', label: 'System Event' };
  }

  // Fallback
  return { category: 'UNKNOWN', icon: 'info', tone: 'muted', label: 'Unknown Activity' };
}
