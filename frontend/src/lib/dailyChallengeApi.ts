import { API_URL, ApiError } from "@/lib/auth";

// Mirrors `DailyChallengeResponse` in `Contracts/DailyChallengeContracts.cs`.
export interface DailyChallengeResponse {
  dailySeedId: string;
  date: string;
  seed: number;
  nextResetAtUtc: string;
}

/** Public read: sent without a token. */
export async function getDailyChallenge(signal?: AbortSignal): Promise<DailyChallengeResponse> {
  let response: Response;
  try {
    response = await fetch(`${API_URL}/api/daily-challenge`, { signal });
  } catch {
    throw new ApiError("Can't reach the ArenaPulse server. It may still be waking up; try again in a moment.", 0);
  }

  if (!response.ok) {
    throw new ApiError(
      `Couldn't load the daily challenge (HTTP ${response.status}). Try again in a moment.`,
      response.status,
    );
  }

  return (await response.json()) as DailyChallengeResponse;
}
