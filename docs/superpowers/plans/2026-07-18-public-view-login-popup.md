# Public View + Login Popup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the Halkah app publicly viewable (all pages, all data) with add/edit/delete gated behind a global login popup instead of a mandatory Login page.

**Architecture:** Remove the view-time "redirect to /Login" guards so every page renders for guests. Load all data regardless of role. Enforce write access on the server by guarding every mutation handler. A Bootstrap login modal in the shared layout logs users in via a small `fetch()` to a JSON handler, so errors show in the popup and success reloads the page in place.

**Tech Stack:** ASP.NET Core Razor Pages (.NET), MongoDB via `MongoDbService`, Bootstrap 5 + Bootstrap Icons, session-based auth (SHA-256 password hashing, `Karkun` collection).

## Global Constraints

- Session keys set on login (must match existing): `UserName` (= `user.Name`), `KarkunId`, `Role`, `MohalaId`, `MohalaName`. Copy verbatim.
- Roles: `Admin` | `User`. Only these two values.
- Password hashing: `Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password))).ToLower()`.
- There is **no automated test project** in this repo (`Halkah.csproj` is the only project). Verification is `dotnet build` for compile checks plus manual browser verification. Do **not** scaffold a test project.
- Security rule: hiding a control in the view is never sufficient — every data-mutating handler MUST reject unauthorized requests server-side. View gating is cosmetic only.
- "Logged in" check (server): `!string.IsNullOrEmpty(HttpContext.Session.GetString("UserName"))`.
- "Logged in" check (view): `!string.IsNullOrEmpty(Context.Session.GetString("UserName"))`.
- "Is admin" check: `HttpContext.Session.GetString("Role") == "Admin"` (view: `Context.Session...`).
- Build command (run from repo root `C:\Users\shujak\source\repos\Halkah\Halkah`): `dotnet build`. Expected: `Build succeeded` with 0 errors.

---

## File Structure

Server page models (`Pages/**/*.cshtml.cs`):
- `Pages/Login.cshtml.cs` — add JSON AJAX login handler (popup backend).
- `Pages/Logout.cshtml.cs` — redirect target → `/Index`.
- `Pages/Manage/Profile.cshtml.cs` — keep login requirement, redirect target → `/Index`.
- `Pages/Index.cshtml.cs` — remove login redirect.
- `Pages/Manage/{Karkun,Amal,Azam}.cshtml.cs` — remove login redirect, load all data, guard mutations (require login; existing Admin-only checks stay).
- `Pages/Manage/{Halkah,Mohala}.cshtml.cs` — remove login+admin view redirect, guard mutations (require Admin).
- `Pages/Manage/Report.cshtml.cs` — remove login redirects (view-only page).

Views (`Pages/**/*.cshtml`):
- `Pages/Shared/_Layout.cshtml` — login modal, Login button, show all nav links.
- `Pages/Index.cshtml` — greeting adapts for guests.
- `Pages/Manage/{Karkun,Amal,Azam,Halkah,Mohala}.cshtml` — gate mutation controls on login/admin.

---

## Task 1: Login popup backend + redirect targets

**Files:**
- Modify: `Pages/Login.cshtml.cs` (add `OnPostLoginAjaxAsync`)
- Modify: `Pages/Logout.cshtml.cs:11`
- Modify: `Pages/Manage/Profile.cshtml.cs` (redirect targets at lines 36, 59, 89)

**Interfaces:**
- Produces: page handler `OnPostLoginAjaxAsync` reachable at `POST /Login?handler=LoginAjax`. Consumes form fields `Username`, `Password`, and antiforgery `__RequestVerificationToken`. Returns `JsonResult` shaped `{ success: bool, message?: string }`. On success sets the five session keys. Task 2's modal JS calls this.

- [ ] **Step 1: Add the AJAX login handler to `LoginModel`**

In `Pages/Login.cshtml.cs`, add this method inside the `LoginModel` class (e.g. after `OnPostAsync`). `Username` and `Password` are already `[BindProperty]` on the class, so they bind from the posted form automatically:

