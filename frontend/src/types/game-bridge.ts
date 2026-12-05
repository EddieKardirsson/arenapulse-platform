export interface MetaUpgradeLevels {
  maxHpLevel: number;
  moveSpeedLevel: number;
  damageLevel: number;
  pickupRadiusLevel: number;
  xpGainLevel: number;
}

export interface InitPayload {
  runSessionId: string;
  playerId: string;
  displayName: string;
  equippedWeaponId: string;
  equippedCharacterId: string;
  unlockedItemIds: string[];
  metaUpgrades: MetaUpgradeLevels;
  targetDurationSeconds: number;
}

export interface RunResultPayload {
  runSessionId: string;
  survived: boolean;
  durationSeconds: number;
  enemiesDefeated: number;
  goldEarned: number;
  xpEarned: number;
  score: number;
  finalLevel: number;
  weaponUsedId: string;
  completedAtUtc: string;
}