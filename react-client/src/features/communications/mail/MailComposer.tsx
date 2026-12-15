import React, { useEffect, useMemo, useRef, useState } from 'react';
import { useCommunicationsStore } from '../../../state/useCommunicationsStore';
import type { Email, Player } from '../../../models';
import { SectorumButton as Button } from '../../../components/ui/SectorumButton';
import { usePlayerStore, useSessionStore } from '../../../state/stores';
import { sectorumApi } from '../../../api/client';
import { resolvePlayerName } from '../../../utils/playerResolver';

interface MailComposerProps {
  replyTo: Email | null;
  initialToPlayerName?: string;
  onClose: () => void;
}

export const MailComposer: React.FC<MailComposerProps> = ({ replyTo, initialToPlayerName, onClose }) => {
  const [toPlayerName, setToPlayerName] = useState(replyTo ? replyTo.fromPlayerName : (initialToPlayerName || ''));
  const [subject, setSubject] = useState(() => {
    if (!replyTo) return '';
    return replyTo.subject.toUpperCase().startsWith('RE:') 
      ? replyTo.subject 
      : `RE: ${replyTo.subject}`;
  });
  const [text, setText] = useState('');
  const [isSending, setIsSending] = useState(false);
  const [error, setError] = useState('');
  const [players, setPlayers] = useState<Player[]>([]);
  const [isLoadingPlayers, setIsLoadingPlayers] = useState(false);
  const [showPlayerSuggestions, setShowPlayerSuggestions] = useState(false);

  const sendEmail = useCommunicationsStore(state => state.sendEmail);
  const player = usePlayerStore(state => state.player);
  const galaxyId = player?.galaxyID;
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const playerPickerRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (replyTo || !galaxyId || !sessionGuid) return;

    let mounted = true;
    setIsLoadingPlayers(true);
    void sectorumApi.getPlayerList(galaxyId, sessionGuid)
      .then((loadedPlayers) => {
        if (mounted) setPlayers(loadedPlayers);
      })
      .catch(() => {
        // Free-form entry remains available if the player directory is
        // temporarily unavailable; send-time resolution handles that case.
      })
      .finally(() => {
        if (mounted) setIsLoadingPlayers(false);
      });

    return () => {
      mounted = false;
    };
  }, [galaxyId, replyTo, sessionGuid]);

  useEffect(() => {
    const handleOutsideClick = (event: MouseEvent) => {
      if (playerPickerRef.current && !playerPickerRef.current.contains(event.target as Node)) {
        setShowPlayerSuggestions(false);
      }
    };
    document.addEventListener('mousedown', handleOutsideClick);
    return () => document.removeEventListener('mousedown', handleOutsideClick);
  }, []);

  const matchingPlayers = useMemo(() => {
    const query = toPlayerName.trim().toLowerCase();
    return players
      .filter((candidate) => candidate.galaxyID === galaxyId)
      .filter((candidate) => candidate.userID > 0 && !candidate.npc && !candidate.isAlien)
      .filter((candidate) => candidate.playerID !== player?.playerID)
      .filter((candidate) => candidate.playerName.toLowerCase().includes(query));
  }, [galaxyId, players, player?.playerID, toPlayerName]);

  const handleSend = async () => {
    if (!toPlayerName.trim() || !subject.trim() || !text.trim()) {
      setError('All fields are required.');
      return;
    }

    setIsSending(true);
    setError('');
    
    try {
      const galaxyId = usePlayerStore.getState().player?.galaxyID;
      const resolvedName = galaxyId ? await resolvePlayerName(galaxyId, toPlayerName.trim()) : toPlayerName.trim();

      const success = await sendEmail(resolvedName, subject, text);
      if (success) {
        onClose();
      } else {
        setError('Failed to send mail. Target player may not exist.');
      }
    } catch (e: any) {
      setError(e.message || 'An error occurred while sending.');
    } finally {
      setIsSending(false);
    }
  };

  const selectPlayer = (selectedPlayer: Player) => {
    setToPlayerName(selectedPlayer.playerName);
    setShowPlayerSuggestions(false);
  };

  return (
    <div className="sectorum-mail-composer">
      {error && <div className="sectorum-form-error">{error}</div>}
      
      <div>
        <label className="sectorum-form-label">To Player</label>
        <div className="sectorum-autocomplete-wrapper" ref={playerPickerRef}>
          <input
            type="text"
            className="sectorum-form-control"
            value={toPlayerName}
            onChange={e => {
              setToPlayerName(e.target.value);
              setShowPlayerSuggestions(true);
            }}
            onFocus={() => setShowPlayerSuggestions(true)}
            disabled={!!replyTo}
            placeholder="Commander Name"
            autoComplete="off"
            aria-autocomplete="list"
            aria-expanded={showPlayerSuggestions && !replyTo}
          />
          {!replyTo && (showPlayerSuggestions || toPlayerName) && (
            <div className="text-xs text-sectorum-primary/60" style={{ marginTop: '0.35rem' }}>
              {isLoadingPlayers ? 'LOADING COMMANDER DIRECTORY…' : 'SELECT A COMMANDER OR TYPE TO FILTER'}
            </div>
          )}
          {!replyTo && showPlayerSuggestions && matchingPlayers.length > 0 && (
            <ul className="sectorum-autocomplete-list" role="listbox">
              {matchingPlayers.map((candidate) => (
                <li
                  key={candidate.playerID}
                  className="sectorum-autocomplete-item"
                  role="option"
                  aria-selected={candidate.playerName === toPlayerName}
                  onMouseDown={() => selectPlayer(candidate)}
                >
                  {candidate.playerName}
                </li>
              ))}
            </ul>
          )}
        </div>
      </div>

      <div>
        <label className="sectorum-form-label">Subject</label>
        <input 
          type="text" 
          className="sectorum-form-control"
          value={subject}
          onChange={e => setSubject(e.target.value)}
          placeholder="Message Subject"
        />
      </div>

      <div>
        <label className="sectorum-form-label">Message</label>
        <textarea 
          className="sectorum-form-control"
          rows={6}
          value={text}
          onChange={e => setText(e.target.value)}
          placeholder="Transmit message..."
        />
      </div>

      <div className="sectorum-form-actions">
        <Button variant="secondary" onClick={onClose} disabled={isSending}>
          Cancel
        </Button>
        <Button variant="primary" onClick={() => void handleSend()} disabled={isSending}>
          {isSending ? 'Transmitting...' : 'Send'}
        </Button>
      </div>
    </div>
  );
};