```csharp
public async Task<IActionResult> OnPostLoginAjaxAsync()
{
    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Password))).ToLower();
    var user = await _db.LoginAsync(Username, hash);
    if (user == null)
        return new JsonResult(new { success = false, message = "Invalid username or password." });

    HttpContext.Session.SetString("UserName", user.Name);
    HttpContext.Session.SetString("KarkunId", user.Id ?? "");
    HttpContext.Session.SetString("Role", user.Role);
    HttpContext.Session.SetString("MohalaId", user.MohalaId ?? "");
    HttpContext.Session.SetString("MohalaName", user.MohalaName ?? "");
    return new JsonResult(new { success = true });
}
```

- [ ] **Step 2: Point Logout at the public Index**

In `Pages/Logout.cshtml.cs`, change line 11 from:

```csharp
        return RedirectToPage("/Login");
```

to:

```csharp
        return RedirectToPage("/Index");
```

- [ ] **Step 3: Point Profile's login redirects at Index**

In `Pages/Manage/Profile.cshtml.cs`, there are three `return RedirectToPage("/Login");` lines (36, 59, 89). Change **all three** to:

```csharp
            return RedirectToPage("/Index");
```

Profile keeps its login requirement — only the redirect target changes. Use Edit with `replace_all: true` on the string `return RedirectToPage("/Login");` within this file.

- [ ] **Step 4: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Pages/Login.cshtml.cs Pages/Logout.cshtml.cs Pages/Manage/Profile.cshtml.cs
git commit -m "Add AJAX login handler; redirect logout/profile to Index"
```

---

## Task 2: Login modal + nav in shared layout

**Files:**
- Modify: `Pages/Shared/_Layout.cshtml`

**Interfaces:**
- Consumes: `POST /Login?handler=LoginAjax` from Task 1.
- Produces: a global `#loginModal` and a top-bar `#loginBtn` visible when logged out. Nothing later depends on these by name except manual verification.

- [ ] **Step 1: Show a Login button in the top bar when logged out**

In `Pages/Shared/_Layout.cshtml`, the topbar block currently ends with the role badge (lines ~100-103):

```html
        @if (!string.IsNullOrEmpty(userRole))
        {
            <span class="badge bg-success bg-opacity-10 text-success border border-success border-opacity-25 small fw-semibold d-none d-sm-inline">@userRole</span>
        }
```

Immediately **after** that `@if` block (still inside `<div class="topbar">`), add:

```html
        @if (string.IsNullOrEmpty(userName))
        {
            <button type="button" class="btn btn-success btn-sm ms-auto" data-bs-toggle="modal" data-bs-target="#loginModal">
                <i class="bi bi-box-arrow-in-right me-1"></i> Login
            </button>
        }
```

(`userName` is already defined at the top of the layout, line ~18.)

- [ ] **Step 2: Make Halkah and Mohala nav links visible to everyone**

In the sidebar nav, the Halkah + Mohala links are wrapped in `@if (userRole == "Admin") { ... }` (lines ~44-52). Remove the conditional wrapper so the two links always render. Replace:

```html
        @if (userRole == "Admin")
        {
            <a class="sidebar-link @Nav("/manage/halkah")" asp-page="/Manage/Halkah">
                <i class="bi bi-diagram-3-fill"></i> Halkah
            </a>
            <a class="sidebar-link @Nav("/manage/mohala")" asp-page="/Manage/Mohala">
                <i class="bi bi-geo-alt-fill"></i> Mohala
            </a>
        }
```

with:

```html
        <a class="sidebar-link @Nav("/manage/halkah")" asp-page="/Manage/Halkah">
            <i class="bi bi-diagram-3-fill"></i> Halkah
        </a>
        <a class="sidebar-link @Nav("/manage/mohala")" asp-page="/Manage/Mohala">
            <i class="bi bi-geo-alt-fill"></i> Mohala
        </a>
```

- [ ] **Step 3: Add the login modal markup**

