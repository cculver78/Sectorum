import React, { useEffect, useState, useRef } from 'react';
import { useCommunicationsStore } from '../../../state/useCommunicationsStore';
import type { RadioMessage } from '../../../models';
import { usePlayerStore } from '../../../state/stores';
import { useNoticeStore } from '../../../state/noticeStore';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { SectorumBadge } from '../../../components/ui/SectorumBadge';
import { resolvePlayerName } from '../../../utils/playerResolver';

export const RadioView: React.FC = () => {
  const player = usePlayerStore((state) => state.player);
  const globalMessages = useCommunicationsStore((state) => state.globalRadioMessages);
  const privateMessages = useCommunicationsStore((state) => state.privateRadioMessages);
  const radioMode = useCommunicationsStore((state) => state.radioMode);
  const selectedRecipient = useCommunicationsStore((state) => state.selectedPrivateRecipient);
  const setRadioMode = useCommunicationsStore((state) => state.setRadioMode);
  const setSelectedRecipient = useCommunicationsStore((state) => state.setSelectedPrivateRecipient);
  const loadRadioMessages = useCommunicationsStore((state) => state.loadRadioMessages);
  const sendRadioMessage = useCommunicationsStore((state) => state.sendRadioMessage);
  const isLoading = useCommunicationsStore((state) => state.isLoadingRadio);

  const [inputText, setInputText] = useState('');
  const [recipientInput, setRecipientInput] = useState('');
  const [showRecipientChooser, setShowRecipientChooser] = useState(false);
  const [isSending, setIsSending] = useState(false);
  const messagesEndRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    void loadRadioMessages();
  }, [loadRadioMessages, radioMode]);

  useEffect(() => {
    if (messagesEndRef.current && typeof messagesEndRef.current.scrollIntoView === 'function') {
      messagesEndRef.current.scrollIntoView({ behavior: 'smooth' });
    }
  }, [globalMessages, privateMessages, radioMode]);


  const handleSend = async (e?: React.FormEvent) => {
    if (e) e.preventDefault();
    if (!inputText.trim() || isSending) return;

    setIsSending(true);
    try {
      const ok = await sendRadioMessage(inputText);
      if (ok) {
        setInputText('');
      }
    } finally {
      setIsSending(false);
    }
  };

  const handleSelectSenderForPM = (senderId: number, senderName: string) => {
    if (senderId === player?.playerID) return;
    setSelectedRecipient({ playerId: senderId, playerName: senderName });
    setRadioMode('private');
  };

  const handleSetManualRecipient = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!recipientInput.trim()) return;
    
    // Resolve partial name if possible
    let finalName = recipientInput.trim();
    if (player?.galaxyID) {
      try {
        finalName = await resolvePlayerName(player.galaxyID, finalName);
      } catch (err: any) {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'AMBIGUOUS NAME',
          message: err.message,
        });
        return;
      }
    }
    
    // Set manual recipient name (with 0 ID until resolved by server, or target player ID)
    setSelectedRecipient({ playerId: 1, playerName: finalName });
    setShowRecipientChooser(false);
    setRecipientInput('');
  };

  let activeMessages: RadioMessage[] = [];
  if (radioMode === 'global') {
    activeMessages = globalMessages;
  } else if (selectedRecipient && player) {
    activeMessages = privateMessages.filter(
      (m) =>
        (m.toPlayerID === selectedRecipient.playerId && m.fromPlayerID === player.playerID) ||
        (m.fromPlayerID === selectedRecipient.playerId && m.toPlayerID === player.playerID) ||
        (m.toPlayerName.toLowerCase() === selectedRecipient.playerName.toLowerCase() && m.fromPlayerID === player.playerID) ||
        (m.fromPlayerName.toLowerCase() === selectedRecipient.playerName.toLowerCase() && m.toPlayerID === player.playerID),
    );
  }

  let emptyStateMessage = 'Select a captain to open a direct subspace channel.';
  if (radioMode === 'global') {
    emptyStateMessage = 'No subspace signals detected on global frequency.';
  } else if (selectedRecipient) {
    emptyStateMessage = `No messages recorded on direct frequency with ${selectedRecipient.playerName}.`;
  }

  let placeholderText = 'Select recipient first...';
  if (radioMode === 'global') {
    placeholderText = 'Transmit to all captains in galaxy...';
  } else if (selectedRecipient) {
    placeholderText = `Direct subspace transmit to ${selectedRecipient.playerName}...`;
  }

  return (
    <div className="sectorum-radio-console" style={{ display: 'flex', flexDirection: 'column', height: '100%', minHeight: '450px' }}>
      {/* Radio Channel Header */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '1rem', borderBottom: '1px solid rgba(255,255,255,0.1)', paddingBottom: '0.75rem' }}>
        <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center' }}>
          <span className="font-mono text-muted" style={{ fontSize: '0.8rem' }}>SUBSPACE FREQUENCY:</span>
          <button
            type="button"
            className={`sectorum-tab-btn ${radioMode === 'global' ? 'active' : ''}`}
            style={{ padding: '0.25rem 0.75rem', fontSize: '0.8rem' }}
            onClick={() => setRadioMode('global')}
          >
            GLOBAL (GALAXY)
          </button>
          <button
            type="button"
            className={`sectorum-tab-btn ${radioMode === 'private' ? 'active' : ''}`}
            style={{ padding: '0.25rem 0.75rem', fontSize: '0.8rem' }}
            onClick={() => setRadioMode('private')}
          >
            DIRECT SUBSPACE
          </button>
        </div>

        <SectorumButton
          variant="quiet"
          size="sm"
          disabled={isLoading}
          loading={isLoading}
          onClick={() => void loadRadioMessages()}
        >
          Scan Signal
        </SectorumButton>
      </div>

      {/* Private Recipient Selector Banner */}
      {radioMode === 'private' && (
        <div style={{ background: '#0a101d', border: '1px solid #1a273e', padding: '0.5rem 1rem', marginBottom: '0.75rem', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
            <span className="font-mono text-muted" style={{ fontSize: '0.75rem' }}>TARGET RECIPIENT:</span>
            <SectorumBadge variant={selectedRecipient ? 'info' : 'warning'} size="sm">
              {selectedRecipient ? selectedRecipient.playerName : 'NO PILOT SELECTED'}
            </SectorumBadge>
          </div>
          <SectorumButton
            variant="quiet"
            size="sm"
            onClick={() => setShowRecipientChooser(!showRecipientChooser)}
          >
            {selectedRecipient ? 'Change Pilot' : 'Choose Pilot'}
          </SectorumButton>
        </div>
      )}

      {/* Recipient Chooser Dropdown/Modal */}
      {radioMode === 'private' && showRecipientChooser && (
        <form onSubmit={handleSetManualRecipient} style={{ background: '#0e1424', padding: '0.75rem', border: '1px solid rgba(255,255,255,0.15)', marginBottom: '0.75rem' }}>
          <label htmlFor="private-recipient-input" className="font-mono text-muted" style={{ display: 'block', fontSize: '0.75rem', marginBottom: '0.25rem' }}>
            ENTER CAPTAIN NAME FOR DIRECT CHANNEL:
          </label>
          <div style={{ display: 'flex', gap: '0.5rem' }}>
            <input
              id="private-recipient-input"
              type="text"
              className="sectorum-input font-mono"
              placeholder="Pilot Call-sign..."
              value={recipientInput}
              onChange={(e) => setRecipientInput(e.target.value)}
              style={{ flex: 1 }}
            />
            <SectorumButton type="submit" variant="primary" size="sm">
              Lock Channel
            </SectorumButton>
          </div>
        </form>
      )}

      {/* Message Feed Container */}
      <div
        style={{
          flex: 1,
          overflowY: 'auto',
          background: '#060a12',
          border: '1px solid rgba(255,255,255,0.08)',
          padding: '1rem',
          display: 'flex',
          flexDirection: 'column',
          gap: '0.6rem',
          maxHeight: '380px',
          minHeight: '260px',
        }}
      >
        {activeMessages.length === 0 ? (
          <div className="font-mono text-dim" style={{ textAlign: 'center', margin: 'auto', padding: '2rem 0' }}>
            {emptyStateMessage}
          </div>
        ) : (
          activeMessages.map((msg, index) => {
            const isSelf = msg.fromPlayerID === player?.playerID || msg.fromPlayerName.toLowerCase() === player?.playerName.toLowerCase();
            return (
              <div
                key={msg.msgID || index}
                style={{
                  display: 'flex',
                  flexDirection: 'column',
                  background: isSelf ? 'rgba(0, 200, 255, 0.05)' : 'rgba(255, 255, 255, 0.03)',
                  borderLeft: `3px solid ${isSelf ? '#00e5ff' : '#00e676'}`,
                  padding: '0.4rem 0.75rem',
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '0.2rem' }}>
                  <button
                    type="button"
                    style={{
                      background: 'none',
                      border: 'none',
                      padding: 0,
                      color: isSelf ? '#00e5ff' : '#00e676',
                      fontFamily: 'monospace',
                      fontWeight: 'bold',
                      fontSize: '0.8rem',
                      cursor: !isSelf && radioMode === 'global' ? 'pointer' : 'default',
                      textAlign: 'left',
                    }}
                    onClick={() => !isSelf && handleSelectSenderForPM(msg.fromPlayerID, msg.fromPlayerName)}
                    title={!isSelf && radioMode === 'global' ? 'Click to open direct private channel' : undefined}
                  >
                    {msg.fromPlayerName}
                    {radioMode === 'private' && ` → ${msg.toPlayerName}`}
                  </button>
                  <span className="font-mono text-dim" style={{ fontSize: '0.7rem' }}>
                    {msg.createDateString}
                  </span>
                </div>
                <div className="font-mono text-bright" style={{ fontSize: '0.85rem', wordBreak: 'break-word' }}>
                  {msg.text}
                </div>
              </div>
            );
          })
        )}
        <div ref={messagesEndRef} />
      </div>

      {/* Composer Input Form */}
      <form onSubmit={(e) => void handleSend(e)} style={{ marginTop: '0.75rem', display: 'flex', gap: '0.5rem' }}>
        <input
          type="text"
          className="sectorum-input font-mono"
          placeholder={placeholderText}
          value={inputText}
          disabled={radioMode === 'private' && !selectedRecipient}
          onChange={(e) => setInputText(e.target.value)}
          style={{ flex: 1 }}
        />
        <SectorumButton
          type="submit"
          variant="primary"
          size="md"
          disabled={isSending || !inputText.trim() || (radioMode === 'private' && !selectedRecipient)}
          loading={isSending}
        >
          Transmit
        </SectorumButton>
      </form>
    </div>
  );
};
