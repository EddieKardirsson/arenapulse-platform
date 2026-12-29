# ArenaPulse — Live Production WebGL Benchmark (EX-107)

- **Date:** 2026-12-18
- **Target URL:** `https://arenapulse-platform.vercel.app`
- **Build:** `arenapulse-unity` `v0.1.4` (WebGL, `.unityweb` Brotli fallback format)
- **Test Mode:** `/play?mode=guest` (unranked Guest Trial; zero backend API dependency)
- **Edge Node:** Vercel `arn1` (Stockholm)
- **Client Environment:** Windows 10 (x64), Microsoft Edge `159.0.0.0` (InPrivate window) — *[Intel i7-7700K CPU / 32 GB DDR4 RAM / GTX 1080 Ti GPU]*
- **Benchmark Type:** Desktop PC — unthrottled pass + simulated low-spec pass (`4× CPU slowdown`, `Fast 4G` network throttling). *(Not measured on a physical low-spec laptop; note in report.)*

## 1. Transfer Sizes & Network Verification (Cold, Fast 4G)

| Asset | Status | Type | Size (Network) | Load Time | Notes |
| --- | --- | --- | --- | --- | --- |
| `game.loader.js` | 200 | script | 71.9 kB | 256 ms | Loader script |
| `game.framework.js.unityweb` | 200 | fetch | 76.3 kB | 373 ms | Missing `Content-Encoding: br` warning |
| `game.wasm.unityweb` | 200 | fetch | 8.2 MB (`8,188,435 B`) | 13.11 s | `application/vnd.unity`, `X-Vercel-Cache: HIT`, `max-age=0, must-revalidate` |
| `game.data.unityweb` | 200 | fetch | 4.7 MB (`4,673,415 B`) | 9.55 s | Cached in `UnityCache` (revalidated on warm load) |

- **Total `/game/` subset (4 / 36 requests):** `13,017 kB` transferred / `13,056 kB` resources
- **Total page (36 requests):** `13,303 kB` transferred / `14,329 kB` resources (`DOMContentLoaded: 3.02 s`, `Load: 3.02 s`, `Finish: 32.92 s`)
- **Guest Mode API Isolation (`/api/` filter):** `0 / 36 requests` (zero network traffic to Render backend)

## 2. Startup Timing (Stopwatch, Fast 4G + 4× CPU Slowdown)

- **Cold load** (`Disable cache` checked): **24.67 s**
- **Warm load** (browser cache enabled; `game.data.unityweb` served/revalidated from `UnityCache`): **4.92 s**

## 3. Runtime FPS, Memory & Input Checks

| Metric | Unthrottled Desktop | Throttled (`4× CPU`, `Fast 4G`) |
| --- | --- | --- |
| Tab memory right before/at load | ~390,000 kB (~381 MiB) | Similar |
| Tab memory after 15 s play | ~350,000 kB (~342 MiB) | Similar |
| GPU memory (steady play) | ~100 MB | Slightly lower |
| GPU memory (boss wave) | ~115 MB avg | Slightly lower |
| FPS (steady play) | 60 FPS | 58 FPS |
| FPS (boss wave) | 60 FPS | 56 FPS |

- **Memory behavior note:** Initial memory dropped ~40 MB after 15 s once temporary startup/decompression buffers cleared. *(Note: Run 2 post-restart peak not logged separately.)*
- **Keyboard live checks:** `Tab` exits canvas, `Shift+Tab` returns, `Escape` pauses Unity, `RunSummaryOverlay` traps `Tab` focus and displays `"Create Account for Future Runs"`. — **All passed.**

## 4. Lighthouse Scores (Desktop Preset)

| Route | Performance | Accessibility | Best Practices | Notes |
| --- | --- | --- | --- | --- |
| `/` | 100 | 100 | 100 | Warning: IndexedDB present from prior guest run; slow-load timeout banner |
| `/register` | 100 | 100 | 100 | Warning: IndexedDB present |
| `/play?mode=guest` | 73 | 100 | 100 | Expected WebGL overhead; warning: IndexedDB present |
| `/hub` | 100 | 100 | 100 | Warning: IndexedDB present |
| `/armory` | 100 | 100 | 100 | Warning: IndexedDB present |
| `/leaderboard` | 100 | 100 | 100 | Warning: IndexedDB present |

## 5. Key Optimization Finding (Recommended Future Work)

1. **Missing `Content-Encoding: br` header on `*.unityweb` files:** Vercel currently serves the Unity WebGL `.unityweb` files as `application/vnd.unity` without a `Content-Encoding: br` response header, triggering Unity's software JS decompression fallback and logging startup warnings for `framework.js.unityweb`, `data.unityweb`, and `wasm.unityweb`. Adding `Content-Encoding: br` headers (tested carefully in Vercel) would let the browser decode natively and stream-compile WebAssembly, reducing cold-load startup time.
2. **Revalidation caching header:** `/game/Build/game.wasm.unityweb` uses `Cache-Control: public, max-age=0, must-revalidate` (and only `game.data.unityweb` appeared in `Cache storage -> UnityCache`). Longer immutable cache lifetimes on versioned build paths could eliminate warm-load ETag round trips.
3. **Lighthouse IndexedDB caveat:** Audits were run in the same InPrivate window after playing `/play?mode=guest`, which populated Unity's IndexedDB cache.