In `Pages/Shared/_Layout.cshtml`, immediately **before** the closing `</body>` (after the inline `<script>` for the sidebar toggle, before `@await RenderSectionAsync(...)` is fine too — place it just before `</body>`), add:

```html
<!-- ===== LOGIN MODAL ===== -->
<div class="modal fade" id="loginModal" tabindex="-1" aria-hidden="true">
  <div class="modal-dialog modal-dialog-centered">
    <div class="modal-content">
      <div class="modal-header">
        <h5 class="modal-title"><i class="bi bi-person-lock me-2"></i>Login</h5>
        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
      </div>
      <form id="loginForm">
        @Html.AntiForgeryToken()
        <div class="modal-body">
          <div id="loginError" class="alert alert-danger py-2 d-none" role="alert"></div>
          <div class="mb-3">
            <label class="form-label">Username</label>
            <input type="text" name="Username" id="loginUsername" class="form-control" required autocomplete="username" />
          </div>
          <div class="mb-2">
            <label class="form-label">Password</label>
            <input type="password" name="Password" id="loginPassword" class="form-control" required autocomplete="current-password" />
          </div>
        </div>
        <div class="modal-footer">
          <button type="button" class="btn btn-light" data-bs-dismiss="modal">Cancel</button>
          <button type="submit" class="btn btn-success" id="loginSubmit">
            <i class="bi bi-box-arrow-in-right me-1"></i> Login
          </button>
        </div>
      </form>
    </div>
  </div>
</div>
```

- [ ] **Step 4: Add the modal submit script**

Immediately **after** the login modal markup (still before `</body>`), add:

```html
<script>
document.getElementById('loginForm')?.addEventListener('submit', async function (e) {
    e.preventDefault();
    var form = e.target;
    var errBox = document.getElementById('loginError');
    var btn = document.getElementById('loginSubmit');
    errBox.classList.add('d-none');
    btn.disabled = true;
    try {
        var resp = await fetch('/Login?handler=LoginAjax', {
            method: 'POST',
            body: new FormData(form),
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });
        var data = await resp.json();
        if (data.success) {
            window.location.reload();
        } else {
            errBox.textContent = data.message || 'Login failed.';
            errBox.classList.remove('d-none');
            btn.disabled = false;
        }
    } catch (ex) {
        errBox.textContent = 'Could not reach the server. Please try again.';
        errBox.classList.remove('d-none');
        btn.disabled = false;
    }
});
</script>
```

Note: `@Html.AntiForgeryToken()` renders the hidden `__RequestVerificationToken` field; `new FormData(form)` includes it, so the default Razor Pages antiforgery validation passes.

- [ ] **Step 5: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 6: Commit**

```bash
git add Pages/Shared/_Layout.cshtml
git commit -m "Add global login popup and show all nav links"
```

---

## Task 3: Public Index dashboard

**Files:**
- Modify: `Pages/Index.cshtml.cs:42-45`
- Modify: `Pages/Index.cshtml:5-11`

**Interfaces:**
- Consumes: session keys (may be empty for guests).
- Produces: Index renders for everyone; `Model.UserName` is empty for guests.

- [ ] **Step 1: Remove the login redirect from Index**

In `Pages/Index.cshtml.cs`, delete these two lines (44-45):

```csharp
        if (string.IsNullOrEmpty(UserName))
            return RedirectToPage("/Login");
```

Keep the two lines above them that read `UserName` and `Role` from session — the rest of `OnGetAsync` is unchanged (it already loads all data for the dashboard).

- [ ] **Step 2: Adapt the greeting for guests**

In `Pages/Index.cshtml`, replace the welcome banner (lines 5-11):

```html
<div class="welcome-banner">
    <div>
        <p class="welcome-title">Assalamualaikum, @Model.UserName 👋</p>
        <p class="welcome-sub">Here's an overview of your Dakwah system today.</p>
    </div>
    <span class="welcome-role">@Model.Role</span>
</div>
```

with:

