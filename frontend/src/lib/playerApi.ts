import { ApiError, authFetch } from "@/lib/auth";

export const MAX_EQUIPPED_PERKS = 2;

// Mirrors the backend DTOs in `Contracts/PlayerContracts.cs`.
export interface ProfileResponse {
  userId: string;
  username: string;
  email: string;
  coinBalance: number;
  totalRuns: number;
  totalKills: number;
  bestSurvivalSeconds: number;
  updatedAt: string;
  equippedWeaponCode: string;
  equippedPerkCodes: string[];
}

export type ItemCategory = "Weapon" | "Perk";

export interface ArmoryItemDto {
  id: string;
  code: string;
  name: string;
  category: ItemCategory;
  description: string;
  coinCost: number;
  isDefaultUnlocked: boolean;
  isUnlocked: boolean;
  isEquipped: boolean;
  unlockedAt: string | null;
}

export interface ArmoryResponse {
  coinBalance: number;
  items: ArmoryItemDto[];
}

export interface UnlockItemRequest {
  code: string;
}

export interface EquipItemRequest {
  code: string;
  equip: boolean;
}

async function requestJson<T>(path: `/${string}`, init: RequestInit = {}): Promise<T> {
  let response: Response;
  try {
    response = await authFetch(path, init);
  } catch {
    throw new ApiError("Can't reach the ArenaPulse server. Check your connection and try again.", 0);
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as { title?: string } | null;
    throw new ApiError(
      response.status < 500 && problem?.title
        ? problem.title
        : "The server couldn't complete that. Try again in a moment.",
      response.status,
    );
  }

  return (await response.json()) as T;
}

function sendJson<T>(path: `/${string}`, method: "POST" | "PUT", body: UnlockItemRequest | EquipItemRequest) {
  return requestJson<T>(path, {
    method,
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}

export const getProfile = (signal?: AbortSignal) => requestJson<ProfileResponse>("/api/profile", { signal });

export const getArmory = (signal?: AbortSignal) => requestJson<ArmoryResponse>("/api/armory", { signal });

export const unlockItem = (request: UnlockItemRequest) =>
  sendJson<ArmoryResponse>("/api/armory/unlock", "POST", request);

export const equipItem = (request: EquipItemRequest) =>
  sendJson<ArmoryResponse>("/api/armory/equip", "PUT", request);
