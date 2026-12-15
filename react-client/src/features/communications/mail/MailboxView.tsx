import React, { useEffect, useState } from 'react';
import { useCommunicationsStore } from '../../../state/useCommunicationsStore';
import { usePlayerStore } from '../../../state/stores';
import { Email } from '../../../models';
import { MailComposer } from './MailComposer';
import { SectorumModal } from '../../../components/ui/SectorumModal';
import { SectorumButton as Button } from '../../../components/ui/SectorumButton';
import { SectorumTabs, type TabItem } from '../../../components/ui/SectorumTabs';

const mailTabs: TabItem<'inbox' | 'sent'>[] = [
  { id: 'inbox', label: 'INBOX' },
  { id: 'sent', label: 'SENT' },
];

export const MailboxView: React.FC = () => {
  const [selectedEmailId, setSelectedEmailId] = useState<number | null>(null);
  const [composing, setComposing] = useState(false);
  const [replyTo, setReplyTo] = useState<Email | null>(null);
  const [activeMailTab, setActiveMailTab] = useState<'inbox' | 'sent'>('inbox');

  const emails = useCommunicationsStore(state => state.emails);
  const isMailboxStale = useCommunicationsStore(state => state.isMailboxStale);
  const isLoadingMailbox = useCommunicationsStore(state => state.isLoadingMailbox);
  const loadMailbox = useCommunicationsStore(state => state.loadMailbox);
  const markEmailRead = useCommunicationsStore(state => state.markEmailRead);
  const deleteEmail = useCommunicationsStore(state => state.deleteEmail);
  const composeContext = useCommunicationsStore(state => state.composeContext);
  const closeComposer = useCommunicationsStore(state => state.closeComposer);
  const player = usePlayerStore(state => state.player);

  useEffect(() => {
    if (isMailboxStale && !isLoadingMailbox) {
      void loadMailbox();
    }
  }, [isMailboxStale, isLoadingMailbox, loadMailbox]);

  useEffect(() => {
    if (composeContext) {
      setReplyTo(null);
      setComposing(true);
    }
  }, [composeContext]);

  const filteredEmails = emails.filter((email) => {
    if (activeMailTab === 'sent') {
      return email.folder === 'sent' || (email.folder !== 'inbox' && email.fromPlayerID === player?.playerID);
    }
    // inbox: emails where the player is the recipient
    return email.folder === 'inbox' || (email.folder !== 'sent' && email.toPlayerID === player?.playerID);
  });

  const selectedEmail = emails.find(e => e.emailID === selectedEmailId);

  const handleSelectEmail = (email: Email) => {
    setSelectedEmailId(email.emailID);
    if (!email.opened) {
      void markEmailRead(email.emailID);
    }
  };

  const handleDelete = async (emailId: number) => {
    await deleteEmail(emailId);
    if (selectedEmailId === emailId) {
      setSelectedEmailId(null);
    }
  };

  const handleReply = (email: Email) => {
    setReplyTo(email);
    setComposing(true);
  };

  const handleTabChange = (tab: 'inbox' | 'sent') => {
    setActiveMailTab(tab);
    setSelectedEmailId(null);
  };

  return (
    <div className="sectorum-mailbox">
      <div className="sectorum-mailbox-toolbar">
        <SectorumTabs tabs={mailTabs} activeTab={activeMailTab} onChange={handleTabChange} variant="pills" />
        <Button onClick={() => { setReplyTo(null); setComposing(true); }} variant="primary">
          Compose
        </Button>
      </div>

      <div className="sectorum-mailbox-layout">
        {/* Email List */}
        <div className="sectorum-mailbox-list-pane">
          {isLoadingMailbox && filteredEmails.length === 0 ? (
            <div className="sectorum-mailbox-empty">Decoding Subspace Frequencies...</div>
          ) : filteredEmails.length === 0 ? (
            <div className="sectorum-mailbox-empty">{activeMailTab === 'inbox' ? 'No messages in inbox.' : 'No sent messages.'}</div>
          ) : (
            <div className="sectorum-mailbox-list">
                {[...filteredEmails].sort((a, b) => new Date(b.sendDate).getTime() - new Date(a.sendDate).getTime()).map(email => (
                  <button
                    key={email.emailID}
                    onClick={() => handleSelectEmail(email)}
                    className={`sectorum-mailbox-item ${selectedEmailId === email.emailID ? 'active' : ''}`}
                    style={{ opacity: email.opened ? 0.7 : 1 }}
                  >
                    <div className="sectorum-mailbox-item-meta">
                      <strong className={!email.opened ? 'unread' : ''}>
                        {activeMailTab === 'sent' ? (email.toPlayerName || 'Unknown') : (email.fromPlayerName || 'Unknown')}
                      </strong>
                      <small>
                        {new Date(email.sendDate).toLocaleDateString()}
                      </small>
                    </div>
                    <div className="sectorum-mailbox-subject">{email.subject}</div>
                  </button>
                ))}
            </div>
          )}
        </div>

        {/* Message View */}
        <div className="sectorum-mailbox-message-pane">
          {selectedEmail ? (
            <div className="sectorum-mail-message">
              <div className="sectorum-mail-message-header">
                <div>
                  <h5>{selectedEmail.subject}</h5>
                  <div className="sectorum-mail-message-meta">
                    From: <span>{selectedEmail.fromPlayerName}</span>
                    <span>&bull;</span>
                    To: <span>{selectedEmail.toPlayerName}</span>
                    <span>&bull;</span>
                    {new Date(selectedEmail.sendDate).toLocaleString()}
                  </div>
                </div>
                <div className="sectorum-mail-message-actions">
                  <Button variant="secondary" size="sm" onClick={() => handleReply(selectedEmail)}>
                    Reply
                  </Button>
                  <Button variant="danger" size="sm" onClick={() => void handleDelete(selectedEmail.emailID)}>
                    Delete
                  </Button>
                </div>
              </div>
              <div className="sectorum-mail-message-body">
                <div style={{ whiteSpace: 'pre-wrap' }}>
                  {selectedEmail.text}
                </div>
              </div>
            </div>
          ) : (
            <div className="sectorum-mailbox-empty">
              Select a message to read
            </div>
          )}
        </div>
      </div>

      {composing && (
        <SectorumModal isOpen={true} title={replyTo ? "Reply to Subspace Mail" : "Compose Subspace Mail"} onClose={() => { setComposing(false); closeComposer(); }}>
          <MailComposer 
            replyTo={replyTo} 
            initialToPlayerName={composeContext?.toPlayerName}
            onClose={() => { setComposing(false); closeComposer(); }}
          />
        </SectorumModal>
      )}
    </div>
  );
};