```html
<div class="welcome-banner">
    <div>
        <p class="welcome-title">Assalamualaikum@(string.IsNullOrEmpty(Model.UserName) ? "" : ", " + Model.UserName) 👋</p>
        <p class="welcome-sub">Here's an overview of the Dakwah system today.</p>
    </div>
    @if (!string.IsNullOrEmpty(Model.Role))
    {
        <span class="welcome-role">@Model.Role</span>
    }
</div>
```

- [ ] **Step 3: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add Pages/Index.cshtml.cs Pages/Index.cshtml
git commit -m "Make Index dashboard publicly viewable"
```

---

## Task 4: Karkun — public view, guarded writes

**Files:**
- Modify: `Pages/Manage/Karkun.cshtml.cs` (OnGet lines 26-57; handlers 59-138)
- Modify: `Pages/Manage/Karkun.cshtml` (header line 3; Add button line 15)

**Interfaces:**
- Consumes: session (may be empty).
- Produces: page renders for all; `Items` contains all Karkun for everyone. Writes rejected when logged out; Admin-only writes still Admin-only.

- [ ] **Step 1: Remove the login redirect and load all data**

In `Pages/Manage/Karkun.cshtml.cs` `OnGetAsync`, delete lines 28-29:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
```

Then replace the role-scoped view block (lines 42-50):

```csharp
            if (IsAdmin)
            {
                Items = allItems;
            }
            else
            {
                Items = allItems.Where(k => k.MohalaId == UserMohalaId).ToList();
                MohalaList = MohalaList.Where(m => m.Id == UserMohalaId).ToList();
            }
```

with (everyone sees all data):

```csharp
            Items = allItems;
```

Leave the lines that set `IsAdmin`, `UserMohalaId`, `UserHalkahId` intact — the Add form still uses them for scoping.

- [ ] **Step 2: Guard the Add handler against guests**

In `OnPostAddAsync` (line 59), add a login guard as the first statement inside the method:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage();
```

`OnPostUpdateAsync`, `OnPostResetPasswordAsync`, and `OnPostDeleteAsync` already require `Role == "Admin"`, which implies logged in — leave those checks as they are.

- [ ] **Step 3: Gate the Add button on login in the view**

In `Pages/Manage/Karkun.cshtml`, change the header line 3:

```html
@{ ViewData["Title"] = "Karkun"; var isAdmin = Model.IsAdmin; }
```

to:

```html
@{ ViewData["Title"] = "Karkun"; var isAdmin = Model.IsAdmin; var isLoggedIn = !string.IsNullOrEmpty(Context.Session.GetString("UserName")); }
```

Then wrap the Add button (line 15) in a login check. Replace:

```html
    <button class="btn btn-primary btn-sm" data-bs-toggle="modal" data-bs-target="#addModal">
```

...through its closing `</button>` — locate the full button element — with the same markup wrapped:

```html
    @if (isLoggedIn)
    {
    <button class="btn btn-primary btn-sm" data-bs-toggle="modal" data-bs-target="#addModal">
        <i class="bi bi-plus-lg me-1"></i> Add
    </button>
    }
```

(The edit/delete controls are already inside `@if (isAdmin)` blocks — no change needed there.)

- [ ] **Step 4: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Pages/Manage/Karkun.cshtml.cs Pages/Manage/Karkun.cshtml
git commit -m "Karkun: public view, guard writes, hide Add for guests"
```

---

## Task 5: Amal — public view, guarded writes

**Files:**
- Modify: `Pages/Manage/Amal.cshtml.cs` (OnGet 40-118; handlers 121-255)
- Modify: `Pages/Manage/Amal.cshtml` (header line 3; Add Record button line 133; JS const near 547; inline edit button near 646)

**Interfaces:**
- Consumes: session.
- Produces: page renders for all; all Amal records for the selected week shown to everyone. Writes rejected for guests; Admin/User write rules unchanged.

- [ ] **Step 1: Remove the login redirect**

