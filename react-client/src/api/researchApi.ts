import { SectorumApi } from './client';
import { isSuccessResponse } from './protocolCodes';
import type { ResearchProject, CommanderResearchProgress } from '../models';

export interface ResearchProjectDashboardItem extends ResearchProject {
  State: string;
}

export interface ResearchRequirementDashboardItem {
  ProgressReqID: number;
  GalaxyID: number;
  PlayerID: number;
  RequirementID: number;
  ProjectID: number;
  RequirementType: string;
  TargetAmount: number;
  CurrentAmount: number;
  IsSatisfied: boolean;
  LastUpdatedAtUtc: string;
}

export interface ResearchDashboardDto {
  projects: ResearchProjectDashboardItem[];
  progress: CommanderResearchProgress[];
  requirements: ResearchRequirementDashboardItem[];
}

export class ResearchApi {
  constructor(private readonly api: SectorumApi) {}

  async getDashboard(galaxyId: number, sessionGuid = ''): Promise<ResearchDashboardDto> {
    const raw = await this.api.command('getresearchdashboard', [galaxyId], sessionGuid);
    return JSON.parse(raw);
  }

  async startProject(galaxyId: number, projectId: number, sessionGuid = ''): Promise<void> {
    const raw = await this.api.command('startresearchproject', [galaxyId, projectId], sessionGuid);
    if (!isSuccessResponse(raw)) throw new Error('Research project could not be started.');
  }
}
