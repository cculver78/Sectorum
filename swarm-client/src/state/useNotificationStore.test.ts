import { describe, it, expect, beforeEach } from 'vitest';
import { useNotificationStore } from './useNotificationStore';

describe('useNotificationStore', () => {
  beforeEach(() => {
    useNotificationStore.getState().clearNotifications();
    useNotificationStore.getState().updatePreferences({
      mutedSeverities: { info: false, warning: false, critical: false },
      desktopNotifications: false,
    });
  });

  it('adds notifications and stores them chronologically', () => {
    useNotificationStore.getState().addNotification('info', 'Test info notice', 'TEST_SCRIPT');
    useNotificationStore.getState().addNotification('warning', 'Test warning notice', 'TEST_SCRIPT');

    const list = useNotificationStore.getState().notifications;
    expect(list).toHaveLength(2);
    expect(list[0].severity).toBe('warning');
    expect(list[1].severity).toBe('info');
    expect(list[0].acknowledged).toBe(false);
  });

  it('filters out notifications for muted severities', () => {
    useNotificationStore.getState().updatePreferences({
      mutedSeverities: { info: true, warning: false, critical: false },
    });

    useNotificationStore.getState().addNotification('info', 'Muted info notice');
    useNotificationStore.getState().addNotification('critical', 'Unmuted critical notice');

    const list = useNotificationStore.getState().notifications;
    expect(list).toHaveLength(1);
    expect(list[0].severity).toBe('critical');
  });

  it('acknowledges individual and all notifications', () => {
    useNotificationStore.getState().addNotification('info', 'Notice 1');
    useNotificationStore.getState().addNotification('warning', 'Notice 2');

    const list = useNotificationStore.getState().notifications;
    useNotificationStore.getState().acknowledgeNotification(list[0].id);

    const updated = useNotificationStore.getState().notifications;
    expect(updated[0].acknowledged).toBe(true);
    expect(updated[1].acknowledged).toBe(false);

    useNotificationStore.getState().acknowledgeAll();
    expect(useNotificationStore.getState().notifications.every((n) => n.acknowledged)).toBe(true);
  });

  it('bounds history to max 100 items', () => {
    for (let i = 0; i < 110; i++) {
      useNotificationStore.getState().addNotification('info', `Notice ${i}`);
    }

    expect(useNotificationStore.getState().notifications).toHaveLength(100);
  });
});
