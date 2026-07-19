# Global Halkah/Mohala Filter Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let any visitor pick a Halkah/Mohala filter once (persisted in a cookie) and have every page — Dashboard counts/charts, Karkun, Azam, Amal, Report — reflect that scope, plus expose a Mohala dropdown on Karkun for everyone (usable on phone).

**Architecture:** A cookie (`fltHalkahId` + `fltMohalaId`) is the single source of truth. A static `FilterCookie` helper turns those two values into a set of in-scope `Mohala.Id`s (with graceful fallback for stale ids). Each page reads the cookie in `OnGetAsync` and filters its data before building the view. Filter changes are made in JS (write cookie → `location.reload()`), so scoping is server-side and consistent. Writes are never affected — every `OnPost*` still derives Mohala from session.

**Tech Stack:** ASP.NET Core 8 Razor Pages, MongoDB.Driver, Bootstrap 5, vanilla JS. New: xUnit test project for the one piece of pure logic.

## Global Constraints

- Target framework: **net8.0**, `Nullable` enabled, `ImplicitUsings` enabled.
- Cookie keys are exactly `fltHalkahId` and `fltMohalaId`; path `/`; ~30-day expiry; **not** HttpOnly (JS sets them); `SameSite=Lax`.
- Empty cookie value = "all". Precedence: valid Mohala id → that Mohala only; else valid Halkah id → all its Mohalas; else → no filter (show everything). A cookie id matching nothing falls through to the next level.
- No write handler (`OnPostAdd/Update/Delete/*Type`) may read the cookie. Writes keep deriving Mohala from **session** and keep their existing role guards.
- Filtering data lists: filter by `MohalaId` using the scope set; only apply when a filter is active (never drop records when no filter, to avoid hiding orphaned records).
- Model property names (verified): `HalkahGroup { Id, Name, Status }`, `Mohala { Id, HalkahId, HalkahName, Name, Type, Status }`, `Karkun/Amal/Azam { MohalaId, MohalaName }`.

---

### Task 1: Filter foundation — `FilterCookie` helper, unit tests, shared JS

**Files:**
- Create: `Helpers/FilterCookie.cs`
- Create: `../Halkah.Tests/Halkah.Tests.csproj`
- Create: `../Halkah.Tests/FilterCookieTests.cs`
- Modify: `../Halkah.sln` (add test project — via `dotnet sln add`)
- Modify: `wwwroot/js/site.js` (append cookie JS helpers)

