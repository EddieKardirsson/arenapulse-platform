export type RunMode = "standard" | "daily";

/** Reads a `?mode=` value: `daily` in any casing, otherwise `standard`. */
export function toRunMode(value: string | string[] | null | undefined): RunMode {
  return typeof value === "string" && value.toLowerCase() === "daily" ? "daily" : "standard";
}

/** Response of `POST /api/runs/start`. */
export interface RunStartResponse {
  runSessionId: string;
  mode: RunMode;
  seed: number | null;
  dailySeedId: string | null;
}

export interface InitPayload {
  runSessionId: string;
  playerId: string;
  displayName: string;
  equippedWeaponCode: string;
  equippedPerkCodes: string[];
  unlockedItemCodes: string[];
  targetDurationSeconds: number;
  mode?: RunMode;
  /** Daily runs only. Left out otherwise: Unity's `JsonUtility` can't read a `null` number. */
  seed?: number;
  dailySeedId?: string;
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

/** Response of `POST /api/runs/complete`. */
export interface RunCompleteResponse {
  runId: string;
  coinsAwarded: number;
  newCoinBalance: number;
  isNewBestScore?: boolean;
}
