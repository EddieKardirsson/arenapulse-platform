# ArenaPulse — Two-Way WebGL Game Bridge Contract

## 1. Overview & Lifecycle Flow

The Next.js frontend (`react-unity-webgl`) and the Unity 6.3 LTS WebGL build communicate exclusively via serialized **camelCase JSON strings** across two decoupled directions:

1. **Boot & Ready Signal (Unity → Web):** Once the WebGL canvas initializes its scene and `GameBridge` object, Unity invokes `NotifyUnityReady()` in `ArenaPulseBridge.jslib`, dispatching a `window` event (`arenapulse:unity-ready`) to React.
2. **Run Initialization (Web → Unity):** React fetches the authenticated player's active loadout and meta-progression stats from `ArenaPulse.Api`, builds an `InitPayload`, and sends it into Unity via `sendMessage("GameBridge", "InitializeRun", jsonString)`.
3. **Gameplay Loop (Unity Standalone):** Unity runs the 3-minute (180-second) top-down arena survival session locally with zero network calls during combat.
4. **Run Completion (Unity → Web → Backend):** When the 3-minute timer expires or player HP reaches `0`, Unity serializes a `RunResultPayload` and calls `NotifyRunCompleted(jsonString)` in `ArenaPulseBridge.jslib`, dispatching `arenapulse:run-completed` to React, which `POST`s the payload to `/api/runs` with the user's JWT Bearer token.

---

## 2. Cross-Stack Serialization Rules & File Locations

To guarantee zero parsing mismatches between **ASP.NET Core (`System.Text.Json`)**, **TypeScript**, and **Unity (`JsonUtility`)**:

- **Property Casing:** All JSON keys **must** use `camelCase`. ASP.NET Core uses `camelCase` by default; Unity `JsonUtility` serializes public C# fields verbatim, so Unity DTO fields use `camelCase` names directly.
- **No Dictionaries or Polymorphism:** Unity's `JsonUtility` does not serialize `Dictionary<TKey, TValue>` or C# `record` positional properties. All Unity-facing payloads use flat primitives, arrays/lists (`string[]`), and `[Serializable]` classes.
- **Timestamps:** ISO-8601 UTC strings (`"2026-12-05T10:30:00Z"`).

### Contract Implementation Files
- **Backend DTOs (`arenapulse-platform`):** `backend/ArenaPulse.Api/Contracts/GameBridgeContracts.cs`
- **Frontend Types (`arenapulse-platform`):** `frontend/src/types/game-bridge.ts`
- **Unity Bridge Models (`arenapulse-unity`):** `Assets/Scripts/Bridge/GameBridge.cs`
- **Unity WebGL Plugin (`arenapulse-unity`):** `Assets/Plugins/WebGL/ArenaPulseBridge.jslib`

---

## 3. Direction 1: Web → Unity (`InitPayload`)

Sent from Next.js to Unity via `sendMessage("GameBridge", "InitializeRun", JSON.stringify(payload))` when starting a run.

### Canonical JSON Example

```json
{
  "runSessionId": "8f3c2e1a-6b4d-4c9a-9e12-3a7b5d8c1f04",
  "playerId": "d290f1ee-6c54-4b01-90e6-d701748f0851",
  "displayName": "Valen",
  "equippedWeaponId": "weapon_arc_lance",
  "equippedCharacterId": "char_vanguard",
  "unlockedItemIds": [
    "weapon_pulse_blaster",
    "weapon_arc_lance",
    "char_vanguard",
    "relic_magnet_core"
  ],
  "metaUpgrades": {
    "maxHpLevel": 2,
    "moveSpeedLevel": 1,
    "damageLevel": 3,
    "pickupRadiusLevel": 1,
    "xpGainLevel": 0
  },
  "targetDurationSeconds": 180
}
```

### Field Reference (`InitPayload`)

| Field | JSON Type | Description |
| :--- | :--- | :--- |
| `runSessionId` | `string` (UUID) | Unique run identifier generated when launching a run. |
| `playerId` | `string` (UUID) | Authenticated user's ID from `ArenaPulse.Api`. |
| `displayName` | `string` | Player's display name rendered in the HUD. |
| `equippedWeaponId` | `string` | Active starting weapon item key (e.g., `weapon_arc_lance`). |
| `equippedCharacterId` | `string` | Active character chassis key (e.g., `char_vanguard`). |
| `unlockedItemIds` | `string[]` | All weapon, character, and relic IDs unlocked by the player. |
| `metaUpgrades` | `object` | Permanent upgrade levels (`maxHpLevel`, `moveSpeedLevel`, `damageLevel`, `pickupRadiusLevel`, `xpGainLevel`). |
| `targetDurationSeconds` | `number` | Run survival goal in seconds (`180`). |

---

## 4. Direction 2: Unity → Web → Backend (`RunResultPayload`)

Sent from Unity to React via `NotifyRunCompleted(jsonString)` in `ArenaPulseBridge.jslib`, then submitted to `POST /api/runs`.

### Canonical JSON Example

```json
{
  "runSessionId": "8f3c2e1a-6b4d-4c9a-9e12-3a7b5d8c1f04",
  "survived": true,
  "durationSeconds": 180,
  "enemiesDefeated": 342,
  "goldEarned": 215,
  "xpEarned": 1480,
  "score": 18450,
  "finalLevel": 14,
  "weaponUsedId": "weapon_arc_lance",
  "completedAtUtc": "2026-12-05T10:33:00Z"
}
```

### Field Reference (`RunResultPayload`)

| Field | JSON Type | Description |
| :--- | :--- | :--- |
| `runSessionId` | `string` (UUID) | Must match the `runSessionId` passed in `InitPayload`. |
| `survived` | `boolean` | `true` if the player survived the full `180` seconds; `false` on defeat. |
| `durationSeconds` | `number` | Elapsed survival duration in seconds (`1`–`180`). |
| `enemiesDefeated` | `number` | Total enemies eliminated during the run. |
| `goldEarned` | `number` | Currency collected to credit to the player's persistent wallet. |
| `xpEarned` | `number` | Meta-progression XP earned during the run. |
| `score` | `number` | Final run score used for leaderboard ranking. |
| `finalLevel` | `number` | In-run character level reached before run end. |
| `weaponUsedId` | `string` | Primary weapon ID used during the run. |
| `completedAtUtc` | `string` (ISO-8601) | UTC timestamp when the run ended. |

### Server-Side Validation Bounds (`POST /api/runs`)
Before crediting `GoldEarned` or persisting a `GameRun` row, `RunService` enforces:
- `RunSessionId` is non-empty and has not already been submitted (prevents duplicate replay submissions).
- `DurationSeconds` is between `1` and `185` (180s run cap + 5s clock tolerance); if `Survived == true`, `DurationSeconds >= 180`.
- `EnemiesDefeated`, `GoldEarned`, `XpEarned`, and `Score` are `>= 0` and within plausible upper bounds (`EnemiesDefeated <= 5000`, `GoldEarned <= 5000`, `Score <= 500000`).
- `FinalLevel` is between `1` and `100`, and `WeaponUsedId` matches an unlocked item owned by the authenticated player.

---

## 5. Error & Recovery Handling

- **Invalid JSON from Unity:** If `JSON.parse(event.detail)` throws in React, log the malformed payload and display a non-blocking retry/return-to-hub banner without crashing the page.
- **Transient API Failure on `POST /api/runs`:** Cache the serialized `RunResultPayload` in `sessionStorage` until `POST /api/runs` returns HTTP `200`/`201` (or `409 Conflict` if already recorded), allowing the player to retry submission if Render is waking from cold start.