import React from 'react';
import { useCommunicationsStore } from '../../../state/useCommunicationsStore';
import { SectorumModal } from '../../../components/ui/SectorumModal';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { getContactImagePath } from './hailPresentation';

export const IncomingHailModal: React.FC<{ onRespond?: () => void }> = ({ onRespond }) => {
  const incomingHailModal = useCommunicationsStore(state => state.incomingHailModal);
  const setIncomingHailModal = useCommunicationsStore(state => state.setIncomingHailModal);
  const openHailContact = useCommunicationsStore(state => state.openHailContact);
  const hailContacts = useCommunicationsStore(state => state.hailContacts);

  if (!incomingHailModal) return null;

  const contact = hailContacts[incomingHailModal.contactKey];
  const imagePath = getContactImagePath(contact);

  const handleRespond = () => {
    if (contact) {
      openHailContact(contact, incomingHailModal.contactKey);
      if (onRespond) onRespond();
    }
    setIncomingHailModal(null);
  };

  return (
    <SectorumModal
      isOpen={!!incomingHailModal}
      onClose={() => setIncomingHailModal(null)}
      title={`HAIL FROM ${incomingHailModal.sourceName}`}
      disableBackdropClose={true}
    >
      <div style={{ display: 'flex', gap: '1rem', marginBottom: '1.5rem' }}>
        {imagePath && (
          <img 
            src={imagePath} 
            alt={incomingHailModal.sourceName} 
            style={{ width: '80px', height: '80px', borderRadius: '4px', objectFit: 'cover' }} 
          />
        )}
        <div className="sectorum-hail-message incoming" style={{ whiteSpace: 'pre-wrap', flexGrow: 1 }}>
          {incomingHailModal.text}
        </div>
      </div>
      <div style={{ display: 'flex', gap: '1rem', justifyContent: 'flex-end' }}>
        <SectorumButton variant="ghost" onClick={() => setIncomingHailModal(null)}>CLOSE</SectorumButton>
        <SectorumButton variant="primary" onClick={handleRespond}>RESPOND</SectorumButton>
      </div>
    </SectorumModal>
  );
};