In `Pages/Manage/Amal.cshtml.cs` `OnGetAsync`, delete lines 42-43:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
```

- [ ] **Step 2: Show all data (remove non-admin view filters)**

Still in `OnGetAsync`, make the record set unfiltered by role. Replace the MohalaList block (lines 80-83):

```csharp
            // User sees only their own Mohala; Admin sees all in the selected Halkah
            MohalaList = IsAdmin
                ? filteredMohala
                : filteredMohala.Where(m => m.Id == UserMohalaId).ToList();
```

with:

```csharp
            // Everyone sees all Mohala in the selected Halkah
            MohalaList = filteredMohala;
```

Then delete the non-admin items filter (lines 92-93):

```csharp
            if (!IsAdmin)
                Items = Items.Where(a => a.MohalaId == UserMohalaId).ToList();
```

And delete the non-admin prev-week filter (line 111):

```csharp
            if (!IsAdmin) prevItems = prevItems.Where(a => a.MohalaId == UserMohalaId).ToList();
```

Leave the `FilterHalkahId` defaulting logic (lines 63-73) as-is; a guest simply gets the default Halkah view and can change the filter.

- [ ] **Step 3: Guard the Add handler against guests**

In `OnPostAddAsync` (line 121), add as the first statement:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage();
```

Do the same as the first statement of `OnPostUpdateAsync` (line 184):

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage();
```

`OnPostDeleteAsync`, `OnPostAddTypeAsync`, `OnPostUpdateTypeAsync`, `OnPostDeleteTypeAsync` already require `Role == "Admin"` — leave them.

- [ ] **Step 4: Gate the Add Record button and inline edit in the view**

In `Pages/Manage/Amal.cshtml`, change header line 3:

```html
@{ ViewData["Title"] = "Amal"; var isAdmin = Model.IsAdmin; var filterHalkahId = Model.FilterHalkahId; }
```

to:

```html
@{ ViewData["Title"] = "Amal"; var isAdmin = Model.IsAdmin; var filterHalkahId = Model.FilterHalkahId; var isLoggedIn = !string.IsNullOrEmpty(Context.Session.GetString("UserName")); }
```

Wrap the "Add Record" button (lines 132-136). Replace:

```html
                <div class="ms-auto">
                    <button class="btn btn-primary btn-sm" onclick="openAddModal()">
                        <i class="bi bi-plus-lg me-1"></i>Add Record
                    </button>
                </div>
```

with:

```html
                <div class="ms-auto">
                    @if (isLoggedIn)
                    {
                    <button class="btn btn-primary btn-sm" onclick="openAddModal()">
                        <i class="bi bi-plus-lg me-1"></i>Add Record
                    </button>
                    }
                </div>
```

Add a JS `isLoggedIn` flag next to the existing `isAdmin` const (line 547). Replace:

```javascript
const isAdmin             = @(isAdmin ? "true" : "false");
```

with:

```javascript
const isAdmin             = @(isAdmin ? "true" : "false");
const isLoggedIn          = @(isLoggedIn ? "true" : "false");
```

Gate the inline edit (pencil) button in the JS-rendered rows (lines ~638-648). It is a `<button ... onclick="editFromViewBtn(this)">` followed by the admin-only delete on line 649. Wrap the edit button in an `isLoggedIn` template guard so it matches the delete pattern. Change the block so the pencil button is emitted only when `isLoggedIn`:

```javascript
                    ${isLoggedIn ? `<button class="btn btn-outline-secondary btn-sm"
                        data-rec-id="${r.id}"
                        data-mohala-id="${r.mohalaId}"
                        data-type-id="${r.typeId}"
                        data-week-date="${r.weekDate}"
                        data-value="${escHtml(r.value)}"
                        data-status="${r.status}"
                        onclick="editFromViewBtn(this)">
                        <i class="bi bi-pencil-fill"></i>
                    </button>` : ''}
                    ${isAdmin ? `<button class="btn btn-danger btn-sm" onclick="deleteRecord('${r.id}','${r.mohalaId}')"><i class="bi bi-trash-fill"></i></button>` : ''}
