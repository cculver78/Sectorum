import { create } from 'zustand';

export type GameNoticeType = 'info' | 'success' | 'warning' | 'danger';

export interface GameNotice {
  id: string;
  type: GameNoticeType;
  title?: string;
  message: string;
  createdAt: number;
  raw?: string;
}

interface NoticeState {
  notices: GameNotice[];
  addNotice: (notice: Omit<GameNotice, 'id' | 'createdAt'> & { id?: string }) => void;
  removeNotice: (id: string) => void;
  clearNotices: () => void;
}

const MAX_NOTICES = 30;

export const useNoticeStore = create<NoticeState>((set) => ({
  notices: [],

  addNotice(notice) {
    const id = notice.id ?? `${Date.now()}-${Math.random().toString(36).substring(2, 7)}`;
    const fullNotice: GameNotice = {
      ...notice,
      id,
      createdAt: Date.now(),
    };

    set((state) => {
      // Prevent immediate duplicate notices with same message and type
      if (
        state.notices.length > 0 &&
        state.notices[0].message === fullNotice.message &&
        state.notices[0].type === fullNotice.type
      ) {
        return state;
      }

      // Keep telemetry readable while still clearing routine feedback automatically.
      setTimeout(() => {
        useNoticeStore.getState().removeNotice(id);
      }, 10_000);

      return {
        notices: [fullNotice, ...state.notices].slice(0, MAX_NOTICES),
      };
    });
  },

  removeNotice(id) {
    set((state) => ({
      notices: state.notices.filter((n) => n.id !== id),
    }));
  },

  clearNotices() {
    set({ notices: [] });
  },
}));
