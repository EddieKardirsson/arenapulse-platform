import { API_URL, ApiError } from "@/lib/auth";
import type { RunMode } from "@/types/game-bridge";

// Mirrors the backend DTOs in `Contracts/LeaderboardContracts.cs`.
export interface LeaderboardEntry {
  rank: number;
  runId: string;
  userId: string;
  displayName: string;
  score: number;
  kills: number;
  survivalSeconds: number;
  victory: boolean;
  completedAt: string;
}

export interface LeaderboardResponse {
  mode: RunMode;
  /** `YYYY-MM-DD` on the daily board, `null` on the standard one. */
  date: string | null;
  /** `null` on the standard board, or when the date has no challenge. */
  seed: number | null;
  entries: LeaderboardEntry[];
}

export interface LeaderboardQuery {
  limit?: number;
  mode?: RunMode;
  /** Daily board only; the server defaults to today (UTC). */
  date?: string;
}

/** Public read: sent without a token, so it can never end a session with a 401. */
export async function getLeaderboard(
  { limit = 25, mode = "standard", date }: LeaderboardQuery = {},
  signal?: AbortSignal,
): Promise<LeaderboardResponse> {
  const query = new URLSearchParams({ limit: String(limit), mode });
  if (date) query.set("date", date);

  let response: Response;
  try {
    response = await fetch(`${API_URL}/api/leaderboard?${query}`, { signal });
  } catch {
    throw new ApiError("Can't reach the ArenaPulse server. It may still be waking up; try again in a moment.", 0);
  }

  if (!response.ok) {
    throw new ApiError(
      `Couldn't load the leaderboard (HTTP ${response.status}). Try again in a moment.`,
      response.status,
    );
  }

  return (await response.json()) as LeaderboardResponse;
}
