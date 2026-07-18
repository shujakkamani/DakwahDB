# Google Maps Location for Mohala & Karkun — Design Spec

**Date:** 2026-07-18
**Project:** Halkah (ASP.NET Core Razor Pages, MongoDB, session-based auth)

## Summary

Add an optional Google Maps location to each Mohala and each Karkun. The user
pastes a Google Maps link (URL) into the add/edit form. When a record has a
location, its table row shows a 📍 button (in the Actions column) that opens the
link in a new browser tab. Anyone (including guests) can click it.

## Goals

- Store a Google Maps link per Mohala and per Karkun.
- Enter/edit it via the existing Add and Edit modals on each page.
- Show a 📍 button in the table row only when a location exists; button opens the
  link in a new tab.
- No change to who can view (everyone) or who can edit (existing rules).

## Non-Goals

- No geocoding, no coordinates parsing, no map embedding/preview.
- No validation that the pasted string is a valid Google Maps URL (free-text
  link; if blank, no button).
- No new permissions — the field rides on existing write rules.

## Data Model

Add one property to each model (string, default `""`):

- `Models/Mohala.cs`: `public string Location { get; set; } = "";`
- `Models/Karkun.cs`: `public string Location { get; set; } = "";`

Existing MongoDB documents without the field deserialize to `""` (Karkun already
has `[BsonIgnoreExtraElements]`; for both, a missing BSON element maps to the
property default). No migration needed.

## Forms (Add + Edit modals)

On both `Pages/Manage/Mohala.cshtml` and `Pages/Manage/Karkun.cshtml`:

- **Add modal:** add a text input labeled "Google Map Location (link)" bound to
  `Form.Location` (`asp-for="Form.Location"`). Optional.
- **Edit modal:** add the same input, and extend the row's `setEdit(...)` JS call
  to pass the record's `Location` so it pre-fills the edit input.

## Table Button

On both pages, in the **Actions column** of each row:

- If `item.Location` is non-empty, render:
  `<a href="@item.Location" target="_blank" rel="noopener" class="btn btn-outline-secondary btn-sm" title="Open in Google Maps"><i class="bi bi-geo-alt-fill"></i></a>`
- If empty, render nothing.
- Shown to **everyone** (not gated on login/admin) — it only opens a public map.
  The existing Edit/Delete buttons keep their current `@if (isAdmin)` gating; the
  location link sits in the same Actions cell but outside that gate.

## Persistence & Permissions (no handler changes)

- Mohala `OnPostAddAsync`/`OnPostUpdateAsync` already save the whole `Form`, so
  `Location` persists automatically once it's a model property and in the form.
- Karkun `OnPostAddAsync` saves the whole `Form`; `OnPostUpdateAsync` copies
  `Form` (only overriding Username/PasswordHash from the existing record), so
  `Location` from the edit form persists.
- Write rules are unchanged: Mohala add/edit stay Admin-only; Karkun add requires
  login (User scoped to own Mohala), Karkun edit stays Admin-only. The location
  input appears inside those already-gated modals.

## Files Touched

- `Models/Mohala.cs` — add `Location`.
- `Models/Karkun.cs` — add `Location`.
- `Pages/Manage/Mohala.cshtml` — add-modal input, edit-modal input, `setEdit`
  param, Actions-column 📍 link.
- `Pages/Manage/Karkun.cshtml` — same four edits.

No `.cshtml.cs` changes.

## Testing / Verification

Manual verification (`dotnet build` + running app):

1. Add a Mohala/Karkun with a pasted Google Maps link → row shows 📍 → clicking it
   opens the link in a new tab.
2. Add a record with a blank location → no 📍 button in that row.
3. Edit an existing record: the location input pre-fills; changing it saves.
4. As a guest, confirm the 📍 button is visible and works, while Add/Edit/Delete
   remain hidden/blocked per existing rules.

## Risks / Notes

- The link is free text; a malformed paste yields a broken link but no crash.
  `rel="noopener"` is used on the external link for safety.
- The edit modals use positional `setEdit(...)` JS; adding a parameter must keep
  the argument order consistent between the row's call site and the function
  signature.
