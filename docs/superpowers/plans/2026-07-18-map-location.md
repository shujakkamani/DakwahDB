# Google Maps Location (Mohala & Karkun) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let users store a pasted Google Maps link on each Mohala and Karkun, and show a 📍 button in the table Actions column (only when a link exists) that opens it in a new tab for anyone.

**Architecture:** Add a `Location` string to both models; add the input to each page's Add and Edit modals; render an http-guarded external link in the row's Actions cell outside the existing admin/login gate. No page-model (`.cshtml.cs`) changes — the existing Add/Update handlers already persist the whole `Form`.

**Tech Stack:** ASP.NET Core Razor Pages (.NET 8), MongoDB via MongoDbService, Bootstrap 5 + Bootstrap Icons.

## Global Constraints

- No automated test project exists (`Halkah.csproj` only). Do NOT scaffold tests. Verification = `dotnet build` succeeds with 0 errors. Run from repo root `C:\Users\shujak\source\repos\Halkah\Halkah`.
- If the app is running it locks `Halkah.exe` and the full build's copy step fails with MSB3021/MSB3027 (not a code error). If that happens, verify with a compile-only build: `dotnet build -t:Compile`. Expected: `Build succeeded`, 0 errors.
- Security: the location link is user-settable and shown to everyone (guests included). Render the row link ONLY when `Location` starts with `http://` or `https://`, and always use `target="_blank" rel="noopener noreferrer"`. This blocks `javascript:`/`data:` URLs and broken links.
- The edit modals use positional/data-attribute `setEdit(...)`; keep the argument (or dataset key) order consistent between each row's call site and the function.
- Do not change existing write rules or gating. The `Location` input lives inside the already-gated Add/Edit modals; only the row's 📍 link is ungated.

---

## File Structure

- `Models/Mohala.cs` — add `Location`.
- `Models/Karkun.cs` — add `Location`.
- `Pages/Manage/Mohala.cshtml` — add-modal input, edit-modal input, `setEdit` param + call-site arg, Actions-column link.
- `Pages/Manage/Karkun.cshtml` — add-modal input, edit-modal input, `data-location` attr + `setEdit` line, Actions-column link.

