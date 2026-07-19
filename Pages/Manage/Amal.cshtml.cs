using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;
using Halkah.Helpers;
using System.Globalization;

namespace Halkah.Pages.Manage;

public class AmalModel : PageModel
{
    private readonly MongoDbService _db;
    public List<Amal> Items { get; set; } = new();
    public List<Mohala> MohalaList { get; set; } = new();
    public List<AmalType> AmalTypeList { get; set; } = new();
    public Dictionary<string, List<Amal>> MohalaFillStatus { get; set; } = new();
    public Dictionary<string, List<Amal>> PrevMohalaFillStatus { get; set; } = new();
    public HashSet<string> FilledCombinations { get; set; } = new(); // "mohalaId_year_week"

    [BindProperty] public Amal Form { get; set; } = new();
    [BindProperty] public AmalType TypeForm { get; set; } = new();
    [BindProperty(SupportsGet = true)] public int FilterYear { get; set; }
    [BindProperty(SupportsGet = true)] public int FilterWeek { get; set; }
    [BindProperty(SupportsGet = true)] public string ActiveTab { get; set; } = "records";
    [TempData] public string? ErrorMessage { get; set; }
    [TempData] public string? SuccessMessage { get; set; }

    // Batch-add fields
    [BindProperty] public int SelectedYear { get; set; }
    [BindProperty] public int SelectedWeek { get; set; }
    [BindProperty] public Dictionary<string, string> AmalValues { get; set; } = new();

