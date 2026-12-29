# ArenaPulse — EU Accessibility Act / WCAG 2.1 AA Audit (EX-106 & EX-107)

- **Date:** 2026-12-18
- **Scope:** `/`, `/login`, `/register`, `/hub`, `/armory`, `/leaderboard`, `/play`, `PlayerShell`, `AuthForm`, `LoadingScreen`, `RunSummaryOverlay` (player & guest variants)
- **Live Lighthouse Accessibility Score:** **100 / 100** across all 6 audited routes (`/`, `/register`, `/play?mode=guest`, `/hub`, `/armory`, `/leaderboard`)

## 1. Fixes Applied in EX-106

### Landmarks, Skip Link & Page Metadata
- Added `SkipLink` as the first element in `layout.tsx`, visible on `:focus-visible`, jumping to `#main-content`.
- Added `id="main-content" tabIndex={-1}` (with `outline-none` for programmatic focus only) to `<main>` in `PlayerShell`, `page.tsx`, `AuthForm`, and `LoadingScreen`.
- Added route-level titles via `login/layout.tsx` (`"Sign in | ArenaPulse"`) and `register/layout.tsx` (`"Create account | ArenaPulse"`) — root layout has no `title.template`.
- Replaced empty decorative `<aside>` in `AuthForm` with `<div aria-hidden="true">`.
- Added visible `"All fields are required."` form hint in `AuthForm`.
- Updated guest summary CTA from `"Create Account to Save Progress"` to `"Create Account for Future Runs"` to avoid implying retroactive stat carryover.

### Unity WebGL Keyboard-Trap Fix (WCAG 2.1.2)
- **Before:** Unity called `preventDefault()` on `Tab` at the `window` level for every target, trapping keyboard focus on the canvas and page controls.
- **After:** Added a document-level bubble `keydown` listener in `UnityGameWrapper.tsx` calling `stopPropagation()` only for unmodified `Tab` / `Shift+Tab` (ignoring `Ctrl`/`Alt`/`Meta`), preventing Unity's `window` handler from intercepting `Tab` while keeping `Escape` pause and React's `RunSummaryOverlay` `Tab` focus trap intact.
- Verified in browser against real `v0.1.4` build: `Tab` moves `canvas -> Fullscreen`; `Shift+Tab` moves `Fullscreen -> canvas -> Back to home`; `Escape` pauses Unity; overlay traps `Tab`.
- Set `aria-label="ArenaPulse game canvas"` and `aria-describedby="game-controls"` post-mount via `setAttribute` (since `react-unity-webgl`'s `<Unity>` drops `aria-*` props).
- Added a persistent single-row control strip beneath the canvas frame including `"Tab: Leave the game"`, added an inset canvas focus ring (`focus-visible:outline-offset-[-4px]`) to avoid `overflow-hidden` clipping, and restricted initial canvas auto-focus to when focus is still on `body` or inside the frame.

## 2. Already Passing Criteria
- **Document & Headings:** `lang="en"`, single `h1` per route, sequential heading levels.
- **ARIA & Live Regions:** Dialog (`role="dialog"`, `aria-modal`, `aria-labelledby`), leaderboard tabs (full tab ARIA + arrow/`Home`/`End` keys), Armory `aria-disabled` hints, form `htmlFor`/`aria-invalid`/`aria-describedby`/`autocomplete`, `role="alert"` / `role="status"` regions, `lucide-react` `aria-hidden` icons.
- **Non-Color Indicators:** Victory/Defeat (text), `"You"` (badge + left border), Daily/Guest badges (text), Equipped/Owned/Locked (text + icons), errors/sync state (text).
- **Reduced Motion:** `.arena-pulse` respects `prefers-reduced-motion`; spinner/pulse/transition utilities use `motion-safe:`.

## 3. Computed Contrast Ratios

| Color Pair | Ratio | Target | Status |
| --- | --- | --- | --- |
| `frost` on `void` / `deck` | 15.50 / 13.61 | 4.5:1 | Pass |
| `haze` on `void` / `deck` | 8.80 / 7.73 | 4.5:1 | Pass |
| `arc` on `void` / `deck` | 11.75 / 10.32 | 4.5:1 | Pass |
| `pulse` on `void` / `deck` | 6.30 / 5.53 | 4.5:1 | Pass |
| `hazard` on `void` / `deck` | 9.28 / 8.14 | 4.5:1 | Pass |
| `void` on `pulse` (primary button) | 6.30 | 4.5:1 | Pass |
| `edge` border on `void` / `deck` | 4.56 / 4.01 | 3.0:1 | Pass |
| Focus ring (`arc`) on `void` | 11.75 | 3.0:1 | Pass |
| Unfocused game frame border (decorative) | 2.90 | 3.0:1 | Kept (decorative) |

## 4. Known WebGL Accessibility Limitations
- In-game HUD, upgrade selection cards, and pause menu are rendered inside the `<canvas>` and are not readable by screen readers.
- Core bullet-heaven gameplay relies on visual feedback and real-time movement input.
- Mitigation: Surrounding DOM (skip link, persistent controls strip, keyboard trap escape, and accessible post-run `RunSummaryOverlay`) meets WCAG 2.1 AA / EAA structural requirements.