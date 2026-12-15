export interface Quest {
  questID: number;
  galaxyID: number;
  playerID: number;
  questKey: string;
  questName: string;
  questImage: string;
  questType: number;
  createDate: string;
  active: boolean;
  accepted: boolean;
  completed: boolean;
  xp: number;
  alignment: number;
  description: string;
  inProgressDescription: string;
  completedDescription: string;
  reward: string;
  difficultyLevel: number;
  startLocation: string;
  endLocation: string;
  requiredLevel: number;
  questData: string;
}