Task order matters: Task 1 (models) first, because the views reference `item.Location` (compile-time C#) which requires the property to exist.

---

## Task 1: Add `Location` to both models

**Files:**
- Modify: `Models/Mohala.cs`
- Modify: `Models/Karkun.cs`

**Interfaces:**
- Produces: `Mohala.Location` (string) and `Karkun.Location` (string), default `""`. Tasks 2 and 3 bind forms and rows to these.

- [ ] **Step 1: Add the property to Mohala**

In `Models/Mohala.cs`, add after the `Description` line (`public string Description { get; set; } = "";`):

```csharp
    public string Location { get; set; } = "";
```

- [ ] **Step 2: Add the property to Karkun**

In `Models/Karkun.cs`, add after the `Address` line (`public string Address { get; set; } = "";`):

```csharp
    public string Location { get; set; } = "";
```

- [ ] **Step 3: Build**

Run: `dotnet build` (or `dotnet build -t:Compile` if the app is running).
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add Models/Mohala.cs Models/Karkun.cs
git commit -m "Add Location field to Mohala and Karkun models"
```

---

## Task 2: Mohala — location input + row button

**Files:**
- Modify: `Pages/Manage/Mohala.cshtml`

**Interfaces:**
- Consumes: `Mohala.Location` from Task 1.

- [ ] **Step 1: Add the input to the Add modal**

In `Pages/Manage/Mohala.cshtml`, in the Add modal, immediately AFTER the Description input line:

```html
                <input asp-for="Form.Description" class="form-control mb-2" placeholder="Description" />
```

add:

```html
                <input asp-for="Form.Location" class="form-control mb-2" placeholder="Google Map Location (link)" />
```

- [ ] **Step 2: Add the input to the Edit modal**

In the Edit modal, immediately AFTER the description edit input line:

```html
                <input id="eDesc" name="Form.Description" class="form-control mb-2" placeholder="Description" />
```

add:

```html
                <input id="eLocation" name="Form.Location" class="form-control mb-2" placeholder="Google Map Location (link)" />
```

- [ ] **Step 3: Extend `setEdit` to accept and apply the location**

In the `<script>` block, change the `setEdit` signature and body. Replace:

```javascript
function setEdit(id, halkahId, halkahName, name, desc, type, status) {
    document.getElementById('eId').value = id;
    document.getElementById('eHalkahId').value = halkahId;
    document.getElementById('eHalkahName').value = halkahName;
    document.getElementById('eName').value = name;
    document.getElementById('eDesc').value = desc;
    document.getElementById('eType').value = type;
    document.getElementById('eStatus').value = status;
}
```

with:

```javascript
function setEdit(id, halkahId, halkahName, name, desc, type, status, location) {
    document.getElementById('eId').value = id;
    document.getElementById('eHalkahId').value = halkahId;
    document.getElementById('eHalkahName').value = halkahName;
    document.getElementById('eName').value = name;
    document.getElementById('eDesc').value = desc;
    document.getElementById('eType').value = type;
    document.getElementById('eStatus').value = status;
    document.getElementById('eLocation').value = location;
}
```

- [ ] **Step 4: Pass location from the row's edit button**

In the table row, the edit button calls `setEdit(...)`. Replace its `onclick` (the whole attribute):

```html
                                onclick="setEdit('@item.Id','@item.HalkahId','@Html.Raw((item.HalkahName ?? "").Replace("'","&#39;"))','@Html.Raw((item.Name ?? "").Replace("'","&#39;"))','@Html.Raw((item.Description ?? "").Replace("'","&#39;"))','@item.Type','@item.Status')"
```

with (adds the Location as the final argument):

```html
                                onclick="setEdit('@item.Id','@item.HalkahId','@Html.Raw((item.HalkahName ?? "").Replace("'","&#39;"))','@Html.Raw((item.Name ?? "").Replace("'","&#39;"))','@Html.Raw((item.Description ?? "").Replace("'","&#39;"))','@item.Type','@item.Status','@Html.Raw((item.Location ?? "").Replace("'","&#39;"))')"
```

- [ ] **Step 5: Add the 📍 link in the Actions cell (ungated)**

In the Actions `<td style="white-space:nowrap">`, immediately AFTER the opening `<td ...>` tag and BEFORE the `@if (isAdmin) {` line, add:

```html
                            @if (!string.IsNullOrWhiteSpace(item.Location) && (item.Location.StartsWith("http://") || item.Location.StartsWith("https://")))
                            {
                            <a href="@item.Location" target="_blank" rel="noopener noreferrer" class="btn btn-outline-secondary btn-sm" title="Open in Google Maps">
                                <i class="bi bi-geo-alt-fill"></i>
                            </a>
                            }
```

- [ ] **Step 6: Build**

Run: `dotnet build` (or `dotnet build -t:Compile` if the app is running).
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 7: Commit**

```bash
git add Pages/Manage/Mohala.cshtml
git commit -m "Mohala: Google Map location input and row link"
```

---

## Task 3: Karkun — location input + row button

**Files:**
- Modify: `Pages/Manage/Karkun.cshtml`

**Interfaces:**
- Consumes: `Karkun.Location` from Task 1.

- [ ] **Step 1: Add the input to the Add modal**

In `Pages/Manage/Karkun.cshtml`, in the Add modal, immediately AFTER the Address field block:

```html
                    <div class="col-md-6"><input asp-for="Form.Address" class="form-control" placeholder="Address" /></div>
```

add:

```html
                    <div class="col-12"><input asp-for="Form.Location" class="form-control" placeholder="Google Map Location (link)" /></div>
```

- [ ] **Step 2: Add the input to the Edit modal**

In the Edit modal, immediately AFTER the address edit field block:

```html
                    <div class="col-md-6"><input id="eAddr" name="Form.Address" class="form-control" placeholder="Address" /></div>
```

add:

```html
                    <div class="col-12"><input id="eLocation" name="Form.Location" class="form-control" placeholder="Google Map Location (link)" /></div>
```

- [ ] **Step 3: Add the `data-location` attribute to the row's edit button**

In the table row's edit `<button ... onclick="setEdit(this)" ...>`, add a new data attribute alongside the existing ones (e.g. immediately after the `data-addr="@item.Address"` line):

```html
                                    data-location="@item.Location"
```

- [ ] **Step 4: Apply the location in `setEdit(btn)`**

In the `setEdit(btn)` function, after the line:

```javascript
    document.getElementById('eAddr').value    = d.addr;
```

add:

```javascript
    document.getElementById('eLocation').value = d.location;
```

(`d.location` reads the `data-location` attribute added in Step 3.)

- [ ] **Step 5: Add the 📍 link in the Actions cell (ungated)**

In the Actions `<td style="white-space:nowrap">`, immediately AFTER the opening `<td ...>` tag and BEFORE the `@if (isAdmin)` line, add:

```html
                            @if (!string.IsNullOrWhiteSpace(item.Location) && (item.Location.StartsWith("http://") || item.Location.StartsWith("https://")))
                            {
                            <a href="@item.Location" target="_blank" rel="noopener noreferrer" class="btn btn-outline-secondary btn-sm" title="Open in Google Maps">
                                <i class="bi bi-geo-alt-fill"></i>
                            </a>
                            }
```

- [ ] **Step 6: Build**

Run: `dotnet build` (or `dotnet build -t:Compile` if the app is running).
Expected: `Build succeeded`, 0 errors.

- [ ] **Step 7: Commit**

```bash
git add Pages/Manage/Karkun.cshtml
git commit -m "Karkun: Google Map location input and row link"
```

---

## Task 4: Manual verification

**Files:** none (verification only).

- [ ] **Step 1: Run the app**

Run: `dotnet run` from repo root. Open the printed URL, log in as Admin.

- [ ] **Step 2: Mohala**

Add or edit a Mohala; paste a Google Maps link (e.g. `https://maps.app.goo.gl/abc`) into "Google Map Location (link)"; save. Confirm the row shows a 📍 button in the Actions column and clicking it opens the link in a new tab. Edit the same record and confirm the input is pre-filled.

- [ ] **Step 3: Karkun**

Same as Step 2 for a Karkun record.

- [ ] **Step 4: Empty + guest**

Confirm a record with no location shows no 📍 button. Log out; confirm as a guest the 📍 button is still visible and works, while Add/Edit/Delete remain hidden.

- [ ] **Step 5: Junk input guard**

Edit a record and set the location to plain text like `not a url` (no `http`); save. Confirm NO 📍 button renders for that row (the http-guard suppresses it).

---

## Self-Review Notes

- **Spec coverage:** model fields (Task 1), add+edit inputs on both pages (Tasks 2–3), row button in Actions column (Tasks 2–3), no handler changes (persist via existing Form save — confirmed: Mohala Add/Update save whole Form; Karkun Add saves Form, Update copies Form preserving only Username/PasswordHash). All spec sections map to a task.
- **Security:** the http-guard (Global Constraints + Steps) prevents `javascript:`/`data:` URLs on the now-public, user-settable link — stronger than the spec's minimum and worth keeping.
- **Naming consistency:** view input ids `eLocation`, form field `Form.Location`, dataset key `data-location`→`d.location`, model prop `Location` used consistently across tasks.
