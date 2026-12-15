import { create } from 'zustand';

export interface SwarmNotification {
  id: string;
  timestamp: number;
  severity: 'info' | 'warning' | 'critical';
  message: string;
  acknowledged: boolean;
  source?: string;
}

export interface NotificationPreferences {
  desktopNotifications: boolean;
  notificationSounds: boolean;
  mutedSeverities: {
    info: boolean;
    warning: boolean;
    critical: boolean;
  };
  maxHistory: number;
}

export interface NotificationStoreState {
  notifications: SwarmNotification[];
  preferences: NotificationPreferences;

  addNotification: (
    severity: 'info' | 'warning' | 'critical',
    message: string,
    source?: string
  ) => void;
  acknowledgeNotification: (id: string) => void;
  acknowledgeAll: () => void;
  clearNotifications: () => void;
  updatePreferences: (updates: Partial<NotificationPreferences>) => void;
  requestDesktopPermission: () => Promise<boolean>;
}

const STORAGE_KEY_NOTIFS = 'sectorum.swarm.notifications';
const STORAGE_KEY_PREFS = 'sectorum.swarm.notification_prefs';

function loadStoredNotifications(): SwarmNotification[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY_NOTIFS);
    if (!raw) return [];
    return JSON.parse(raw) as SwarmNotification[];
  } catch {
    return [];
  }
}

function loadStoredPreferences(): NotificationPreferences {
  const defaults: NotificationPreferences = {
    desktopNotifications: false,
    notificationSounds: true,
    mutedSeverities: {
      info: false,
      warning: false,
      critical: false,
    },
    maxHistory: 100,
  };
  try {
    const raw = localStorage.getItem(STORAGE_KEY_PREFS);
    if (!raw) return defaults;
    return { ...defaults, ...JSON.parse(raw) };
  } catch {
    return defaults;
  }
}

function saveNotifications(items: SwarmNotification[]): void {
  try {
    localStorage.setItem(STORAGE_KEY_NOTIFS, JSON.stringify(items.slice(0, 100)));
  } catch {
    // ignore storage errors
  }
}

function savePreferences(prefs: NotificationPreferences): void {
  try {
    localStorage.setItem(STORAGE_KEY_PREFS, JSON.stringify(prefs));
  } catch {
    // ignore storage errors
  }
}

let notifIdCounter = 0;

type AudioWindow = Window & typeof globalThis & { webkitAudioContext?: typeof AudioContext };

function playNotificationSound(severity: SwarmNotification['severity']): void {
  if (typeof window === 'undefined') return;

  try {
    const audioWindow = window as AudioWindow;
    const AudioContextConstructor = window.AudioContext || audioWindow.webkitAudioContext;
    if (!AudioContextConstructor) return;

    const context = new AudioContextConstructor();
    const oscillator = context.createOscillator();
    const gain = context.createGain();
    const frequency = severity === 'critical' ? 880 : severity === 'warning' ? 660 : 520;
    const endAt = context.currentTime + 0.12;

    oscillator.type = 'square';
    oscillator.frequency.value = frequency;
    gain.gain.setValueAtTime(0.04, context.currentTime);
    gain.gain.exponentialRampToValueAtTime(0.001, endAt);
    oscillator.connect(gain);
    gain.connect(context.destination);
    oscillator.addEventListener('ended', () => void context.close());
    oscillator.start();
    oscillator.stop(endAt);
    if (context.state === 'suspended') void context.resume().catch(() => undefined);
  } catch {
    // Audio is an optional enhancement and may be unavailable or blocked by the browser.
  }
}

export const useNotificationStore = create<NotificationStoreState>((set, get) => ({
  notifications: loadStoredNotifications(),
  preferences: loadStoredPreferences(),

  addNotification: (severity, message, source) => {
    const prefs = get().preferences;
    if (prefs.mutedSeverities[severity]) {
      return;
    }

    notifIdCounter = (notifIdCounter + 1) % 1000000;
    const newNotif: SwarmNotification = {
      id: `notif_${Date.now()}_${notifIdCounter}`,
      timestamp: Date.now(),
      severity,
      message,
      acknowledged: false,
      source,
    };

    set((state) => {
      const updated = [newNotif, ...state.notifications].slice(0, state.preferences.maxHistory || 100);
      saveNotifications(updated);
      return { notifications: updated };
    });

    if (prefs.notificationSounds) {
      playNotificationSound(severity);
    }

    // Mirror to browser desktop notification if enabled and permitted
    if (prefs.desktopNotifications && typeof window !== 'undefined' && 'Notification' in window) {
      if (Notification.permission === 'granted') {
        try {
          new Notification(`S.W.A.R.M. [${severity.toUpperCase()}]`, {
            body: message,
          });
        } catch {
          // ignore notification trigger errors
        }
      }
    }
  },

  acknowledgeNotification: (id) => {
    set((state) => {
      const updated = state.notifications.map((n) =>
        n.id === id ? { ...n, acknowledged: true } : n
      );
      saveNotifications(updated);
      return { notifications: updated };
    });
  },

  acknowledgeAll: () => {
    set((state) => {
      const updated = state.notifications.map((n) => ({ ...n, acknowledged: true }));
      saveNotifications(updated);
      return { notifications: updated };
    });
  },

  clearNotifications: () => {
    saveNotifications([]);
    set({ notifications: [] });
  },

  updatePreferences: (updates) => {
    set((state) => {
      const updatedPrefs = { ...state.preferences, ...updates };
      savePreferences(updatedPrefs);
      return { preferences: updatedPrefs };
    });
  },

  requestDesktopPermission: async () => {
    if (typeof window === 'undefined' || !('Notification' in window)) {
      return false;
    }
    try {
      const permission = await Notification.requestPermission();
      const granted = permission === 'granted';
      get().updatePreferences({ desktopNotifications: granted });
      return granted;
    } catch {
      return false;
    }
  },
}));
