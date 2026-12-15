import React, { useState } from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { useGalaxyStore } from '../../state/stores';
import { useMapStore } from '../../state/mapStore';

export interface StarmapEnterSectorModalProps {
  isOpen: boolean;
  onClose: () => void;
  onCenter: (sectorNumber: number) => void;
  onPlotRouteClick: () => void;
}

export function StarmapEnterSectorModal({ isOpen, onClose, onCenter, onPlotRouteClick }: StarmapEnterSectorModalProps) {
  const { galaxies, activeGalaxyId } = useGalaxyStore();
  const { plotRoute } = useMapStore();
  const [input, setInput] = useState('');
  const [error, setError] = useState('');

  const galaxy = galaxies.find(g => g.galaxyID === activeGalaxyId);
  const maxSectors = galaxy?.numberOfSectors || 100000;

  const handlePlotRoute = async () => {
    const sectorNum = parseInt(input, 10);
    if (isNaN(sectorNum) || sectorNum < 1 || sectorNum > maxSectors) {
      setError(`Sector must be between 1 and ${maxSectors}.`);
      return;
    }
    await plotRoute(sectorNum);
    onClose();
    setInput('');
    setError('');
    onPlotRouteClick();
  };

  const handleCenter = () => {
    const sectorNum = parseInt(input, 10);
    if (isNaN(sectorNum) || sectorNum < 1 || sectorNum > maxSectors) {
      setError(`Sector must be between 1 and ${maxSectors}.`);
      return;
    }
    onCenter(sectorNum);
    onClose();
    setInput('');
    setError('');
  };

  const handleNumpadClick = (num: string) => {
    if (num === 'C') {
      setInput('');
    } else if (num === 'DEL') {
      setInput(prev => prev.slice(0, -1));
    } else {
      // Don't let it exceed maxSectors string length too much just for safety
      if (input.length < String(maxSectors).length + 1) {
        setInput(prev => prev + num);
      }
    }
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    void handlePlotRoute();
  };

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="ENTER SECTOR" maxWidth="400px">
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: '1rem', padding: '1rem' }}>
        {error && <div className="text-danger">{error}</div>}
        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
          <label style={{ color: '#a3c2cf', fontSize: '0.875rem', textTransform: 'uppercase' }}>Sector Number:</label>
          <input
            type="number"
            className="sectorum-input"
            value={input}
            onChange={e => setInput(e.target.value)}
            min={1}
            max={maxSectors}
            autoFocus
          />
        </div>
        
        {/* Numpad */}
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: '0.5rem', margin: '0.5rem 0' }}>
          {['1', '2', '3', '4', '5', '6', '7', '8', '9', 'C', '0', 'DEL'].map(num => (
            <SectorumButton
              key={num}
              type="button"
              variant="secondary"
              style={{ fontSize: '1.25rem', padding: '0.75rem' }}
              onClick={() => handleNumpadClick(num)}
            >
              {num}
            </SectorumButton>
          ))}
        </div>

        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '0.5rem', marginTop: '1rem' }}>
          <SectorumButton type="submit" variant="primary" size="sm">
            PLOT ROUTE
          </SectorumButton>
          <SectorumButton type="button" variant="secondary" size="sm" onClick={handleCenter}>
            CENTER MAP
          </SectorumButton>
          <SectorumButton type="button" variant="ghost" size="sm" onClick={onClose}>
            CANCEL
          </SectorumButton>
        </div>
      </form>
    </SectorumModal>
  );
}
