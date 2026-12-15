import { useState } from 'react';
import { DialogWindow } from '../components/DialogWindow';
import { useNotificationStore } from '../state/useNotificationStore';

interface NotificationCenterProps {
  onClose: () => void;
}

export function NotificationCenter({
  onClose,
}: NotificationCenterProps) {
  const [showPrefs, setShowPrefs] = useState(false);

  const notifications = useNotificationStore((state) => state.notifications);
  const preferences = useNotificationStore((state) => state.preferences);
  const acknowledgeNotification = useNotificationStore((state) => state.acknowledgeNotification);
  const acknowledgeAll = useNotificationStore((state) => state.acknowledgeAll);
  const clearNotifications = useNotificationStore((state) => state.clearNotifications);
  const updatePreferences = useNotificationStore((state) => state.updatePreferences);
  const requestDesktopPermission = useNotificationStore((state) => state.requestDesktopPermission);

  const unreadCount = notifications.filter((n) => !n.acknowledged).length;

  return (
    <DialogWindow
      title="S.W.A.R.M. Notifications"
      onClose={onClose}
      initialWidth={520}
      initialHeight={400}
      minWidth={400}
      minHeight={280}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '8px' }}>
        {/* Header / Summary */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', borderBottom: '1px solid #808080', paddingBottom: '4px' }}>
          <span style={{ fontSize: '12px', fontWeight: 'bold' }}>
            {unreadCount > 0 ? `${unreadCount} unacknowledged notice(s)` : 'All notices acknowledged'}
          </span>
          <button
            type="button"
            className="win31-button"
            onClick={() => setShowPrefs(!showPrefs)}
            style={{ fontSize: '11px', padding: '1px 6px' }}
          >
            {showPrefs ? 'View Notices' : 'Preferences'}
          </button>
        </div>

        {/* Content Area */}
        <div style={{ flex: 1, overflowY: 'auto', background: '#fff', border: '1px solid #808080', padding: '6px' }}>
          {showPrefs ? (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '10px', fontSize: '12px' }}>
              <div style={{ fontWeight: 'bold', borderBottom: '1px solid #ccc', paddingBottom: '2px' }}>
                Notification Preferences
              </div>
              <label style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                <input
                  type="checkbox"
                  checked={preferences.desktopNotifications}
                  onChange={async (e) => {
                    if (e.target.checked) {
                      await requestDesktopPermission();
                    } else {
                      updatePreferences({ desktopNotifications: false });
                    }
                  }}
                />
                Enable Browser Desktop Notifications (active session only)
              </label>
              <label style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                <input
                  type="checkbox"
                  checked={preferences.notificationSounds}
                  onChange={(e) => updatePreferences({ notificationSounds: e.target.checked })}
                />
                Play notification audio alerts
              </label>

              <div style={{ fontWeight: 'bold', marginTop: '6px' }}>Mute Severities:</div>
              <div style={{ display: 'flex', gap: '16px', marginLeft: '8px' }}>
                <label style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
                  <input
                    type="checkbox"
                    checked={preferences.mutedSeverities.info}
                    onChange={(e) =>
                      updatePreferences({
                        mutedSeverities: { ...preferences.mutedSeverities, info: e.target.checked },
                      })
                    }
                  />
                  Mute INFO
                </label>
                <label style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
                  <input
                    type="checkbox"
                    checked={preferences.mutedSeverities.warning}
                    onChange={(e) =>
                      updatePreferences({
                        mutedSeverities: { ...preferences.mutedSeverities, warning: e.target.checked },
                      })
                    }
                  />
                  Mute WARNING
                </label>
                <label style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
                  <input
                    type="checkbox"
                    checked={preferences.mutedSeverities.critical}
                    onChange={(e) =>
                      updatePreferences({
                        mutedSeverities: { ...preferences.mutedSeverities, critical: e.target.checked },
                      })
                    }
                  />
                  Mute CRITICAL
                </label>
              </div>
            </div>
          ) : notifications.length === 0 ? (
            <div style={{ padding: '24px', textAlign: 'center', color: '#666', fontSize: '12px' }}>
              No notifications received.
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '6px' }}>
              {notifications.map((n) => {
                const isCrit = n.severity === 'critical';
                const isWarn = n.severity === 'warning';
                return (
                  <div
                    key={n.id}
                    style={{
                      display: 'flex',
                      alignItems: 'flex-start',
                      gap: '8px',
                      padding: '6px',
                      border: '1px solid',
                      borderColor: isCrit ? '#cc0000' : isWarn ? '#b38600' : '#808080',
                      background: n.acknowledged
                        ? '#f4f4f4'
                        : isCrit
                        ? '#ffe6e6'
                        : isWarn
                        ? '#fff9e6'
                        : '#eef6ff',
                      opacity: n.acknowledged ? 0.75 : 1,
                    }}
                  >
                    <span
                      style={{
                        padding: '1px 5px',
                        fontSize: '10px',
                        fontWeight: 'bold',
                        color: '#fff',
                        background: isCrit ? '#cc0000' : isWarn ? '#b38600' : '#0066cc',
                        borderRadius: '2px',
                        textTransform: 'uppercase',
                      }}
                    >
                      {n.severity}
                    </span>
                    <div style={{ flex: 1, fontSize: '11px' }}>
                      <div style={{ display: 'flex', justifyContent: 'space-between', color: '#444' }}>
                        <span>{n.source || 'SWARM SCRIPT'}</span>
                        <span style={{ fontSize: '10px' }}>{new Date(n.timestamp).toLocaleTimeString()}</span>
                      </div>
                      <div style={{ marginTop: '2px', color: '#000', fontWeight: n.acknowledged ? 'normal' : 'bold' }}>
                        {n.message}
                      </div>
                    </div>
                    {!n.acknowledged && (
                      <button
                        type="button"
                        className="win31-button"
                        onClick={() => acknowledgeNotification(n.id)}
                        style={{ fontSize: '10px', padding: '1px 5px' }}
                      >
                        Ack
                      </button>
                    )}
                  </div>
                );
              })}
            </div>
          )}
        </div>

        {/* Footer Buttons */}
        <div style={{ display: 'flex', justifyContent: 'space-between', borderTop: '1px solid #808080', paddingTop: '6px' }}>
          <div style={{ display: 'flex', gap: '6px' }}>
            <button
              type="button"
              className="win31-button"
              onClick={acknowledgeAll}
              disabled={unreadCount === 0}
            >
              Acknowledge All
            </button>
            <button
              type="button"
              className="win31-button"
              onClick={clearNotifications}
              disabled={notifications.length === 0}
            >
              Clear All
            </button>
          </div>
          <button type="button" className="win31-button" onClick={onClose} style={{ minWidth: '60px' }}>
            Close
          </button>
        </div>
      </div>
    </DialogWindow>
  );
}
