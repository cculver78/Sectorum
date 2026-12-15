import React, { useState, useEffect, useRef, useCallback } from 'react';
import { SectorumModal } from '../../ui/SectorumModal';
import { SectorumButton } from '../../ui/SectorumButton';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { usePlayerStore } from '../../../state/stores';
import { sectorumApi } from '../../../api/client';
import type { Player } from '../../../models';

export const InviteMemberModal: React.FC<{ onClose: () => void }> = ({ onClose }) => {
  const [playerName, setPlayerName] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [allPlayers, setAllPlayers] = useState<Player[]>([]);
  const [suggestions, setSuggestions] = useState<string[]>([]);
  const [showSuggestions, setShowSuggestions] = useState(false);
  const { sendInvite, members } = useCorporationStore();
  const { player } = usePlayerStore();

  const wrapperRef = useRef<HTMLDivElement>(null);

  // Load the player list once
  useEffect(() => {
    if (!player) return;
    void sectorumApi.getPlayerList(player.galaxyID).then((players) => {
      // Exclude current corp members
      const memberIds = new Set(members.map((m) => m.playerID));
      setAllPlayers(players.filter((p) => !memberIds.has(p.playerID)));
    });
  }, [player, members]);

  // Filter suggestions as user types
  useEffect(() => {
    const query = playerName.trim().toLowerCase();
    if (query.length < 2) {
      setSuggestions([]);
      return;
    }
    const matches = allPlayers
      .filter((p) => p.playerName.toLowerCase().includes(query))
      .map((p) => p.playerName)
      .slice(0, 8);
    setSuggestions(matches);
  }, [playerName, allPlayers]);

  // Close suggestions on outside click
  useEffect(() => {
    const handleClick = (e: MouseEvent) => {
      if (wrapperRef.current && !wrapperRef.current.contains(e.target as Node)) {
        setShowSuggestions(false);
      }
    };
    document.addEventListener('mousedown', handleClick);
    return () => document.removeEventListener('mousedown', handleClick);
  }, []);

  const handleSubmit = useCallback(async (e: React.FormEvent) => {
    e.preventDefault();
    if (!playerName.trim() || submitting) return;

    setSubmitting(true);
    const success = await sendInvite(playerName.trim());
    setSubmitting(false);
    if (success) onClose();
  }, [playerName, submitting, sendInvite, onClose]);

  const selectSuggestion = (name: string) => {
    setPlayerName(name);
    setShowSuggestions(false);
  };

  return (
    <SectorumModal isOpen={true} onClose={onClose} title="Invite to Corporation">
      <form onSubmit={(e) => void handleSubmit(e)} className="sectorum-form-layout" style={{ minWidth: '320px' }}>
        <p className="sectorum-text-muted" style={{ marginBottom: '1rem' }}>
          Enter the name of the commander you wish to invite. They will receive a pending invitation.
        </p>
        <div className="sectorum-form-group">
          <label htmlFor="playerName" className="sectorum-label">Commander Name</label>
          <div className="sectorum-autocomplete-wrapper" ref={wrapperRef}>
            <input
              id="playerName"
              type="text"
              className="sectorum-input"
              value={playerName}
              onChange={(e) => { setPlayerName(e.target.value); setShowSuggestions(true); }}
              onFocus={() => setShowSuggestions(true)}
              disabled={submitting}
              autoComplete="off"
              autoFocus
              required
            />
            {showSuggestions && suggestions.length > 0 && (
              <ul className="sectorum-autocomplete-list">
                {suggestions.map((name) => (
                  <li
                    key={name}
                    className="sectorum-autocomplete-item"
                    onMouseDown={() => selectSuggestion(name)}
                  >
                    {name}
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
        <div className="sectorum-form-actions" style={{ marginTop: '1.5rem', display: 'flex', justifyContent: 'flex-end', gap: '0.5rem' }}>
          <SectorumButton variant="ghost" onClick={onClose} disabled={submitting}>
            CANCEL
          </SectorumButton>
          <SectorumButton type="submit" variant="primary" disabled={submitting || !playerName.trim()}>
            {submitting ? 'SENDING...' : 'SEND INVITE'}
          </SectorumButton>
        </div>
      </form>
    </SectorumModal>
  );
};
