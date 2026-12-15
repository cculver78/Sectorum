import { usePublicActivityStore } from '../state/stores';
import type { GalaxyActivity } from '../models';
import { getActivityPresentation } from '../features/activity/activityPresentation';

export function RecentActivityPanel() {
  const activities = usePublicActivityStore((state) => state.activities);
  const status = usePublicActivityStore((state) => state.status);
  const error = usePublicActivityStore((state) => state.error);
  const load = usePublicActivityStore((state) => state.load);

  return (
    <section className="landing-panel landing-activity-panel" aria-labelledby="recent-activity-heading">
      <header className="landing-panel-header">
        <div className="landing-panel-title">
          <span className="landing-status-dot landing-status-dot-amber" aria-hidden="true" />
          <h2 id="recent-activity-heading">Recent activity</h2>
        </div>
        <button
          className="landing-refresh"
          type="button"
          aria-label="Refresh recent activity"
          onClick={() => void load()}
          disabled={status === 'loading'}
        >
          <RefreshIcon spinning={status === 'loading'} />
        </button>
      </header>

      <div className="landing-activity-scroll">
        {status === 'loading' && activities.length === 0 && <p className="landing-empty">Listening to the galaxy network…</p>}
        {status === 'error' && <p className="landing-empty landing-empty-error">{error}</p>}
        {status === 'ready' && activities.length === 0 && <p className="landing-empty">No recent public activity.</p>}
        {activities.map((activity) => <ActivityEntry key={activity.galaxyLogID} activity={activity} />)}
      </div>
    </section>
  );
}

function ActivityEntry({ activity }: { activity: GalaxyActivity }) {
  const presentation = getActivityPresentation(activity);
  return (
    <article className="landing-activity-entry">
      <span className={`landing-activity-icon landing-activity-tone-${presentation.tone}`} aria-hidden="true" title={presentation.label}>
        <ActivityIcon icon={presentation.icon} />
      </span>
      <div>
        <div className="landing-activity-meta">
          <time dateTime={activity.logDate}>{formatActivityDateTime(activity.logDate)}</time>
          <strong>{activity.galaxyName}</strong>
        </div>
        <p>{activity.message}</p>
      </div>
    </article>
  );
}



export function formatActivityDateTime(value: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '--/--/---- --:--:--';

  const datePart = date.toLocaleDateString([], {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  });
  const timePart = date.toLocaleTimeString([], {
    hour: 'numeric',
    minute: '2-digit',
    second: '2-digit',
  });

  return `${datePart} ${timePart}`;
}

function ActivityIcon({ icon }: { icon: string }) {
  if (icon === 'market') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M3 20h18M5 16l4-5 4 2 6-8" /><path d="M15 5h4v4" /></svg>;
  if (icon === 'radar') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9" /><circle cx="12" cy="12" r="1" /><path d="m12 12 6-6M12 3v2M21 12h-2M12 21v-2M3 12h2" /><path d="M5.6 5.6a9 9 0 0 1 12.8 0" /></svg>;
  if (icon === 'swords') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="m5 5 6 6M19 5l-6 6" /><path d="m5 5 2-.5.5 2M19 5l-2-.5-.5 2" /><path d="m14 17-2 2-2-2" /><path d="M12 12v7" /><path d="m7 17 2 2M17 17l-2 2" /></svg>;
  if (icon === 'money') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="8" /><path d="M12 7v10M15 9.5c-.7-.7-1.6-1-3-1-1.5 0-2.5.7-2.5 1.7 0 2.7 5.5 1 5.5 3.8 0 1.1-1 1.8-2.7 1.8-1.2 0-2.3-.4-3-1.1" /></svg>;
  if (icon === 'wrench') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z" /></svg>;
  if (icon === 'explosion') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M19 14.5a3.5 3.5 0 0 0-3-5.5 5 5 0 0 0-10 0 3.5 3.5 0 0 0 0 7h13M12 22v-3M16.5 21l-1.5-2.5M7.5 21l1.5-2.5" /></svg>;
  if (icon === 'shield') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" /></svg>;
  if (icon === 'globe') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="10" /><path d="M2 12h20M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z" /></svg>;
  if (icon === 'building') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><rect x="4" y="2" width="16" height="20" rx="2" ry="2" /><path d="M9 22v-4h6v4M8 6h.01M16 6h.01M12 6h.01M12 10h.01M12 14h.01M16 10h.01M16 14h.01M8 10h.01M8 14h.01" /></svg>;
  if (icon === 'casino') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="2" ry="2" /><path d="M12 8h.01M8 12h.01M16 12h.01M12 16h.01" /></svg>;
  if (icon === 'system') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="2" /><path d="M5.6 5.6a9 9 0 0 0 0 12.8M18.4 5.6a9 9 0 0 1 0 12.8" /></svg>;
  if (icon === 'rocket') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M14.5 5.5c2.4-2.4 5.1-2.8 6-2 .8.9.4 3.6-2 6L13 15l-4-4 5.5-5.5Z" /><path d="m9 11-3 .5-3 3 5 .5.5 5 3-3 .5-3" /></svg>;
  if (icon === 'star') return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" /></svg>;
  return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="10" /><path d="M12 16v-4M12 8h.01" /></svg>;
}

function RefreshIcon({ spinning }: { spinning: boolean }) {
  return <svg className={spinning ? 'landing-icon-spinning' : ''} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M20 11a8.1 8.1 0 0 0-14.8-3L3 11" /><path d="M3 5v6h6M4 13a8.1 8.1 0 0 0 14.8 3L21 13" /><path d="M21 19v-6h-6" /></svg>;
}
