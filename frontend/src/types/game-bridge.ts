export type RunMode = "standard" | "daily";

/** Reads a `?mode=` value: `daily` in any casing, otherwise `standard`. */
export function toRunMode(value: string | string[] | null | undefined): RunMode {
  return typeof value === "string" && value.toLowerCase() === "daily" ? "daily" : "standard";
}

/** How `/play` runs. `guest` exists only in the frontend and is never sent to the API. */
export type PlayMode = RunMode | "guest";

/** Like `toRunMode`, plus `guest`. A repeated `?mode=` arrives as an array and counts as `standard`. */
export function toPlayMode(value: string | string[] | null | undefined): PlayMode {
  return typeof value === "string" && value.toLowerCase() === "guest" ? "guest" : toRunMode(value);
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
