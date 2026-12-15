import React, { useState } from 'react';
import { useNoticeStore, type GameNotice } from '../../state/noticeStore';
import { useSessionStore } from '../../state/stores';
import { SectorumBadge } from '../ui/SectorumBadge';

export function GameNotices() {
  const notices = useNoticeStore((state) => state.notices);
  const removeNotice = useNoticeStore((state) => state.removeNotice);
  const clearNotices = useNoticeStore((state) => state.clearNotices);
  const sessionUser = useSessionStore(s => s.user);
  const isAdmin = !!(sessionUser?.isAdmin && sessionUser?.loginID && ['chuck', 'mike'].includes(sessionUser.loginID.toLowerCase()));

  const [expandedNoticeId, setExpandedNoticeId] = useState<string | null>(null);

  if (notices.length === 0) return null;

  const latestNotice = notices[0];

  return (
    <div className="sectorum-game-notices-container" aria-live="polite">
      <div className="sectorum-notices-header">
        <div className="sectorum-notices-title-row">
          <span className="sectorum-eyebrow">FEEDBACK // TELEMETRY LOG</span>
          <span className="sectorum-notices-count font-mono">{notices.length} event{notices.length > 1 ? 's' : ''}</span>
        </div>
        {notices.length > 1 && (
          <button
            type="button"
            className="sectorum-notices-clear-btn font-mono"
            onClick={clearNotices}
          >
            Clear Log
          </button>
        )}
      </div>

      <div className="sectorum-notices-list">
        {notices.slice(0, 3).map((notice) => (
          <NoticeItem
            key={notice.id}
            notice={notice}
            isLatest={notice.id === latestNotice.id}
            isExpanded={expandedNoticeId === notice.id}
            isAdmin={isAdmin}
            onToggleExpand={() =>
              setExpandedNoticeId(expandedNoticeId === notice.id ? null : notice.id)
            }
            onDismiss={() => removeNotice(notice.id)}
          />
        ))}
      </div>
    </div>
  );
}

interface NoticeItemProps {
  notice: GameNotice;
  isLatest: boolean;
  isExpanded: boolean;
  isAdmin?: boolean;
  onToggleExpand: () => void;
  onDismiss: () => void;
}

function NoticeItem({
  notice,
  isLatest,
  isExpanded,
  isAdmin,
  onToggleExpand,
  onDismiss,
}: NoticeItemProps) {
  const badgeVariant =
    notice.type === 'danger'
      ? 'danger'
      : notice.type === 'warning'
      ? 'warning'
      : notice.type === 'success'
      ? 'success'
      : 'info';

  return (
    <div
      className={`sectorum-notice-item sectorum-notice-${notice.type} ${
        isLatest ? 'sectorum-notice-latest' : ''
      }`}
      role="button"
      tabIndex={0}
      title="Click to dismiss"
      onClick={onDismiss}
      onKeyDown={(event) => {
        if (event.key === 'Enter' || event.key === ' ') {
          event.preventDefault();
          onDismiss();
        }
      }}
    >
      <div className="sectorum-notice-content-row">
        <SectorumBadge variant={badgeVariant} size="sm">
          {notice.type.toUpperCase()}
        </SectorumBadge>

        <div className="sectorum-notice-message-wrap">
          {notice.title && (
            <span className="sectorum-notice-title font-display">{notice.title}</span>
          )}
          <span className="sectorum-notice-message">{notice.message}</span>
        </div>

        <div className="sectorum-notice-actions">
          {notice.raw && isAdmin && (
            <button
              type="button"
              className="sectorum-notice-btn-raw font-mono"
              onClick={(event) => {
                event.stopPropagation();
                onToggleExpand();
              }}
              title="Toggle raw protocol details"
            >
              {isExpanded ? 'Hide Raw' : 'Raw'}
            </button>
          )}
          <button
            type="button"
            className="sectorum-notice-btn-close"
            onClick={(event) => {
              event.stopPropagation();
              onDismiss();
            }}
            aria-label="Dismiss notice"
          >
            ×
          </button>
        </div>
      </div>

      {isExpanded && notice.raw && (
        <pre className="sectorum-notice-raw-block font-mono">
          {notice.raw}
        </pre>
      )}
    </div>
  );
}
