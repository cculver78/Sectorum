import React, { useEffect, useState } from 'react';
import { useCommunicationsStore } from '../../../state/useCommunicationsStore';
import { usePlayerStore, useSectorStore } from '../../../state/stores';
import { useNoticeStore } from '../../../state/noticeStore';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { SectorumEmptyState } from '../../../components/ui/SectorumEmptyState';
import { StardockMercenaryPanel } from './StardockMercenaryPanel';

export const TavernWallView: React.FC = () => {
  const player = usePlayerStore((state) => state.player);
  const sector = useSectorStore((state) => state.sector);
  const activeShip = player ? player.ships[String(player.currentShipID)] ?? null : null;
  const isDocked = Boolean(activeShip && activeShip.currentPortID > 0);
  const currentPort = sector?.port;

  const tavernPosts = useCommunicationsStore((state) => state.tavernPosts);
  const isLoading = useCommunicationsStore((state) => state.isLoadingTavern);
  const loadTavernPosts = useCommunicationsStore((state) => state.loadTavernPosts);
  const postTavernMessage = useCommunicationsStore((state) => state.postTavernMessage);
  const deleteTavernMessage = useCommunicationsStore((state) => state.deleteTavernMessage);
  const { addNotice } = useNoticeStore();

  const [messageInput, setMessageInput] = useState('');
  const [isPosting, setIsPosting] = useState(false);
  const [deletingId, setDeletingId] = useState<number | null>(null);

  useEffect(() => {
    if (isDocked && currentPort?.portID) {
      void loadTavernPosts(currentPort.portID);
    }
  }, [isDocked, currentPort?.portID, loadTavernPosts]);

  if (!isDocked || !currentPort || !activeShip) {
    return (
      <SectorumEmptyState
        title="TAVERN WALL ACCESS RESTRICTED"
        description="Reading and writing on the Tavern Wall requires docking at an orbital starport, Stardock, or station lounge."
      />
    );
  }

  const handlePost = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!messageInput.trim() || isPosting || !currentPort.portID) return;

    setIsPosting(true);
    try {
      const ok = await postTavernMessage(currentPort.portID, messageInput.trim());
      if (ok) {
        setMessageInput('');
        addNotice({
          type: 'success',
          title: 'MESSAGE POSTED',
          message: 'Your message has been inscribed on the Tavern Wall.',
        });
      } else {
        addNotice({ type: 'danger', title: 'POST FAILED', message: 'Unable to post message to Tavern Wall.' });
      }
    } finally {
      setIsPosting(false);
    }
  };

  const handleDelete = async (msgId: number) => {
    if (deletingId) return;
    setDeletingId(msgId);
    try {
      const ok = await deleteTavernMessage(msgId);
      if (ok) {
        addNotice({
          type: 'info',
          title: 'MESSAGE REMOVED',
          message: 'Your post was scrubbed from the wall.',
        });
      } else {
        addNotice({ type: 'danger', title: 'DELETE FAILED', message: 'Unable to remove message.' });
      }
    } finally {
      setDeletingId(null);
    }
  };

  return (
    <div className="sectorum-tavern-console" style={{ display: 'flex', flexDirection: 'column', height: '100%', minHeight: '450px' }}>
      {/* Tavern Header */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '1rem', borderBottom: '1px solid rgba(255,255,255,0.1)', paddingBottom: '0.75rem' }}>
        <div>
          <h4 className="sectorum-entity-title font-display" style={{ margin: 0 }}>
            {currentPort.portName.toUpperCase()} — THE REBEL ANDROID LOUNGE
          </h4>
          <span className="font-mono text-muted" style={{ fontSize: '0.75rem' }}>
            Inscribed scrawls, mercenary bounties, and pilot rumors.
          </span>
        </div>
        <SectorumButton
          variant="quiet"
          size="sm"
          disabled={isLoading}
          loading={isLoading}
          onClick={() => void loadTavernPosts(currentPort.portID)}
        >
          Refresh Wall
        </SectorumButton>
      </div>

      <StardockMercenaryPanel port={currentPort} ship={activeShip} />

      {/* Tavern Posts Feed */}
      <div
        style={{
          flex: 1,
          overflowY: 'auto',
          background: '#060a12',
          border: '1px solid rgba(255,255,255,0.08)',
          padding: '1rem',
          display: 'flex',
          flexDirection: 'column',
          gap: '0.75rem',
          maxHeight: '340px',
          minHeight: '220px',
          marginBottom: '1rem',
        }}
      >
        {tavernPosts.length === 0 ? (
          <div className="font-mono text-dim" style={{ textAlign: 'center', margin: 'auto', padding: '2rem 0' }}>
            The tavern wall is strangely quiet. No scrawls found for this port.
          </div>
        ) : (
          tavernPosts.map((post) => {
            const isOwn = post.authorPlayerID === player?.playerID || post.authorPlayerName.toLowerCase() === player?.playerName.toLowerCase();
            return (
              <div
                key={post.tavernWallMessageID}
                style={{
                  background: '#090d16',
                  border: '1px solid rgba(255, 255, 255, 0.08)',
                  padding: '0.75rem 1rem',
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'flex-start',
                }}
              >
                <div style={{ flex: 1 }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', marginBottom: '0.25rem' }}>
                    <strong className="font-mono text-bright" style={{ fontSize: '0.85rem' }}>
                      {post.authorPlayerName}
                    </strong>
                    {isOwn && (
                      <span className="font-mono text-muted" style={{ fontSize: '0.7rem' }}>
                        (You)
                      </span>
                    )}
                    {post.postDate && (
                      <span className="font-mono text-dim" style={{ fontSize: '0.7rem', marginLeft: 'auto' }}>
                        {post.postDate}
                      </span>
                    )}
                  </div>
                  <p className="font-mono text-primary" style={{ margin: 0, fontStyle: 'italic', wordBreak: 'break-word' }}>
                    "{post.message}"
                  </p>
                </div>

                {isOwn && (
                  <SectorumButton
                    variant="quiet"
                    size="sm"
                    disabled={deletingId === post.tavernWallMessageID}
                    loading={deletingId === post.tavernWallMessageID}
                    onClick={() => void handleDelete(post.tavernWallMessageID)}
                    style={{ marginLeft: '0.75rem' }}
                  >
                    Erase
                  </SectorumButton>
                )}
              </div>
            );
          })
        )}
      </div>

      {/* Post Composer */}
      <form onSubmit={(e) => void handlePost(e)} style={{ background: '#0b0f19', padding: '0.75rem', border: '1px solid rgba(255,255,255,0.08)' }}>
        <label htmlFor="tavern-msg-input" className="font-mono text-muted" style={{ display: 'block', fontSize: '0.75rem', marginBottom: '0.25rem' }}>
          WRITE ON THE TAVERN WALL:
        </label>
        <div style={{ display: 'flex', gap: '0.5rem' }}>
          <input
            id="tavern-msg-input"
            type="text"
            className="sectorum-input font-mono"
            placeholder="Scrawl a message or rumor on the wall..."
            maxLength={300}
            value={messageInput}
            onChange={(e) => setMessageInput(e.target.value)}
            style={{ flex: 1 }}
          />
          <SectorumButton
            type="submit"
            variant="primary"
            size="md"
            disabled={isPosting || !messageInput.trim()}
            loading={isPosting}
          >
            Post Scrawl
          </SectorumButton>
        </div>
      </form>
    </div>
  );
};
