# Global Halkah/Mohala Filter — Design

**Date:** 2026-07-19
**Branch:** feature/guest-filter
**Status:** Approved for planning

## Goal

Let any visitor (guest, User, or Admin) pick a **Halkah** and/or **Mohala** filter once
on the Dashboard, persist that choice in a cookie, and have **every** page (dashboard
stat cards + charts, and the Karkun / Amal / Azam / Report lists) reflect that scope.
Additionally, surface a **Mohala dropdown on the Karkun page for everyone** (currently
admin-only) so the filter is usable on a phone.

## Decisions (confirmed with user)

- **Who:** Everyone — guests AND logged-in users see and are scoped by the filter.
- **Scope:** Everything — dashboard counts/charts and all data lists.
- **Placement:** Dashboard holds the primary dropdowns. Other pages silently obey the
  cookie, except Karkun which also exposes a Mohala/Halkah dropdown (the "filter on
  phone" request).
- **Mechanism:** Server-side. Filter change writes the cookie via JS then reloads; each
  page reads the cookie in `OnGetAsync` and filters data before building the view.

## Data model recap

```
Halkah (HalkahGroup)  --Id-->  Mohala.HalkahId
Mohala                --Id-->  Karkun.MohalaId / Amal.MohalaId / Azam.MohalaId
```

Karkun, Amal, Azam each also store `MohalaName`. Filtering by `MohalaId` (and, for a
Halkah-only selection, by the set of `Mohala.Id` whose `HalkahId` matches) is enough to
scope every page.

## Components

### 1. Cookie — single source of truth

- `fltHalkahId` — selected `Halkah.Id` ("" = all Halkah)
- `fltMohalaId` — selected `Mohala.Id` ("" = all Mohala within the selected Halkah)

Persistent (~30 days), path `/`, **not** HttpOnly (JS must set them). Semantics:

| fltHalkahId | fltMohalaId | Meaning |
|-------------|-------------|---------|
| ""          | ""          | All data (no filter) |
| set         | ""          | All mohalas in that Halkah |
| set         | set         | That single Mohala |
| ""          | set         | Treated as: that single Mohala (Halkah inferred) |

### 2. Shared helper — `Helpers/FilterCookie.cs`

Static class, so filter logic lives in exactly one place:

- `(string HalkahId, string MohalaId) Read(HttpRequest req)` — pulls the two cookie
  values (defaulting to "").
- `IEnumerable<string> ScopedMohalaIds(string halkahId, string mohalaId, List<Mohala> allMohala)`
  — returns the set of `Mohala.Id` in scope:
  - `mohalaId` set → just `[mohalaId]`
  - else `halkahId` set → all `m.Id where m.HalkahId == halkahId`
  - else → all mohala ids (no filter)
- Convenience: `bool IsActive(...)` for showing the "Showing / Clear" chip.

Pages use `ScopedMohalaIds` to build a `HashSet<string>` and filter their `Items`
(`k => scoped.Contains(k.MohalaId)`).

### 3. Dashboard (`Pages/Index`)

- **View:** a filter strip at the top with two `<select>`s (Halkah, Mohala). Mohala
  options narrow to the chosen Halkah client-side, reusing the `allMohalaData` /
  `filterMohalaOpts` pattern already present in `Karkun.cshtml`. A "Showing: *Halkah ·
  Mohala* ✕ Clear" indicator when a filter is active.
- **JS:** on change, write `fltHalkahId` / `fltMohalaId` cookies then `location.reload()`.
  "Clear" writes empty cookies and reloads.
- **Code-behind (`Index.cshtml.cs`):** read the cookie; compute
  `scoped = ScopedMohalaIds(...)`; filter `karkunList`, `amalList`, `azamList` by
  `scoped.Contains(x.MohalaId)`; when a Halkah is selected, restrict `mohalaList` and
  `halkahList` accordingly. All existing counts/charts are then computed off the filtered
  lists (no other logic changes). Also expose selected names for the indicator + to
  pre-select the dropdowns.

### 4. Karkun (`Pages/Manage/Karkun`)

- **Code-behind:** read cookie, filter `Items` by `scoped.Contains(k.MohalaId)` in
  `OnGetAsync`. Expose `SelectedHalkahId` / `SelectedMohalaId` for pre-selecting the
  dropdowns.
- **View:** the existing `fHalkah` / `fMohala` selects (currently wrapped in
  `@if (isAdmin)`) become visible to **everyone**. Their `onchange` no longer calls the
  client-side `applyFilter()` for these two fields; instead it writes the cookie and
  reloads (server re-scopes). "All Mohala" / "All Halkah" options clear the respective
  cookie. Remaining client filters (search, category, pengalaman, status; role stays
  admin-only) keep working client-side on the already-scoped rows. `applyFilter()` drops
  its halkah/mohala handling.

### 5. Azam (`Pages/Manage/Azam`)

- **Code-behind:** read cookie, filter `Items` (and, for consistency, the mohala/karkun
  helper lists used by the Add modal need to remain complete for admins adding records —
  so only `Items` is scoped, not the Add-modal source lists). Pre-select nothing new in
  the UI (Azam has no in-page Halkah/Mohala filter; it silently obeys the cookie).

### 6. Amal & Report — reuse existing filters

Both already filter by Halkah (Amal) / Halkah+Mohala (Report) via `[BindProperty(SupportsGet)]`
query params, with redirect flows that carry those params. To stay low-risk:

- **Amal:** when the request has no explicit `FilterHalkahId` query key, seed it from the
  cookie (`fltHalkahId`) instead of (currently) the user's own Halkah default. Also apply
  `fltMohalaId` to narrow `MohalaList` to that single mohala when set. The existing
  Halkah dropdown, on change, also updates the cookie so the selection propagates to other
  pages. Non-admin write-lock behavior is unchanged.
- **Report:** when no `FilterHalkahId` / `FilterMohalaId` query keys are present, seed them
  from the cookie. Existing query-param UI and Excel export keep working unchanged; on
  change the controls also update the cookie.

### 7. Security / writes (unchanged invariant)

No write handler reads the cookie. Every `OnPostAdd/Update/Delete` continues to
re-derive Mohala from **session** and enforce its existing role guard. The cookie only
affects what is *displayed*.

## Data flow

```
User picks Halkah/Mohala (Dashboard or Karkun dropdown)
   → JS writes fltHalkahId / fltMohalaId cookie
   → location.reload()
   → OnGetAsync: FilterCookie.Read(Request)
   → ScopedMohalaIds(...) → HashSet<string>
   → Items / lists filtered → counts, charts, tables built from filtered data
   → dropdowns pre-selected from cookie; "Showing … Clear" shown
```

## Error handling

- Cookie holds a stale/deleted Halkah or Mohala id → `ScopedMohalaIds` treats an id that
  matches no current Halkah/Mohala as "not set" (falls through to the next level, i.e. a
  dead Mohala id falls back to the Halkah scope, a dead Halkah id falls back to "All").
  This prevents a stale cookie from stranding the user on an empty "No records" view.
- All existing `try/catch` blocks in the page models are preserved.

## Testing / verification

- Guest, no cookie → all pages show all data (current behavior preserved).
- Set Halkah only on Dashboard → dashboard counts/charts, Karkun, Azam, Amal, Report all
  restrict to that Halkah's mohalas; reload persists across navigation.
- Set Halkah + Mohala → all pages show just that Mohala.
- Karkun on a narrow (phone) viewport → Mohala dropdown visible and functional for a guest.
- Clear → returns to all-data view; cookies emptied.
- Logged-in User/Admin: view scoped by cookie, but Add/Edit still operate on their session
  Mohala (write path unaffected).
- Stale cookie id → no crash.

## Out of scope (YAGNI)

- Global filter bar in the top layout on every page (user chose Dashboard-only placement).
- Instant client-side chart re-rendering (server reload is acceptable).
- Persisting the filter server-side / per-user (cookie is sufficient).
