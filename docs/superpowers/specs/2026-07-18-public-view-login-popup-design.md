# Public View + Login Popup — Design Spec

**Date:** 2026-07-18
**Project:** Halkah (ASP.NET Core Razor Pages, MongoDB, session-based auth)

## Summary

Change the app's front door from a mandatory Login page to a public `Index`
dashboard. Everyone can view all data across every page. Logging in is only
required to add, edit, or delete data. Login happens through a global popup
(Bootstrap modal) available on every page — not a dedicated page.

## Goals

- `/Index` is the default landing page for everyone; no forced login.
- All pages and all records are viewable without logging in (read-only).
- Add / Edit / Delete require login and are enforced on the server.
- A "Login" button in the top bar opens a popup on any page.
- Existing Admin-vs-User rules for *who may edit what* are unchanged.

## Non-Goals

- No change to the underlying auth mechanism (still session-based, SHA-256
  password hashing, `Karkun` collection).
- No change to Admin/User edit permissions or Mohala-scoped write rules.
- No new roles, no password reset flow changes.

## Access Model

| Who | View data | Add / Edit / Delete |
|-----|-----------|---------------------|
| **Guest** (no session) | All pages, all data | None |
| **User** (logged in) | All pages, all data | Add + limited edit on own Mohala (existing rules) |
| **Admin** (logged in) | All pages, all data | Full CRUD everywhere (existing rules) |

Key point: viewing is now fully public. Logging in never shows *less* data than
a guest sees — it only unlocks write actions. The previous behavior where a
logged-in User saw only their own Mohala's records is removed for the **view**;
write actions remain Mohala-scoped for Users.

## Server-Side Changes

### Remove view-time login redirects

Delete the `if (session empty) return RedirectToPage("/Login")` guard from
`OnGetAsync` in:

- `Pages/Index.cshtml.cs`
- `Pages/Manage/Karkun.cshtml.cs`
- `Pages/Manage/Amal.cshtml.cs`
- `Pages/Manage/Halkah.cshtml.cs`
- `Pages/Manage/Mohala.cshtml.cs`
- `Pages/Manage/Azam.cshtml.cs`
- `Pages/Manage/Report.cshtml.cs` (both redirect sites in this file)

`Pages/Manage/Profile.cshtml.cs` **keeps** its login requirement (a guest has no
account to display), but its redirect target changes from `/Login` to `/Index`.

`Pages/Logout.cshtml.cs` redirect target changes from `/Login` to `/Index`.

### Load all data regardless of role

In each `OnGetAsync`, drop the non-admin "own Mohala only" view filter so the
tables show all records to everyone. Each page model exposes two flags for its
view:

- `IsLoggedIn` — `!string.IsNullOrEmpty(HttpContext.Session.GetString("UserName"))`
- `IsAdmin` — `HttpContext.Session.GetString("Role") == "Admin"` (already present
  on most pages)

`IsAdmin` and any Mohala-id session values are still read so the view can apply
per-record Admin/User write rules, but they no longer restrict what is *shown*.

### Guard every mutation handler

Because guests can now reach the pages, every write handler must reject requests
with no session on the server — hiding the button in HTML is not sufficient.

Add a login check at the top of each of these handlers; if not logged in, set an
error (or silently ignore) and `return RedirectToPage()`:

- Karkun: `OnPostAddAsync`, `OnPostUpdateAsync`, `OnPostResetPasswordAsync`, `OnPostDeleteAsync`
- Amal: `OnPostAddAsync`, `OnPostUpdateAsync`, `OnPostDeleteAsync`, `OnPostAddTypeAsync`, `OnPostUpdateTypeAsync`, `OnPostDeleteTypeAsync`
- Azam: `OnPostAddAsync`, `OnPostUpdateAsync`, `OnPostDeleteAsync`
- Halkah: `OnPostAddAsync`, `OnPostUpdateAsync`, `OnPostDeleteAsync`
- Mohala: `OnPostAddAsync`, `OnPostUpdateAsync`, `OnPostDeleteAsync`

Existing Admin-only checks (e.g. Update/Delete require `Role == "Admin"`) remain
on top of this new not-logged-in check. The not-logged-in guard runs first.

## Login Popup

### Modal

A Bootstrap modal is added to `Pages/Shared/_Layout.cshtml` so it is available on
every page. It contains username + password fields and an inline error area.