```

Note: preserve the original opening `<button ...>` attributes exactly as they appear in the file (class list may differ from the sample above — keep whatever the file has); only add the `${isLoggedIn ? \`` prefix and `\` : ''}` suffix around that existing button element.

- [ ] **Step 5: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 6: Commit**

```bash
git add Pages/Manage/Amal.cshtml.cs Pages/Manage/Amal.cshtml
git commit -m "Amal: public view, guard writes, hide add/edit for guests"
```

---

## Task 6: Azam — public view, guarded writes

**Files:**
- Modify: `Pages/Manage/Azam.cshtml.cs` (OnGet 24-55; handlers 57-101)
- Modify: `Pages/Manage/Azam.cshtml` (header line 3; Add button lines 23-25)

**Interfaces:**
- Consumes: session.
- Produces: all Azam records shown to everyone; writes guarded.

- [ ] **Step 1: Remove the login redirect and show all data**

In `Pages/Manage/Azam.cshtml.cs` `OnGetAsync`, delete lines 26-27:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
```

Then replace the role-scoped block (lines 40-51):

```csharp
            if (IsAdmin)
            {
                MohalaList  = allMohala;
                KarkunList  = await _db.GetAllKarkunAsync();
                Items       = await _db.GetAllAzamAsync();
            }
            else
            {
                MohalaList  = allMohala.Where(m => m.Id == UserMohalaId).ToList();
                KarkunList  = (await _db.GetAllKarkunAsync()).Where(k => k.MohalaId == UserMohalaId).ToList();
                Items       = (await _db.GetAllAzamAsync()).Where(a => a.MohalaId == UserMohalaId).ToList();
            }
```

with:

```csharp
            MohalaList  = allMohala;
            KarkunList  = await _db.GetAllKarkunAsync();
            Items       = await _db.GetAllAzamAsync();
```

- [ ] **Step 2: Guard the Add handler against guests**

In `OnPostAddAsync` (line 57), add as the first statement:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage();
```

`OnPostUpdateAsync` and `OnPostDeleteAsync` already require `Role == "Admin"` — leave them.

- [ ] **Step 3: Gate the Add button in the view**

In `Pages/Manage/Azam.cshtml`, change header line 3:

```html
@{ ViewData["Title"] = "Azam"; var isAdmin = Model.IsAdmin; }
```

to:

```html
@{ ViewData["Title"] = "Azam"; var isAdmin = Model.IsAdmin; var isLoggedIn = !string.IsNullOrEmpty(Context.Session.GetString("UserName")); }
```

Wrap the Add button (lines 23-25). Replace:

```html
    <button class="btn btn-primary btn-sm" data-bs-toggle="modal" data-bs-target="#addModal">
        <i class="bi bi-plus-lg me-1"></i> Add
    </button>
```

with:

```html
    @if (isLoggedIn)
    {
    <button class="btn btn-primary btn-sm" data-bs-toggle="modal" data-bs-target="#addModal">
        <i class="bi bi-plus-lg me-1"></i> Add
    </button>
    }
```

Also set the JS `isLoggedIn` flag next to the existing `isAdmin` const (line 189). Replace:

```javascript
const isAdmin       = @(isAdmin ? "true" : "false");
```

with:

```javascript
const isAdmin       = @(isAdmin ? "true" : "false");
const isLoggedIn    = @(isLoggedIn ? "true" : "false");
```

(The per-row edit/delete controls are already inside `@if (isAdmin)` — no change needed.)

- [ ] **Step 4: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Pages/Manage/Azam.cshtml.cs Pages/Manage/Azam.cshtml
git commit -m "Azam: public view, guard writes, hide Add for guests"
```

---

## Task 7: Halkah — public view, Admin-only writes

**Files:**
- Modify: `Pages/Manage/Halkah.cshtml.cs` (OnGet 16-24; handlers 26-45)
- Modify: `Pages/Manage/Halkah.cshtml` (header line 3; Add button line 7; edit line 42; delete line 46)

**Interfaces:**
- Consumes: session.
- Produces: Halkah list viewable by everyone; add/edit/delete Admin-only.

- [ ] **Step 1: Remove both view redirects**

In `Pages/Manage/Halkah.cshtml.cs` `OnGetAsync`, delete lines 18-21:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage("/Manage/Karkun");
```

The method body becomes just `Items = await _db.GetAllHalkahAsync(); return Page();`.

- [ ] **Step 2: Guard all three handlers as Admin-only**

These handlers currently have **no** auth check (they relied on the removed OnGet redirect). Add an Admin guard as the first statement of each of `OnPostAddAsync` (26), `OnPostUpdateAsync` (34), `OnPostDeleteAsync` (41):

```csharp
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage();
```

- [ ] **Step 3: Gate Add/Edit/Delete controls on Admin in the view**

`Pages/Manage/Halkah.cshtml` has no `@{ }` header defining `isAdmin`. At the very top of the file (before the existing markup; keep any existing `@page`/`@model` lines the file already has at the top — insert after them), add:

```html
@{ var isAdmin = Context.Session.GetString("Role") == "Admin"; }
```

Wrap the Add button (line 7 through its closing `</button>`) in `@if (isAdmin) { ... }`:

```html
@if (isAdmin)
{
    <button class="btn btn-primary btn-sm" data-bs-toggle="modal" data-bs-target="#addModal">
        <i class="bi bi-plus-lg me-1"></i> Add
    </button>
}
```

(Match the exact button inner markup that exists in the file.)

Wrap the per-row edit button (the element at line 42 using `onclick="setEdit(...)"`) and the delete form (line 46 `<form method="post" asp-page-handler="Delete" ...>` through its `</form>`) together in a single `@if (isAdmin) { ... }` block so guests and Users see neither.

- [ ] **Step 4: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Pages/Manage/Halkah.cshtml.cs Pages/Manage/Halkah.cshtml
git commit -m "Halkah: public view, Admin-only writes"
```

---

## Task 8: Mohala — public view, Admin-only writes

**Files:**
- Modify: `Pages/Manage/Mohala.cshtml.cs` (OnGet 18-29; handlers 31-50)
- Modify: `Pages/Manage/Mohala.cshtml` (header; Add button line 7; edit line 55; delete line 59)

**Interfaces:**
- Consumes: session.
- Produces: Mohala list viewable by everyone; add/edit/delete Admin-only.

- [ ] **Step 1: Remove both view redirects**

In `Pages/Manage/Mohala.cshtml.cs` `OnGetAsync`, delete lines 20-23:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage("/Manage/Karkun");
```

Keep the rest of `OnGetAsync` (it loads `Items`, `HalkahList`, `UserHalkahId`).

- [ ] **Step 2: Guard all three handlers as Admin-only**

Add as the first statement of each of `OnPostAddAsync` (31), `OnPostUpdateAsync` (39), `OnPostDeleteAsync` (46):

```csharp
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage();
```

- [ ] **Step 3: Gate Add/Edit/Delete controls on Admin in the view**

At the very top of `Pages/Manage/Mohala.cshtml` (after any existing `@page`/`@model` lines), add:

```html
@{ var isAdmin = Context.Session.GetString("Role") == "Admin"; }
```

Wrap the Add button (line 7 through its `</button>`) in `@if (isAdmin) { ... }`. Wrap the per-row edit button (line 55 `onclick="setEdit(...)"`) and the delete form (line 59 `<form ... asp-page-handler="Delete" ...>` through `</form>`) together in a single `@if (isAdmin) { ... }` block.

- [ ] **Step 4: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Pages/Manage/Mohala.cshtml.cs Pages/Manage/Mohala.cshtml
git commit -m "Mohala: public view, Admin-only writes"
```

---

## Task 9: Report — public view

**Files:**
- Modify: `Pages/Manage/Report.cshtml.cs:186-187, 195-196`

**Interfaces:**
- Consumes: session (unused after change).
- Produces: Report page and its Excel export reachable without login. Report has no mutation handlers, so no write guard is needed.

- [ ] **Step 1: Remove the login redirect from the page GET**

In `Pages/Manage/Report.cshtml.cs` `OnGetAsync`, delete lines 186-187:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
```

- [ ] **Step 2: Remove the login redirect from the Excel export GET**

In `OnGetExcelAsync`, delete lines 195-196:

```csharp
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
```

- [ ] **Step 3: Build**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add Pages/Manage/Report.cshtml.cs
git commit -m "Report: publicly viewable, remove login redirects"
```

---

## Task 10: Full manual verification

**Files:** none (verification only).

**Interfaces:** exercises the running app end-to-end.

- [ ] **Step 1: Run the app**

Run: `dotnet run` (from repo root). Note the local URL printed (e.g. `http://localhost:5xxx`). Open it in a browser in a fresh/incognito window (no existing session).

- [ ] **Step 2: Verify guest view (logged out)**

Visit each page and confirm it loads with data and **no** add/edit/delete controls:
- `/` (Index) — dashboard + charts render; greeting shows no name; a **Login** button appears in the top bar.
- `/Manage/Karkun`, `/Manage/Amal`, `/Manage/Azam` — tables show all records; no Add button; no edit/delete.
- `/Manage/Halkah`, `/Manage/Mohala` — nav links visible; lists show; no Add/Edit/Delete.
- `/Manage/Report` — report renders; Excel export downloads.
- `/Manage/Profile` — redirects to `/` (guest has no profile).

- [ ] **Step 3: Verify the server-side write guard**

While logged out, confirm a direct POST is rejected (no data change). Example (PowerShell), expect a redirect/`3xx` or no created record — verify the record count is unchanged afterward:

```powershell
Invoke-WebRequest -Uri "http://localhost:5xxx/Manage/Halkah?handler=Add" -Method POST -Body @{ "Form.Name" = "HACK" } -MaximumRedirection 0 -SkipHttpErrorCheck
```

Expected: status 302/redirect (guard fired); reload `/Manage/Halkah` and confirm no "HACK" row was created.

- [ ] **Step 4: Verify the login popup**

Click **Login** on a non-Index page (e.g. `/Manage/Karkun`). In the popup:
- Enter a wrong password → error appears **inside the popup**, page does not navigate away.
- Enter valid Admin credentials → popup closes, page reloads, Add/Edit/Delete controls now appear, and the sidebar shows the user + Logout.

- [ ] **Step 5: Verify permissions are unchanged**

- As **Admin**: full CRUD on all pages, including Halkah/Mohala and Amal Type tab.
- Log out, log in as a **User** (non-admin): can Add on Karkun/Amal/Azam scoped to their own Mohala; cannot delete; Halkah/Mohala show no Add/Edit/Delete; Amal Type tab hidden. Note the User now *sees* all Mohalas' data (intended).

- [ ] **Step 6: Stop the app**

Stop `dotnet run` (Ctrl+C). If all checks passed, the feature is complete on branch `feature/public-view-login-popup`.

---

## Self-Review Notes

- **Spec coverage:** access model (Tasks 3-9 view + guards), remove view redirects (3,4,5,6,7,8,9), load all data (4,5,6; Halkah/Mohala/Report already unscoped), guard mutations (4,5,6 login-guard; 7,8 admin-guard; 9 none needed), Profile login-only + target (1), Logout target (1), login popup modal + fetch + JSON handler + antiforgery (1,2), nav visibility + default route (2; `/`→Index is Razor default, no Program.cs change), button gating (4-8). All spec sections map to a task.
- **No test project** exists; per Global Constraints the plan uses build + manual verification instead of automated tests. This is an intentional, disclosed deviation from default TDD.
- **Naming consistency:** view flag `isLoggedIn` and JS const `isLoggedIn` used consistently; server checks use `HttpContext.Session.GetString("UserName")`; session keys match the existing login exactly.
