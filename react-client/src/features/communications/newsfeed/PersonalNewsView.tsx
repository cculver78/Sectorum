import React, { useCallback, useEffect, useState } from 'react';
import { sectorumApi } from '../../../api/client';
import { usePlayerStore, useSessionStore } from '../../../state/stores';
import { SectorumLoadingState } from '../../../components/ui/SectorumLoadingState';
import { SectorumButton as Button } from '../../../components/ui/SectorumButton';
import type { GalaxyActivity } from '../../../models';

const RETENTION_DAYS = 30;
const NEWS_WINDOWS = [7, 15, RETENTION_DAYS] as const;

function formatLogDate(dateStr: string): string {
  const date = new Date(dateStr);
  if (Number.isNaN(date.getTime())) return dateStr;

  const mm = String(date.getMonth() + 1).padStart(2, '0');
  const dd = String(date.getDate()).padStart(2, '0');
  const yyyy = date.getFullYear();
  let hh = date.getHours();
  const min = String(date.getMinutes()).padStart(2, '0');
  const sec = String(date.getSeconds()).padStart(2, '0');
  const ampm = hh >= 12 ? 'PM' : 'AM';
  hh = hh % 12 || 12;
  return `${mm}/${dd}/${yyyy} ${hh}:${min}:${sec} ${ampm}`;
}

export const PersonalNewsView: React.FC = () => {
  const { player } = usePlayerStore();
  const galaxyId = player?.galaxyID ?? 0;
  const [newsEntries, setNewsEntries] = useState<GalaxyActivity[]>([]);
  const [selectedDays, setSelectedDays] = useState<number>(RETENTION_DAYS);
  const [isLoading, setIsLoading] = useState(false);

  const loadPersonalNews = useCallback(async (days: number) => {
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!sessionGuid || !galaxyId) {
      setNewsEntries([]);
      return;
    }

    setIsLoading(true);
    try {
      const entries = await sectorumApi.getPersonalNews(galaxyId, days, sessionGuid);
      const seenIds = new Set<number>();
      const uniqueEntries = entries.filter((entry) => {
        if (seenIds.has(entry.galaxyLogID)) return false;
        seenIds.add(entry.galaxyLogID);
        return true;
      });

      uniqueEntries.sort((a, b) => {
        const dateA = new Date(a.logDate).getTime();
        const dateB = new Date(b.logDate).getTime();
        return dateB - dateA;
      });
      setNewsEntries(uniqueEntries);
    } catch (error) {
      console.error('Failed to load personal news', error);
      setNewsEntries([]);
    } finally {
      setIsLoading(false);
    }
  }, [galaxyId]);

  useEffect(() => {
    void loadPersonalNews(selectedDays);
  }, [loadPersonalNews, selectedDays]);

  const refresh = () => {
    void loadPersonalNews(selectedDays);
  };

  return (
    <div
      className="sectorum-personal-news-console"
      style={{ display: 'flex', flexDirection: 'column', height: '100%', maxHeight: '100%', overflow: 'hidden' }}
    >
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: '1rem',
          padding: '0.75rem 1rem',
          borderBottom: '1px solid var(--sectorum-border)',
          flexShrink: 0,
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', gap: '0.35rem', flexWrap: 'wrap' }}>
          <span style={{ fontFamily: 'var(--font-mono)', fontSize: '0.85rem', color: 'var(--sectorum-text-muted)' }}>
            RANGE:
          </span>
          {NEWS_WINDOWS.map((days) => (
            <Button
              key={days}
              variant={selectedDays === days ? 'primary' : 'ghost'}
              size="sm"
              onClick={() => setSelectedDays(days)}
            >
              {days} DAYS
            </Button>
          ))}
        </div>

        <div style={{ display: 'flex', alignItems: 'center', gap: '0.75rem' }}>
          <span style={{ fontFamily: 'var(--font-mono)', fontSize: '1rem', fontWeight: 'bold', color: 'var(--sectorum-text-bright)' }}>
            PERSONAL NEWS
          </span>
          <Button
            variant="ghost"
            size="sm"
            onClick={refresh}
            disabled={isLoading}
            aria-label="Refresh personal news"
          >
            ↻
          </Button>
        </div>
      </div>

      <div style={{ flex: 1, overflowY: 'auto', padding: '0.5rem 1rem', minHeight: 0 }}>
        {isLoading ? (
          <div style={{ padding: '2rem' }}>
            <SectorumLoadingState message="QUERYING PERSONAL NEWS…" size="md" />
          </div>
        ) : newsEntries.length === 0 ? (
          <p className="text-muted font-mono" style={{ padding: '2rem', textAlign: 'center' }}>
            NO PERSONAL NEWS IN THE SELECTED WINDOW.
          </p>
        ) : (
          newsEntries.map((entry, index) => (
            <article
              key={entry.galaxyLogID}
              style={{
                padding: '0.55rem 0',
                borderBottom: '1px solid var(--sectorum-border)',
                fontFamily: 'var(--font-mono)',
                fontSize: '0.8rem',
                fontWeight: 'bold',
                color: index % 2 === 0 ? '#4488ff' : '#dd4444',
                lineHeight: 1.4,
              }}
            >
              <time dateTime={entry.logDate}>{formatLogDate(entry.logDate)}</time>
              <span>: {entry.message}</span>
            </article>
          ))
        )}
      </div>
    </div>
  );
};
