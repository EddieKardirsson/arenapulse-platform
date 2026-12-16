import { API_URL, ApiError } from "@/lib/auth";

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
  entries: LeaderboardEntry[];
}

/** Public read: sent without a token, so it can never end a session with a 401. */
export async function getLeaderboard(limit = 25, signal?: AbortSignal): Promise<LeaderboardResponse> {
  let response: Response;
  try {
    response = await fetch(`${API_URL}/api/leaderboard?limit=${limit}`, { signal });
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