    public bool IsAdmin { get; set; } = false;
    public string UserMohalaId { get; set; } = "";
    public string UserHalkahId { get; set; } = "";
    public List<HalkahGroup> HalkahList { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string FilterHalkahId { get; set; } = "";

    public AmalModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";
        IsAdmin = role == "Admin";
        UserMohalaId = HttpContext.Session.GetString("MohalaId") ?? "";

        try
        {
            var now = DateTime.UtcNow;
            if (FilterYear == 0) FilterYear = ISOWeek.GetYear(now);
            if (FilterWeek == 0) FilterWeek = ISOWeek.GetWeekOfYear(now);

            var allMohala = await _db.GetAllMohalaAsync();
            AmalTypeList = await _db.GetAllAmalTypeAsync();
            HalkahList = await _db.GetAllHalkahAsync();

            // Derive the user's Halkah from their Mohala
            var userMohala = allMohala.FirstOrDefault(m => m.Id == UserMohalaId);
            UserHalkahId = userMohala?.HalkahId ?? "";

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

            // Filter Mohala by selected Halkah (if any)
            var filteredMohala = string.IsNullOrEmpty(FilterHalkahId)
                ? allMohala
                : allMohala.Where(m => m.HalkahId == FilterHalkahId).ToList();

            // If the cookie pins a single Mohala within scope, narrow to it
            if (!string.IsNullOrEmpty(ckMohalaId) && filteredMohala.Any(m => m.Id == ckMohalaId))
                filteredMohala = filteredMohala.Where(m => m.Id == ckMohalaId).ToList();

            // Everyone sees all Mohala in the selected Halkah
            MohalaList = filteredMohala;

            var allItems = await _db.GetAllAmalAsync();
            Items = allItems.Where(a =>
                ISOWeek.GetYear(DateTime.SpecifyKind(a.WeekDate, DateTimeKind.Utc))       == FilterYear &&
                ISOWeek.GetWeekOfYear(DateTime.SpecifyKind(a.WeekDate, DateTimeKind.Utc)) == FilterWeek
            ).ToList();

            MohalaFillStatus = Items
                .GroupBy(a => a.MohalaId)
                .ToDictionary(g => g.Key, g => g.ToList());

            FilledCombinations = new HashSet<string>(allItems.Select(a => {
                var d = DateTime.SpecifyKind(a.WeekDate, DateTimeKind.Utc);
                return $"{a.MohalaId}_{ISOWeek.GetYear(d)}_{ISOWeek.GetWeekOfYear(d)}";
            }));

            // Previous week records for reference
            int prevYear = FilterYear, prevWeek = FilterWeek - 1;
            if (prevWeek < 1) { prevYear--; prevWeek = ISOWeek.GetWeeksInYear(prevYear); }
            var prevItems = allItems.Where(a =>
                ISOWeek.GetYear(DateTime.SpecifyKind(a.WeekDate, DateTimeKind.Utc))       == prevYear &&
                ISOWeek.GetWeekOfYear(DateTime.SpecifyKind(a.WeekDate, DateTimeKind.Utc)) == prevWeek
            ).ToList();
            PrevMohalaFillStatus = prevItems
                .GroupBy(a => a.MohalaId)
                .ToDictionary(g => g.Key, g => g.ToList());
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return Page();
    }

    // ── Amal Record handlers ──────────────────────────────────────
    public async Task<IActionResult> OnPostAddAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage();

        var role = HttpContext.Session.GetString("Role") ?? "";
        var mohalaId = HttpContext.Session.GetString("MohalaId") ?? "";

        // Fallback: if JS selects failed to submit, use the filter values from hidden inputs
        if (SelectedYear == 0) SelectedYear = FilterYear;
        if (SelectedWeek == 0) SelectedWeek = FilterWeek;

        // Final fallback to current week
        var now = DateTime.UtcNow;
        if (SelectedYear == 0) SelectedYear = ISOWeek.GetYear(now);
        if (SelectedWeek == 0) SelectedWeek = ISOWeek.GetWeekOfYear(now);

        try
        {
            // Non-admin can only add to their own Mohala
            if (role != "Admin")
            {
                Form.MohalaId   = mohalaId;
                Form.MohalaName = HttpContext.Session.GetString("MohalaName") ?? "";
            }

            if (string.IsNullOrEmpty(Form.MohalaId))
            {
                ErrorMessage = "Please select a Mohala before saving.";
                return RedirectToPage(new { FilterYear = SelectedYear, FilterWeek = SelectedWeek, FilterHalkahId, ActiveTab = "records" });
            }

            var weekDate = DateTime.SpecifyKind(
                ISOWeek.ToDateTime(SelectedYear, SelectedWeek, DayOfWeek.Monday),
                DateTimeKind.Utc);
            var allTypes = await _db.GetAllAmalTypeAsync();
            int saved = 0;
            foreach (var (typeId, value) in AmalValues)
            {
                if (string.IsNullOrWhiteSpace(value)) continue;
                var type = allTypes.FirstOrDefault(t => t.Id == typeId);
                if (type == null) continue;
                await _db.AddAmalAsync(new Amal
                {
                    MohalaId     = Form.MohalaId,
                    MohalaName   = Form.MohalaName,
                    AmalTypeId   = typeId,
                    AmalTypeName = type.Name,
                    WeekDate     = weekDate,
                    Value        = value,
                    Status       = "Active",
                    PIC          = HttpContext.Session.GetString("UserName") ?? "",
                    CreateDate   = DateTime.UtcNow
                });
                saved++;
            }

            if (saved == 0)
                ErrorMessage = "Nothing saved — all values were blank. Please fill in at least one value.";
            else
                SuccessMessage = $"{saved} amal record(s) saved for Week {SelectedWeek}, {SelectedYear}.";
        }
        catch (Exception ex) { ErrorMessage = $"Error: {ex.Message}"; }
        return RedirectToPage(new { FilterYear = SelectedYear, FilterWeek = SelectedWeek, FilterHalkahId, ActiveTab = "records" });
    }

    public async Task<IActionResult> OnPostUpdateAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage();

        var role = HttpContext.Session.GetString("Role") ?? "";
        var mohalaId = HttpContext.Session.GetString("MohalaId") ?? "";

        try
        {
            // Non-admin can only edit records belonging to their Mohala
            if (role != "Admin" && Form.MohalaId != mohalaId)
            {
                ErrorMessage = "Access denied.";
                return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "records" });
            }
            Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
            await _db.UpdateAmalAsync(Form);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "records" });
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "records" });
        }
        try { await _db.DeleteAmalAsync(id); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "records" });
    }

    // ── AmalType handlers (Admin only) ────────────────────────────
    public async Task<IActionResult> OnPostAddTypeAsync()
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "records" });
        }
        try
        {
            TypeForm.CreateDate = DateTime.UtcNow;
            await _db.AddAmalTypeAsync(TypeForm);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "types" });
    }

    public async Task<IActionResult> OnPostUpdateTypeAsync()
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "records" });
        }
        try { await _db.UpdateAmalTypeAsync(TypeForm); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "types" });
    }

    public async Task<IActionResult> OnPostDeleteTypeAsync(string id)
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "records" });
        }
        try { await _db.DeleteAmalTypeAsync(id); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, FilterHalkahId, ActiveTab = "types" });
    }
}
