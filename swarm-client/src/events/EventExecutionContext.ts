import { EventProvenance } from './EventTypes';

let activeEventProvenance: EventProvenance | null = null;

export function setActiveEventProvenance(provenance: EventProvenance | null): void {
  activeEventProvenance = provenance;
}

export function getActiveEventProvenance(): EventProvenance | undefined {
  return activeEventProvenance ? { ...activeEventProvenance } : undefined;
}