**Interfaces:**
- Produces (C#, namespace `Halkah.Helpers`):
  - `const string FilterCookie.HalkahKey = "fltHalkahId"`, `FilterCookie.MohalaKey = "fltMohalaId"`
  - `(string HalkahId, string MohalaId) FilterCookie.Read(HttpRequest req)`
  - `HashSet<string>? FilterCookie.ActiveScope(string halkahId, string mohalaId, List<Mohala> allMohala)` — returns the in-scope `Mohala.Id` set, or **`null`** when no filter is effectively active. All page tasks consume this exact signature.
- Produces (JS, global in site.js): `setFilterCookie(name, value)`, `applyHalkahMohalaFilter(halkahId, mohalaId)`, `clearHalkahMohalaFilter()`. Dashboard + Karkun tasks consume these.

- [ ] **Step 1: Create the test project**

Run from `C:/Users/shujak/source/repos/Halkah`:
```bash
dotnet new xunit -n Halkah.Tests -o Halkah.Tests
dotnet sln Halkah.sln add Halkah.Tests/Halkah.Tests.csproj
dotnet add Halkah.Tests/Halkah.Tests.csproj reference Halkah/Halkah.csproj
```
Expected: three "successful" messages; `Halkah.Tests` now in the solution.

- [ ] **Step 2: Write the failing test**

Create `Halkah.Tests/FilterCookieTests.cs`:
```csharp
using Halkah.Helpers;
using Halkah.Models;
using Xunit;

namespace Halkah.Tests;

public class FilterCookieTests
{
    private static List<Mohala> Sample() => new()
    {
        new Mohala { Id = "m1", HalkahId = "h1", Name = "Mohala 1" },
        new Mohala { Id = "m2", HalkahId = "h1", Name = "Mohala 2" },
        new Mohala { Id = "m3", HalkahId = "h2", Name = "Mohala 3" },
    };

    [Fact]
    public void NoSelection_ReturnsNull()
    {
        Assert.Null(FilterCookie.ActiveScope("", "", Sample()));
    }

    [Fact]
    public void ValidMohala_ReturnsThatMohalaOnly()
    {
        var scope = FilterCookie.ActiveScope("h1", "m2", Sample());
        Assert.NotNull(scope);
        Assert.Equal(new HashSet<string> { "m2" }, scope);
    }

    [Fact]
    public void HalkahOnly_ReturnsAllItsMohalas()
    {
        var scope = FilterCookie.ActiveScope("h1", "", Sample());
        Assert.Equal(new HashSet<string> { "m1", "m2" }, scope);
    }

    [Fact]
    public void StaleMohalaId_FallsBackToHalkahScope()
    {
        var scope = FilterCookie.ActiveScope("h1", "does-not-exist", Sample());
        Assert.Equal(new HashSet<string> { "m1", "m2" }, scope);
    }

    [Fact]
    public void StaleHalkahAndMohala_ReturnsNull()
    {
        Assert.Null(FilterCookie.ActiveScope("nope", "nope", Sample()));
    }
}
```

- [ ] **Step 3: Run the test to verify it fails**

Run: `dotnet test Halkah.Tests/Halkah.Tests.csproj`
Expected: FAIL — compile error, `FilterCookie` does not exist.

- [ ] **Step 4: Implement `FilterCookie`**

Create `Halkah/Helpers/FilterCookie.cs`:
```csharp
using Halkah.Models;
using Microsoft.AspNetCore.Http;

namespace Halkah.Helpers;

/// <summary>
/// Reads the global Halkah/Mohala view filter from cookies and turns the
/// selection into the set of in-scope Mohala ids. Used for DISPLAY only —
/// never for authorizing writes.
/// </summary>
public static class FilterCookie
{
    public const string HalkahKey = "fltHalkahId";
    public const string MohalaKey = "fltMohalaId";

    /// <summary>Raw cookie values ("" when absent).</summary>
    public static (string HalkahId, string MohalaId) Read(HttpRequest req)
        => (req.Cookies[HalkahKey] ?? "", req.Cookies[MohalaKey] ?? "");

    /// <summary>
    /// The set of Mohala ids in scope, or null when no filter is effectively
    /// active. Precedence: valid Mohala id → that one; else valid Halkah id →
    /// all its Mohalas; else null. Stale ids fall through to the next level.
    /// </summary>
    public static HashSet<string>? ActiveScope(string halkahId, string mohalaId, List<Mohala> allMohala)
    {
        if (!string.IsNullOrEmpty(mohalaId) && allMohala.Any(m => m.Id == mohalaId))
            return new HashSet<string> { mohalaId };

        if (!string.IsNullOrEmpty(halkahId))
        {
            var ids = allMohala.Where(m => m.HalkahId == halkahId)
                               .Select(m => m.Id!)
                               .ToHashSet();
            if (ids.Count > 0) return ids;
        }

        return null;
    }
}
```

- [ ] **Step 5: Run the test to verify it passes**

Run: `dotnet test Halkah.Tests/Halkah.Tests.csproj`
Expected: PASS — 5 passed.

- [ ] **Step 6: Append the shared JS helpers**

Add to the end of `Halkah/wwwroot/js/site.js`:
```javascript
// ── Global Halkah/Mohala view filter (cookie-backed) ──────────────
function setFilterCookie(name, value) {
    var d = new Date();
    d.setTime(d.getTime() + 30 * 24 * 60 * 60 * 1000); // 30 days
    document.cookie = name + '=' + encodeURIComponent(value || '') +
        ';expires=' + d.toUTCString() + ';path=/;SameSite=Lax';
}
function applyHalkahMohalaFilter(halkahId, mohalaId) {
    setFilterCookie('fltHalkahId', halkahId || '');
    setFilterCookie('fltMohalaId', mohalaId || '');
    location.reload();
}
function clearHalkahMohalaFilter() {
    applyHalkahMohalaFilter('', '');
}
```

- [ ] **Step 7: Build and commit**

Run: `dotnet build Halkah/Halkah.csproj`
Expected: Build succeeded.
```bash
git add Halkah/Helpers/FilterCookie.cs Halkah.Tests/ Halkah.sln Halkah/wwwroot/js/site.js
git commit -m "feat: add FilterCookie helper, tests, and shared filter JS"
```

---

### Task 2: Dashboard filter dropdowns + scoped counts/charts

**Files:**
- Modify: `Pages/Index.cshtml.cs`
- Modify: `Pages/Index.cshtml`

**Interfaces:**
- Consumes: `FilterCookie.Read`, `FilterCookie.ActiveScope` (Task 1); JS `applyHalkahMohalaFilter`, `clearHalkahMohalaFilter` (Task 1).
- Produces: new `IndexModel` properties `HalkahList`, `MohalaList`, `SelectedHalkahId`, `SelectedMohalaId`, `SelectedHalkahName`, `SelectedMohalaName`, `FilterActive`.

- [ ] **Step 1: Add filter properties and scoping to `Index.cshtml.cs`**

In `Pages/Index.cshtml.cs`, add `using Halkah.Helpers;` and `using Halkah.Models;` at the top (alongside the existing usings), and add these properties to the class (near the other `public ... { get; set; }` lines):
```csharp
public List<Halkah.Models.HalkahGroup> HalkahList { get; set; } = new();
public List<Halkah.Models.Mohala> MohalaList { get; set; } = new();
public string SelectedHalkahId { get; set; } = "";
public string SelectedMohalaId { get; set; } = "";
public string SelectedHalkahName { get; set; } = "";
public string SelectedMohalaName { get; set; } = "";
public bool FilterActive { get; set; }
```

- [ ] **Step 2: Apply the filter before counts are computed**

In `OnGetAsync`, the five lists are loaded around lines 47–51 (`halkahList`, `mohalaList`, `karkunList`, `amalList`, `azamList`). Immediately **after** those five `var ... = await ...` lines and **before** `HalkahCount = halkahList.Count;`, insert:
```csharp
            // ── Global Halkah/Mohala view filter ──────────────────
            HalkahList = halkahList;   // full lists for the dropdowns
            MohalaList = mohalaList;
            (SelectedHalkahId, SelectedMohalaId) = FilterCookie.Read(Request);
            var scope = FilterCookie.ActiveScope(SelectedHalkahId, SelectedMohalaId, mohalaList);
            if (scope != null)
            {
                FilterActive = true;
                karkunList = karkunList.Where(k => scope.Contains(k.MohalaId)).ToList();
                amalList   = amalList.Where(a => scope.Contains(a.MohalaId)).ToList();
                azamList   = azamList.Where(a => scope.Contains(a.MohalaId)).ToList();
                mohalaList = mohalaList.Where(m => scope.Contains(m.Id!)).ToList();
                SelectedHalkahName = halkahList.FirstOrDefault(h => h.Id == SelectedHalkahId)?.Name ?? "";
                SelectedMohalaName = MohalaList.FirstOrDefault(m => m.Id == SelectedMohalaId)?.Name ?? "";
            }
```
Then change the `HalkahCount` assignment (currently `HalkahCount = halkahList.Count;`) to:
```csharp
            HalkahCount = string.IsNullOrEmpty(SelectedHalkahId) ? halkahList.Count : 1;
```
Leave `MohalaCount = mohalaList.Count;` and the other counts unchanged — `mohalaList`, `karkunList`, `amalList`, `azamList` are now the filtered locals, so every count and chart below scopes automatically.

- [ ] **Step 3: Verify it builds**

Run: `dotnet build Halkah/Halkah.csproj`
Expected: Build succeeded.

- [ ] **Step 4: Add the dropdowns to `Index.cshtml`**

In `Pages/Index.cshtml`, immediately after the `welcome-banner` `</div>` (line 14) and before `<!-- Stat Cards -->`, insert:
```html
<!-- Global Halkah/Mohala filter -->
<div class="content-card mb-4" style="padding:0">
    <div class="filter-bar">
        <span class="filter-label"><i class="bi bi-funnel me-1"></i>Filter</span>
        <select id="dfHalkah" class="form-select form-select-sm" style="max-width:200px" onchange="onDashHalkahChange()">
            <option value="">All Halkah</option>
            @foreach (var h in Model.HalkahList)
            {
                <option value="@h.Id" selected="@(h.Id == Model.SelectedHalkahId)">@h.Name</option>
            }
        </select>
        <select id="dfMohala" class="form-select form-select-sm" style="max-width:220px" onchange="onDashMohalaChange()">
            <option value="">All Mohala</option>
        </select>
        @if (Model.FilterActive)
        {
            <span class="badge bg-success bg-opacity-10 text-success border border-success border-opacity-25">
                Showing:
                @(string.IsNullOrEmpty(Model.SelectedHalkahName) ? "All Halkah" : Model.SelectedHalkahName)@(string.IsNullOrEmpty(Model.SelectedMohalaName) ? "" : " · " + Model.SelectedMohalaName)
            </span>
            <button type="button" class="btn btn-outline-secondary btn-sm" onclick="clearHalkahMohalaFilter()">
                <i class="bi bi-x-lg me-1"></i>Clear
            </button>
        }
    </div>
</div>
```

- [ ] **Step 5: Add the dropdown JS to `Index.cshtml`**

Inside the existing `@section Scripts { ... }` block, right after the opening `<script>` (line 91, before the `const g800 = ...` line), insert:
```javascript
// ── Dashboard Halkah/Mohala filter ─────────────────────────
const dashMohalaData = @Html.Raw(System.Text.Json.JsonSerializer.Serialize(
    Model.MohalaList.Select(m => new { id = m.Id, halkahId = m.HalkahId, name = m.Name })));
const dashSelMohala = '@Model.SelectedMohalaId';
function fillDashMohala() {
    const hk = document.getElementById('dfHalkah').value;
    const sel = document.getElementById('dfMohala');
    const filtered = hk ? dashMohalaData.filter(m => m.halkahId === hk) : dashMohalaData;
    sel.innerHTML = '<option value="">All Mohala</option>';
    filtered.forEach(m => {
        const o = document.createElement('option');
        o.value = m.id; o.textContent = m.name;
        if (m.id === dashSelMohala) o.selected = true;
        sel.appendChild(o);
    });
}
function onDashHalkahChange() {
    // Changing Halkah clears the Mohala selection
    applyHalkahMohalaFilter(document.getElementById('dfHalkah').value, '');
}
function onDashMohalaChange() {
    applyHalkahMohalaFilter(document.getElementById('dfHalkah').value,
                            document.getElementById('dfMohala').value);
}
document.addEventListener('DOMContentLoaded', fillDashMohala);
```

- [ ] **Step 6: Build, run, and manually verify**

Run: `dotnet build Halkah/Halkah.csproj` → Build succeeded.
Then `dotnet run --project Halkah` and in a browser at the dashboard:
- Pick a Halkah → page reloads, stat cards + "Karkun per Mohala"/"Karkun by …" charts shrink to that Halkah; the Mohala dropdown now lists only that Halkah's mohalas; a green "Showing: …" badge + Clear button appear.
- Pick a Mohala → counts/charts scope to that one Mohala; badge shows "Halkah · Mohala".
- Click Clear → returns to all data; badge/Clear disappear.
- Reload the page manually → selection persists (cookie).

- [ ] **Step 7: Commit**
```bash
git add Halkah/Pages/Index.cshtml Halkah/Pages/Index.cshtml.cs
git commit -m "feat: dashboard Halkah/Mohala filter with scoped counts and charts"
```

---

### Task 3: Karkun — server-side scope + Mohala/Halkah dropdown for everyone

**Files:**
- Modify: `Pages/Manage/Karkun.cshtml.cs`
- Modify: `Pages/Manage/Karkun.cshtml`

**Interfaces:**
- Consumes: `FilterCookie.Read`, `FilterCookie.ActiveScope`; JS `applyHalkahMohalaFilter`; the page's existing `allMohalaData` array (`{id, halkahId, name}`).
- Produces: `KarkunModel.SelectedHalkahId`, `KarkunModel.SelectedMohalaId`.

- [ ] **Step 1: Scope `Items` in `Karkun.cshtml.cs`**

Add `using Halkah.Helpers;` at the top. Add two properties near `UserHalkahId`:
```csharp
    public string SelectedHalkahId { get; set; } = "";
    public string SelectedMohalaId { get; set; } = "";
```
In `OnGetAsync`, after `Items = allItems;` (line 39), replace that line with:
```csharp
            (SelectedHalkahId, SelectedMohalaId) = FilterCookie.Read(Request);
            var scope = FilterCookie.ActiveScope(SelectedHalkahId, SelectedMohalaId, MohalaList);
            Items = scope != null
                ? allItems.Where(k => scope.Contains(k.MohalaId)).ToList()
                : allItems;
```

- [ ] **Step 2: Build**

Run: `dotnet build Halkah/Halkah.csproj`
Expected: Build succeeded.

- [ ] **Step 3: Un-gate and rewire the Halkah/Mohala selects in `Karkun.cshtml`**

Replace the whole admin-only block (currently lines 27–43, the `@if (isAdmin) { <select id="fHalkah"...> ... <select id="fMohala"...> }`) with this **non-gated** version:
```html
        <select id="fHalkah" class="form-select form-select-sm" style="max-width:160px" onchange="onKarkunHalkahChange()">
            <option value="">All Halkah</option>
            @foreach (var h in Model.HalkahList)
            {
                <option value="@h.Id" selected="@(h.Id == Model.SelectedHalkahId)">@h.Name</option>
            }
        </select>
        <select id="fMohala" class="form-select form-select-sm" style="max-width:170px" onchange="onKarkunMohalaChange()">
            <option value="">All Mohala</option>
        </select>
```
(The `fRole` select stays wrapped in its own `@if (isAdmin)` block — leave it unchanged.)

- [ ] **Step 4: Rewire the Karkun JS**

In the `@section Scripts` block of `Karkun.cshtml`:

(a) After the existing `const userHalkahId = '@Model.UserHalkahId';` line, add:
```javascript
const karkunSelMohala = '@Model.SelectedMohalaId';
function fillKarkunMohala() {
    const hk = document.getElementById('fHalkah')?.value ?? '';
    const sel = document.getElementById('fMohala');
    if (!sel) return;
    const filtered = hk ? allMohalaData.filter(m => m.halkahId === hk) : allMohalaData;
    sel.innerHTML = '<option value="">All Mohala</option>';
    filtered.forEach(m => {
        const o = document.createElement('option');
        o.value = m.id; o.textContent = m.name;
        if (m.id === karkunSelMohala) o.selected = true;
        sel.appendChild(o);
    });
}
function onKarkunHalkahChange() {
    applyHalkahMohalaFilter(document.getElementById('fHalkah').value, '');
}
function onKarkunMohalaChange() {
    applyHalkahMohalaFilter(document.getElementById('fHalkah').value,
                            document.getElementById('fMohala').value);
}
```

(b) In `applyFilter()`, remove the Halkah/Mohala client-side handling. Delete these two lines near the top of the function:
```javascript
    const halkah     = document.getElementById('fHalkah')?.value ?? '';
    const mohala     = document.getElementById('fMohala')?.value.toLowerCase() ?? '';
```
and delete `const rowHalkahId   = row.dataset.hid ?? '';` inside the `rows.forEach`, and remove the two matching clauses from the `show` expression so it reads:
```javascript
        const show = (!search     || rowName.includes(search))
                  && (!category   || rowCategory   === category)
                  && (!pengalaman || rowPengalaman === pengalaman)
                  && (!role       || rowRole       === role)
                  && (!status     || rowStatus     === status);
```

(c) Replace the `DOMContentLoaded` handler at the bottom (currently pre-selects `fHalkah` from `userHalkahId`) with:
```javascript
document.addEventListener('DOMContentLoaded', () => {
    fillKarkunMohala();
    applyFilter();
});
```

- [ ] **Step 5: Build, run, and manually verify**

Run: `dotnet build Halkah/Halkah.csproj` → Build succeeded. Then `dotnet run --project Halkah`, open **Karkun** as a guest (logged out):
- The Halkah and Mohala dropdowns are now visible (previously admin-only).
- If a filter was set on the Dashboard, Karkun opens pre-scoped, with the dropdowns pre-selected.
- Change Mohala → page reloads scoped to that Mohala; go to Dashboard → same filter is reflected (cookie shared).
- Set Halkah=All Halkah → all rows return.
- Narrow the browser to phone width (~380px) → the filter bar wraps and the Mohala dropdown is usable.
- The other filters (search, category, pengalaman, status) still work on the visible rows.

- [ ] **Step 6: Commit**
```bash
git add Halkah/Pages/Manage/Karkun.cshtml Halkah/Pages/Manage/Karkun.cshtml.cs
git commit -m "feat: Karkun cookie-backed Halkah/Mohala filter visible to everyone"
```

---

### Task 4: Azam — server-side scope

**Files:**
- Modify: `Pages/Manage/Azam.cshtml.cs`

**Interfaces:**
- Consumes: `FilterCookie.Read`, `FilterCookie.ActiveScope`.
- Produces: nothing new (Azam silently obeys the cookie; no in-page filter UI).

- [ ] **Step 1: Scope `Items` in `Azam.cshtml.cs`**

Add `using Halkah.Helpers;` at the top. In `OnGetAsync`, after `Items = await _db.GetAllAzamAsync();` (line 39), append:
```csharp
            var (fH, fM) = FilterCookie.Read(Request);
            var scope = FilterCookie.ActiveScope(fH, fM, MohalaList);
            if (scope != null)
                Items = Items.Where(a => scope.Contains(a.MohalaId)).ToList();
```
Note: `MohalaList` and `KarkunList` stay full (the Add modal needs the complete lists); only `Items` is scoped.

- [ ] **Step 2: Build, run, and manually verify**

Run: `dotnet build Halkah/Halkah.csproj` → Build succeeded. With a Dashboard filter active, open **Azam**: the table shows only Azam rows for the in-scope Mohala(s). Clear the filter (from Dashboard) → all Azam rows return.

- [ ] **Step 3: Commit**
```bash
git add Halkah/Pages/Manage/Azam.cshtml.cs
git commit -m "feat: Azam obeys global Halkah/Mohala cookie filter"
```

---

### Task 5: Amal — seed filter default from cookie

**Files:**
- Modify: `Pages/Manage/Amal.cshtml.cs`
- Modify: `Pages/Manage/Amal.cshtml`

**Interfaces:**
- Consumes: `FilterCookie.Read`; JS `setFilterCookie`.
- Produces: nothing new; reuses existing `FilterHalkahId` flow.

- [ ] **Step 1: Seed `FilterHalkahId`/Mohala scope from cookie in `Amal.cshtml.cs`**

Add `using Halkah.Helpers;` at the top. Replace the Halkah-default block (currently lines 60–70, from the `// Non-admin is always locked...` comment through the `// Admin explicitly chose...` comment) with:
```csharp
            // Halkah default: explicit query wins; else the global cookie;
            // else a logged-in non-admin defaults to their own Halkah.
            var (ckHalkahId, ckMohalaId) = FilterCookie.Read(Request);
            if (Request.Query.ContainsKey("FilterHalkahId"))
            {
                // Respect the explicit choice (empty string = All Halkah)
            }
            else if (!string.IsNullOrEmpty(ckHalkahId))
            {
                FilterHalkahId = ckHalkahId;
            }
            else if (!IsAdmin && !string.IsNullOrEmpty(UserHalkahId))
            {
                FilterHalkahId = UserHalkahId;
            }
```
Then, where `MohalaList = filteredMohala;` is assigned (currently line 78), replace it with a version that also honors a single-Mohala cookie:
```csharp
            // If the cookie pins a single Mohala within scope, narrow to it
            if (!string.IsNullOrEmpty(ckMohalaId) && filteredMohala.Any(m => m.Id == ckMohalaId))
                filteredMohala = filteredMohala.Where(m => m.Id == ckMohalaId).ToList();

            MohalaList = filteredMohala;
```

- [ ] **Step 2: Build**

Run: `dotnet build Halkah/Halkah.csproj`
Expected: Build succeeded.

- [ ] **Step 3: Propagate the admin Halkah dropdown to the cookie, and show the effective Halkah to guests**

In `Amal.cshtml`:

(a) The admin Halkah `<select id="filterHalkah" ... onchange="navigateFilter()">` (line 106) — change its onchange to also write the cookie:
```html
                        onchange="setFilterCookie('fltHalkahId', this.value); setFilterCookie('fltMohalaId', ''); navigateFilter()">
```

(b) The non-admin readonly branch (lines 123–125) currently shows the *user's* Halkah. Replace those three lines so it reflects the effective filter (cookie-seeded):
```html
                    var effHalkah = Model.HalkahList.FirstOrDefault(h => h.Id == Model.FilterHalkahId);
                    <input class="form-control form-control-sm" style="max-width:180px;background:var(--g50);font-weight:600"
                        value="@(effHalkah?.Name ?? "All Halkah")" readonly />
```

- [ ] **Step 4: Build, run, and manually verify**

Run: `dotnet build Halkah/Halkah.csproj` → Build succeeded. Then `dotnet run --project Halkah`:
- As a guest, set Halkah (and optionally Mohala) on the Dashboard, then open **Amal**: the week grid shows only the in-scope Mohala(s); the readonly Halkah box shows the cookie's Halkah name (or "All Halkah").
- As Admin, change the Amal Halkah dropdown → grid updates AND the Dashboard reflects the same Halkah afterward (cookie updated).
- Clear the filter on the Dashboard → Amal shows all mohalas again.
- Add a record as a logged-in user → still saves to the user's **session** Mohala (unchanged).

- [ ] **Step 5: Commit**
```bash
git add Halkah/Pages/Manage/Amal.cshtml Halkah/Pages/Manage/Amal.cshtml.cs
git commit -m "feat: Amal seeds Halkah/Mohala filter from global cookie"
```

---

### Task 6: Report — seed filter default from cookie

**Files:**
- Modify: `Pages/Manage/Report.cshtml.cs`
- Modify: `Pages/Manage/Report.cshtml`

**Interfaces:**
- Consumes: `FilterCookie.Read`; JS `setFilterCookie`.
- Produces: nothing new; reuses existing `FilterHalkahId` / `FilterMohalaId` flow.

- [ ] **Step 1: Seed from cookie in `Report.cshtml.cs`**

Add `using Halkah.Helpers;` at the top. In `LoadDataAsync`, immediately after the month/year defaulting block (after `if (FilterYear == 0) FilterYear = now.Year;`, ~line 65) and **before** `HalkahList = await _db.GetAllHalkahAsync();`, insert:
```csharp
        // Seed Halkah/Mohala from the global cookie when not given explicitly
        var (ckHalkahId, ckMohalaId) = FilterCookie.Read(Request);
        if (!Request.Query.ContainsKey("FilterHalkahId") && !string.IsNullOrEmpty(ckHalkahId))
            FilterHalkahId = ckHalkahId;
        if (!Request.Query.ContainsKey("FilterMohalaId") && !string.IsNullOrEmpty(ckMohalaId))
            FilterMohalaId = ckMohalaId;
```
(The existing lines below already filter `MohalaList` by `FilterHalkahId` and resolve `SelectedMohala` from `FilterMohalaId`, so no further changes to the load logic are needed. If the seeded `FilterMohalaId` is not within the seeded Halkah, `SelectedMohala` resolves to null and the report treats it as "Semua Mohala" — acceptable.)

- [ ] **Step 2: Build**

Run: `dotnet build Halkah/Halkah.csproj`
Expected: Build succeeded.

- [ ] **Step 3: Propagate Report's dropdowns to the cookie**

In `Report.cshtml`, update the two filter JS functions (bottom `@section Scripts`) so changing them also writes the cookie:

In `applyFilter(param, val)`, add at the top of the function body:
```javascript
    if (param === 'mohala') setFilterCookie('fltMohalaId', val);
```
In `applyHalkahFilter(val)`, add at the top of the function body:
```javascript
    setFilterCookie('fltHalkahId', val);
    setFilterCookie('fltMohalaId', '');
```

- [ ] **Step 4: Build, run, and manually verify**

Run: `dotnet build Halkah/Halkah.csproj` → Build succeeded. Then `dotnet run --project Halkah`:
- Set Halkah + Mohala on the Dashboard, then open **Report** (Laporan Mingguan): it opens pre-scoped to that Halkah/Mohala; the summary counts and week grid reflect it; Export Excel carries the same scope.
- Change Report's own Halkah/Mohala dropdowns → report updates AND the Dashboard reflects the same selection afterward.
- Clear on the Dashboard → Report defaults to "Semua" again.

- [ ] **Step 5: Commit**
```bash
git add Halkah/Pages/Manage/Report.cshtml Halkah/Pages/Manage/Report.cshtml.cs
git commit -m "feat: Report seeds Halkah/Mohala filter from global cookie"
```

---

## Final verification (after all tasks)

- [ ] Run `dotnet test Halkah.Tests/Halkah.Tests.csproj` → 5 passed.
- [ ] Run `dotnet build Halkah/Halkah.csproj` → Build succeeded, no warnings introduced.
- [ ] End-to-end as a guest: set a Halkah+Mohala on the Dashboard; walk Karkun → Amal → Azam → Report and confirm each is scoped identically; Clear and confirm all return to full data.
- [ ] Log in as a User: confirm the view is scoped by the cookie but Add/Edit still targets the session Mohala (writes unaffected).
- [ ] Delete the cookies in devtools mid-session and reload each page → no errors, everything shows full data (stale/absent cookie handled).

## Notes for the implementer

- `selected="@(bool)"` in Razor renders `selected="selected"` when true and omits the attribute when false — this is the intended pattern for pre-selecting options.
- Line numbers reference the files as they exist at plan time; if they've drifted, match on the quoted code instead.
- Do not add any cookie reads to `OnPost*` handlers — the filter is display-only by design.
