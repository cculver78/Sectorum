import React, { useState, useEffect, useRef } from 'react';
import { useCommunicationsStore } from '../../../state/useCommunicationsStore';
import { usePlayerStore, useSectorStore } from '../../../state/stores';
import { SectorumButton as Button } from '../../../components/ui/SectorumButton';
import {
  alienReplyScrambleIntensity,
  getContactImagePath,
  hasFullAlienTranslation,
  scrambleAlienMessage,
} from './hailPresentation';

export const HailConversation: React.FC = () => {
  const transcript = useCommunicationsStore(state => state.hailTranscript);
  const waitingForResponse = useCommunicationsStore(state => state.waitingForResponse);
  const sendHail = useCommunicationsStore(state => state.sendHail);
  const closeHailContact = useCommunicationsStore(state => state.closeHailContact);
  const contact = useCommunicationsStore(state => state.activeHailContact);
  
  const player = usePlayerStore(state => state.player);
  const sector = useSectorStore(state => state.sector);
  
  const [inputText, setInputText] = useState('');
  const [validationMessage, setValidationMessage] = useState('');
  const chatEndRef = useRef<HTMLDivElement>(null);
  const scrambledMessagesRef = useRef(new Map<string, string>());

  useEffect(() => {
    chatEndRef.current?.scrollIntoView?.({ behavior: 'smooth' });
  }, [transcript]);

  useEffect(() => {
    scrambledMessagesRef.current.clear();
  }, [contact?.shipID]);

  useEffect(() => {
    const contactPrefix = `${contact?.shipID ?? ''}:`;
    const retainedKeys = new Set(transcript.map((message) => `${contactPrefix}${message.id}`));
    for (const key of scrambledMessagesRef.current.keys()) {
      if (key.startsWith(contactPrefix) && !retainedKeys.has(key)) {
        scrambledMessagesRef.current.delete(key);
      }
    }
  }, [contact?.shipID, transcript]);

  if (!contact || !player) {
    return (
      <div className="sectorum-hail-empty">
        No active communications channel.
      </div>
    );
  }

  const ship = player.ships[String(player.currentShipID)];
  const isStale = contact && sector ? !sector.ships.some(s => s.shipID === contact.shipID) : false;
  const isWaiting = waitingForResponse[String(contact.shipID)];
  const hasFullTranslation = hasFullAlienTranslation(contact, ship);
  const imagePath = getContactImagePath(contact);

  const handleSend = async (text: string) => {
    const trimmedText = text.trim();
    if (!trimmedText || isWaiting) return;
    if (trimmedText.length > 100) {
      setValidationMessage('Transmission must be 100 characters or fewer.');
      return;
    }

    setValidationMessage('');
    const success = await sendHail(trimmedText);
    if (success) {
      setInputText('');
    }
  };

  let incomingReplyIndex = 0;
  const renderMessage = (msg: { id: string; direction: string; senderName: string; text: string; timestamp: number }) => {
    const isSystem = msg.direction === 'system';
    const isPlayer = msg.direction === 'outgoing';
    
    let displayName = isPlayer ? player.playerName : (msg.senderName || contact.name);
    if (isSystem) displayName = 'SYSTEM';

    const shouldScramble = !isPlayer && !isSystem && contact.isAlien && !hasFullTranslation;
    let displayText = msg.text;
    if (shouldScramble) {
      const cacheKey = `${contact.shipID}:${msg.id}`;
      const cached = scrambledMessagesRef.current.get(cacheKey);
      displayText = cached ?? scrambleAlienMessage(
        msg.text,
        alienReplyScrambleIntensity(incomingReplyIndex),
      );
      scrambledMessagesRef.current.set(cacheKey, displayText);
      incomingReplyIndex += 1;
    }

    const translationClass = shouldScramble
      ? ' sectorum-hail-message-scrambled'
      : '';

    return (
      <div key={msg.id} className={`sectorum-hail-message-row ${isPlayer ? 'outgoing' : 'incoming'}`}>
        <div className="sectorum-hail-sender">{displayName}</div>
        <div 
          className={`sectorum-hail-message ${isSystem ? 'system' : isPlayer ? 'outgoing' : 'incoming'}${translationClass}`}
        >
          {displayText}
        </div>
      </div>
    );
  };

  const promptOptions = [
    { label: 'GREET', text: `Greetings from ${player.playerName}. We mean you no harm.` },
    { label: 'WHO ARE YOU?', text: `Identify yourselves.` },
    { label: 'HOMEWORLD', text: `Where is your homeworld?` }
  ];

  return (
    <div className="sectorum-hail-conversation">
      {/* Header */}
      <div className="sectorum-hail-header" style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: '1rem' }}>
          {imagePath && (
            <img 
              src={imagePath} 
              alt={contact.name} 
              style={{ width: '48px', height: '48px', borderRadius: '4px', objectFit: 'cover' }} 
            />
          )}
          <div>
            <h5>{contact.name}</h5>
            <small>
              {contact.isAlien ? `Species Class: ${contact.alienClassKey || 'UNKNOWN'}` : 'Independent Vessel'}
            </small>
          </div>
        </div>
        <Button variant="secondary" size="sm" onClick={closeHailContact}>Close Channel</Button>
      </div>

      {/* Transcript */}
      <div className="sectorum-hail-transcript">
        {transcript.length === 0 && (
          <div className="sectorum-hail-empty">
            Communications channel opened. Waiting for transmission...
          </div>
        )}
        {transcript.map(renderMessage)}
        {isWaiting && (
          <div className="sectorum-hail-waiting">
            <em>Waiting for response...</em>
          </div>
        )}
        {isStale && (
          <div className="sectorum-hail-empty" style={{ color: 'red', padding: '10px' }}>
            CONTACT LOST. VESSEL NO LONGER IN SECTOR.
          </div>
        )}
        <div ref={chatEndRef} />
      </div>

      {/* Input Area */}
      <div className="sectorum-hail-input-area">
        {contact.isAlien && (
          <div className="sectorum-hail-prompts">
            {promptOptions.map(p => (
              <Button 
                key={p.label} 
                variant="secondary" 
                size="sm" 
                disabled={isWaiting || isStale}
                onClick={() => void handleSend(p.text)}
                style={{ whiteSpace: 'nowrap' }}
              >
                {p.label}
              </Button>
            ))}
          </div>
        )}
        
        <div className="sectorum-hail-compose-row">
          <input
            type="text"
            className="sectorum-form-control"
            value={inputText}
            maxLength={100}
            onChange={e => {
              setInputText(e.target.value);
              setValidationMessage('');
            }}
            onKeyDown={e => {
              if (e.key === 'Enter') void handleSend(inputText);
            }}
            placeholder="Enter transmission..."
            disabled={isWaiting || isStale}
          />
          <Button 
            variant="primary" 
            onClick={() => void handleSend(inputText)}
            disabled={isWaiting || isStale || !inputText.trim()}
          >
            Send
          </Button>
        </div>
        <div className="sectorum-hail-input-meta">
          <span>{validationMessage}</span>
          <span aria-label="Hail character count">{inputText.length}/100</span>
        </div>
      </div>
    </div>
  );
};