### Top bar / sidebar states

- **Logged out:** top bar shows a **Login** button that opens the modal. The
  sidebar footer (user avatar + Logout) is hidden.
- **Logged in:** unchanged from today — user info + Logout in the sidebar footer,
  role badge in the top bar.

### Submission mechanism

The modal submits via a small `fetch()` call to a JSON login endpoint so a wrong
password shows the error **inside the popup** without navigating away, and a
successful login reloads the current page in place.

New handler: `OnPostLoginAjaxAsync` on `LoginModel` (`/Login?handler=LoginAjax`),
which:

1. Reads username + password (JSON or form-encoded).
2. Hashes the password (existing SHA-256 logic) and calls `_db.LoginAsync`.
3. On success: sets the same session keys the current `OnPostAsync` sets
   (`UserName`, `KarkunId`, `Role`, `MohalaId`, `MohalaName`) and returns
   `JSON { success = true }`.
4. On failure: returns `JSON { success = false, message = "Invalid username or password." }`.

Anti-forgery: include the ASP.NET request-verification token in the fetch (read
from a hidden `__RequestVerificationToken` field rendered in the modal) so the
POST passes validation.

The old `/Login` page and its `OnPostAsync` remain as a working fallback route
but are no longer the app's front door.

## Routing & Navigation

- `/Index` is the default landing page (Razor Pages already maps `/` → `/Index`;
  removing the Index login redirect makes it public). No `Program.cs` change is
  required beyond confirming this.
- Sidebar links: **Halkah** and **Mohala** links become visible to everyone
  (currently gated behind `userRole == "Admin"`). All nav links are shown to all
  visitors; per-page Add/Edit/Delete controls are what gate behind login.
- Inside each page view (`.cshtml`), Add / Edit / Delete buttons and the
  add/edit modals render only when `IsLoggedIn` is true, and continue to respect
  the Admin/User distinction (e.g. delete only for Admin).

## Files Touched

Server (`.cshtml.cs`):

- `Pages/Index.cshtml.cs` — remove redirect; add `IsLoggedIn`.
- `Pages/Login.cshtml.cs` — add `OnPostLoginAjaxAsync` JSON handler.
- `Pages/Logout.cshtml.cs` — redirect to `/Index`.
- `Pages/Manage/Karkun.cshtml.cs` — remove redirect; load all data; add `IsLoggedIn`; guard mutations.
- `Pages/Manage/Amal.cshtml.cs` — same.
- `Pages/Manage/Azam.cshtml.cs` — same.
- `Pages/Manage/Halkah.cshtml.cs` — same.
- `Pages/Manage/Mohala.cshtml.cs` — same.
- `Pages/Manage/Report.cshtml.cs` — remove redirects.
- `Pages/Manage/Profile.cshtml.cs` — redirect target `/Login` → `/Index`.

Views (`.cshtml`):

- `Pages/Shared/_Layout.cshtml` — login modal, Login button, nav visibility.
- `Pages/Index.cshtml` — greeting adapts when logged out.
- `Pages/Manage/Karkun.cshtml`, `Amal.cshtml`, `Azam.cshtml`, `Halkah.cshtml`,
  `Mohala.cshtml` — gate Add/Edit/Delete controls on `IsLoggedIn`.

## Testing / Verification

Manual verification against the running app:

1. **Guest view** — as a logged-out visitor, every page (`Index`, `Karkun`,
   `Amal`, `Azam`, `Halkah`, `Mohala`, `Report`) loads and shows all data, with
   no Add/Edit/Delete buttons visible. `Profile` redirects to `Index`.
2. **Server-side guard** — a direct POST to a mutation handler while logged out is
   rejected (no data change).
3. **Login popup** — open the popup on a non-Index page; a wrong password shows an
   error inside the popup without navigating away; a correct password reloads the
   page and Add/Edit buttons appear.
4. **Permissions unchanged** — a logged-in User can add/edit within their own
   Mohala only and cannot delete; an Admin has full CRUD everywhere.

## Risks / Notes

- The write guards must be added to **every** mutation handler; a missed handler
  is a security hole (guest could write). The Files Touched list enumerates them.
- Anti-forgery token handling in the fetch must be correct or logins will 400.
- Removing the User view filter means Users now see other Mohalas' data; this is
  intended per the access model above.
