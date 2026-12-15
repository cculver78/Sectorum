const SESSION_KEY = 'sectorum.swarm.session';
const GALAXY_KEY = 'sectorum.swarm.galaxy';

function getStorage(type: 'local' | 'session'): Storage | null {
  try {
    if (typeof window === 'undefined') return null;
    return type === 'local' ? window.localStorage : window.sessionStorage;
  } catch {
    return null;
  }
}

export function saveSwarmSession(guid: string): void {
  try {
    getStorage('local')?.setItem(SESSION_KEY, guid);
  } catch {
    // Browser privacy settings can disable storage. Keep the session in memory.
  }
}

export function loadSwarmSession(): string | null {
  try {
    return getStorage('local')?.getItem(SESSION_KEY) ?? null;
  } catch {
    return null;
  }
}

export function clearSwarmSession(): void {
  try {
    getStorage('local')?.removeItem(SESSION_KEY);
  } catch {
    // Ignore storage cleanup failures.
  }
}

export function saveSwarmGalaxy(galaxyId: number): void {
  try {
    getStorage('session')?.setItem(GALAXY_KEY, String(galaxyId));
  } catch {
    // Galaxy selection remains available in the in-memory store.
  }
}

export function loadSwarmGalaxy(): number | null {
  try {
    const val = getStorage('session')?.getItem(GALAXY_KEY);
    if (!val) return null;
    const galaxyId = Number.parseInt(val, 10);
    return Number.isInteger(galaxyId) && galaxyId > 0 ? galaxyId : null;
  } catch {
    return null;
  }
}

export function clearSwarmGalaxy(): void {
  try {
    getStorage('session')?.removeItem(GALAXY_KEY);
  } catch {
    // Ignore storage cleanup failures.
  }
}
