export interface InitPayload {
  runSessionId: string;
  playerId: string;
  displayName: string;
  equippedWeaponCode: string;
  equippedPerkCodes: string[];
  unlockedItemCodes: string[];
  targetDurationSeconds: number;
}

export interface RunResultPayload {
  runSessionId: string;
  survived: boolean;
  durationSeconds: number;
  enemiesDefeated: number;
  coinsEarned: number;
  score: number;
  finalLevel: number;
  weaponUsedCode: string;
  completedAtUtc: string;
}