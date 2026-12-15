import React, { useState, useEffect, useRef } from 'react';
import { sectorumApi } from '../../../api/client';
import { usePlayerStore, useSessionStore } from '../../../state/stores';
import { parseJsonPayload } from '../../../api/protocol';
import { strongUnescape } from '../../../utils/unescape';
import { SectorumLoadingState } from '../../../components/ui/SectorumLoadingState';
import { SectorumButton as Button } from '../../../components/ui/SectorumButton';
import { isFailureResponse } from '../../../api/protocolCodes';

interface GalaxyLogEntry {
  galaxyLogID: number;
  galaxyID: number;
  playerID: number;
  logDate: string;
  systemMessage: boolean;
  personalMessage: boolean;
  showAtLogin: boolean;
  messageViewed: boolean;
  message: string;
  galaxyName: string;
}


function formatLogDate(dateStr: string): string {
  try {
    const d = new Date(dateStr);
    if (isNaN(d.getTime())) return dateStr;
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    const dd = String(d.getDate()).padStart(2, '0');
    const yyyy = d.getFullYear();
    let hh = d.getHours();
    const min = String(d.getMinutes()).padStart(2, '0');
    const sec = String(d.getSeconds()).padStart(2, '0');
    const ampm = hh >= 12 ? 'PM' : 'AM';
    hh = hh % 12 || 12;
    return `${mm}/${dd}/${yyyy} ${hh}:${min}:${sec} ${ampm}`;
  } catch {
    return dateStr;
  }
}

function buildSearchDate(daysBack: number): string {
  const d = new Date();
  d.setDate(d.getDate() - daysBack);
  const yyyy = d.getFullYear();
  const mm = String(d.getMonth() + 1).padStart(2, '0');
  const dd = String(d.getDate()).padStart(2, '0');
  const hh = String(d.getHours()).padStart(2, '0');
  const min = String(d.getMinutes()).padStart(2, '0');
  const sec = String(d.getSeconds()).padStart(2, '0');
  return `${yyyy}-${mm}-${dd} ${hh}:${min}:${sec}`;
}

