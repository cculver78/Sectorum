import React, { useEffect, useState } from 'react';
import { useSessionStore, useGalaxyStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumPanel } from '../../components/ui/SectorumPanel';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumBadge } from '../../components/ui/SectorumBadge';
import { SectorumLoadingState } from '../../components/ui/SectorumLoadingState';
import type { ResearchDashboardDto } from '../../api/researchApi';
import './ResearchConsole.css';

export const ResearchConsole: React.FC = () => {
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const activeGalaxyId = useGalaxyStore(state => state.activeGalaxyId);
  const [data, setData] = useState<ResearchDashboardDto | null>(null);
  const [startingProjectId, setStartingProjectId] = useState<number | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    setData(null);
    setError('');
    setStartingProjectId(null);
    if (!sessionGuid || !activeGalaxyId) return;

    let cancelled = false;
    sectorumApi.research.getDashboard(activeGalaxyId, sessionGuid)
      .then((dashboard) => { if (!cancelled) setData(dashboard); })
      .catch((loadError: unknown) => {
        if (!cancelled) setError(loadError instanceof Error ? loadError.message : 'Failed to load research projects.');
      });
    return () => { cancelled = true; };
  }, [sessionGuid, activeGalaxyId]);

  const handleStartProject = async (projectId: number) => {
    const galaxyId = activeGalaxyId;
    const requestSessionGuid = sessionGuid;
    if (!galaxyId || !requestSessionGuid) return;
    setStartingProjectId(projectId);
    setError('');
    try {
      await sectorumApi.research.startProject(galaxyId, projectId, requestSessionGuid);
      const dashboard = await sectorumApi.research.getDashboard(galaxyId, requestSessionGuid);
      if (useGalaxyStore.getState().activeGalaxyId === galaxyId
        && useSessionStore.getState().sessionGuid === requestSessionGuid) {
        setData(dashboard);
      }
    } catch (startError) {
      if (useGalaxyStore.getState().activeGalaxyId === galaxyId
        && useSessionStore.getState().sessionGuid === requestSessionGuid) {
        setError(startError instanceof Error ? startError.message : 'Research project could not be started.');
      }
    } finally {
      if (useGalaxyStore.getState().activeGalaxyId === galaxyId
        && useSessionStore.getState().sessionGuid === requestSessionGuid) {
        setStartingProjectId(null);
      }
    }
  };

  if (!data && error) {
    return <div className="research-console" role="alert" style={{ padding: 24 }}>{error}</div>;
  }

  if (!data) {
    return (
      <div className="research-console" style={{ padding: 24, height: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
        <SectorumLoadingState 
          message="ACCESSING RESEARCH DATABANKS" 
          hint="Retrieving galactic progression protocols..." 
        />
      </div>
    );
  }

  return (
    <div className="research-console" style={{ padding: 24 }}>
      <SectorumPanel title="GALACTIC RESEARCH & PROGRESSION" corners>
        {error && <p role="alert" className="text-muted">{error}</p>}
        {data.projects.length === 0 ? (
          <div style={{ padding: 40, textAlign: 'center' }}>
            <p className="text-muted" style={{ fontFamily: 'var(--sectorum-font-mono)' }}>
              // NO RESEARCH PROJECTS AVAILABLE AT THIS TIME
            </p>
          </div>
        ) : (
          <div className="research-projects-grid">
            {data.projects.map((project) => {
              const isCompleted = project.State === 'Completed';
              const isEligible = project.State === 'Eligible';
              const requirements = data.requirements.filter((requirement) => requirement.ProjectID === project.ProjectID);
              
              return (
                <div 
                  key={project.ProjectID} 
                  className={`research-project-card status-${project.State.toLowerCase()}`}
                >
                  <span className="research-project-category">{project.Category || 'GENERAL'}</span>
                  
                  <div className="research-project-header">
                  <h4 className="research-project-title">{project.Title}</h4>
                  </div>
                  
                  <p className="research-project-desc">{project.Description}</p>

                  {requirements.length > 0 && (
                    <ul className="research-project-progress">
                      {requirements.map((requirement) => (
                        <li key={requirement.RequirementID}>
                          <span>{requirement.RequirementType.replace(/([a-z])([A-Z])/g, '$1 $2')}</span>
                          <strong>{requirement.CurrentAmount} / {requirement.TargetAmount}</strong>
                        </li>
                      ))}
                    </ul>
                  )}
                  
                  <div className="research-project-footer">
                    <SectorumBadge 
                      variant={isCompleted ? 'success' : isEligible ? 'info' : 'muted'}
                      size="sm"
                      dot={isEligible || isCompleted}
                    >
                      {project.State.toUpperCase()}
                    </SectorumBadge>
                    
                    {isEligible && (
                      <SectorumButton
                        size="sm"
                        variant="primary"
                        loading={startingProjectId === project.ProjectID}
                        disabled={startingProjectId !== null}
                        onClick={() => void handleStartProject(project.ProjectID)}
                      >
                        BEGIN RESEARCH
                      </SectorumButton>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </SectorumPanel>
    </div>
  );
};