export const NewsFeedView: React.FC = () => {
  const { player } = usePlayerStore();
  const [logEntries, setLogEntries] = useState<GalaxyLogEntry[]>([]);
  const [isLoading, setIsLoading] = useState(false);
  const [displayType, setDisplayType] = useState<'MyLogs' | 'AllLogs'>('AllLogs');
  const [selectedDays, setSelectedDays] = useState(1);
  const scrollRef = useRef<HTMLDivElement>(null);

  const searchLogs = async (days: number, type: 'MyLogs' | 'AllLogs') => {
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!sessionGuid || !player?.galaxyID) return;

    setIsLoading(true);
    try {
      const dateString = buildSearchDate(days);
      const result = await sectorumApi.postCommand(
        'searchgalaxylog',
        sessionGuid,
        [player.galaxyID, dateString, type],
      );

      if (result && !isFailureResponse(result)) {
        const list = parseJsonPayload<any[]>(result) || [];
        const entries: GalaxyLogEntry[] = [];
        const seenIds = new Set<number>();

        for (const item of list) {
          const entry: GalaxyLogEntry = {
            galaxyLogID: Number(item.galaxyLogID) || 0,
            galaxyID: Number(item.galaxyID) || 0,
            playerID: Number(item.playerID) || 0,
            logDate: String(item.logDate || ''),
            systemMessage: Boolean(item.systemMessage),
            personalMessage: Boolean(item.personalMessage),
            showAtLogin: Boolean(item.showAtLogin),
            messageViewed: Boolean(item.messageViewed),
            message: strongUnescape(String(item.message || '')),
            galaxyName: String(item.galaxyName || ''),
          };


          // Skip duplicates
          if (seenIds.has(entry.galaxyLogID)) continue;
          seenIds.add(entry.galaxyLogID);

          entries.push(entry);
        }

        // Sort newest first
        entries.sort((a, b) => {
          const da = new Date(a.logDate).getTime();
          const db = new Date(b.logDate).getTime();
          return db - da;
        });

        setLogEntries(entries);
      } else {
        setLogEntries([]);
      }
    } catch (e) {
      console.error('Failed to search galaxy log', e);
      setLogEntries([]);
    } finally {
      setIsLoading(false);
    }
  };

  // Load on mount
  useEffect(() => {
    void searchLogs(selectedDays, displayType);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [player?.galaxyID]);

  const handleDisplayTypeChange = (type: 'MyLogs' | 'AllLogs') => {
    setDisplayType(type);
    void searchLogs(selectedDays, type);
  };

  const handleDaysChange = (days: number) => {
    setSelectedDays(days);
    void searchLogs(days, displayType);
  };

  const handleRefresh = () => {
    void searchLogs(selectedDays, displayType);
  };

  return (
    <div className="sectorum-newsfeed-console" style={{ display: 'flex', flexDirection: 'column', height: '100%', maxHeight: '100%', overflow: 'hidden' }}>
      {/* Header Controls */}
      <div style={{
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'space-between',
        padding: '0.75rem 1rem',
        borderBottom: '1px solid var(--sectorum-border)',
        flexShrink: 0,
      }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: '0.35rem', fontFamily: 'var(--font-mono)', fontSize: '0.85rem' }}>
          <Button
            variant={displayType === 'MyLogs' ? 'primary' : 'ghost'}
            size="sm"
            onClick={() => handleDisplayTypeChange('MyLogs')}
          >
            MY LOGS
          </Button>
          <span style={{ color: 'var(--sectorum-text-muted)' }}>/</span>
          <Button
            variant={displayType === 'AllLogs' ? 'primary' : 'ghost'}
            size="sm"
            onClick={() => handleDisplayTypeChange('AllLogs')}
          >
            ALL LOGS
          </Button>

          <span style={{ color: 'var(--sectorum-text-muted)', marginLeft: '0.75rem' }}>DAYS:</span>
          {[1, 3, 7].map((day) => (
            <Button
              key={day}
              variant={selectedDays === day ? 'primary' : 'ghost'}
              size="sm"
              onClick={() => handleDaysChange(day)}
            >
              {day}
            </Button>
          ))}
        </div>

        <div style={{ display: 'flex', alignItems: 'center', gap: '0.75rem' }}>
          <span style={{ fontFamily: 'var(--font-mono)', fontSize: '1rem', fontWeight: 'bold', color: 'var(--sectorum-text-bright)' }}>
            NEWS FEED
          </span>
          <Button
            variant="ghost"
            size="sm"
            onClick={handleRefresh}
            disabled={isLoading}
          >
            ↻
          </Button>
        </div>
      </div>

      {/* Log Entries */}
      <div
        ref={scrollRef}
        style={{
          flex: 1,
          overflowY: 'auto',
          padding: '0.5rem 1rem',
          minHeight: 0,
        }}
      >
        {isLoading ? (
          <div style={{ padding: '2rem' }}>
            <SectorumLoadingState message="QUERYING SUBSPACE LOGS…" size="md" />
          </div>
        ) : logEntries.length === 0 ? (
          <p className="text-muted font-mono" style={{ padding: '2rem', textAlign: 'center' }}>
            NO LOG ENTRIES FOUND.
          </p>
        ) : (
          logEntries.map((entry, index) => (
            <div
              key={entry.galaxyLogID}
              style={{
                padding: '0.35rem 0',
                fontFamily: 'var(--font-mono)',
                fontSize: '0.8rem',
                fontWeight: 'bold',
                color: index % 2 === 0 ? '#4488ff' : '#dd4444',
                lineHeight: 1.4,
              }}
            >
              {formatLogDate(entry.logDate)}: {entry.message}
            </div>
          ))
        )}
      </div>
    </div>
  );
};
