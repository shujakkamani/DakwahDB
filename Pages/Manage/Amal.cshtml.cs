using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;
using System.Globalization;

namespace Halkah.Pages.Manage;

public class AmalModel : PageModel
{
    private readonly MongoDbService _db;
    public List<Amal> Items { get; set; } = new();
    public List<Mohala> MohalaList { get; set; } = new();
    public List<AmalType> AmalTypeList { get; set; } = new();
    public Dictionary<string, List<Amal>> MohalaFillStatus { get; set; } = new();

    [BindProperty] public Amal Form { get; set; } = new();
    [BindProperty] public AmalType TypeForm { get; set; } = new();
    [BindProperty(SupportsGet = true)] public int FilterYear { get; set; }
    [BindProperty(SupportsGet = true)] public int FilterWeek { get; set; }
    [BindProperty(SupportsGet = true)] public string ActiveTab { get; set; } = "records";
    [TempData] public string? ErrorMessage { get; set; }

    // Batch-add fields
    [BindProperty] public int SelectedYear { get; set; }
    [BindProperty] public int SelectedWeek { get; set; }
    [BindProperty] public Dictionary<string, string> AmalValues { get; set; } = new();

    public bool IsAdmin { get; set; } = false;
    public string UserMohalaId { get; set; } = "";

    public AmalModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");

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

            // User sees only their Mohala
            MohalaList = IsAdmin
                ? allMohala
                : allMohala.Where(m => m.Id == UserMohalaId).ToList();

            var allItems = await _db.GetAllAmalAsync();
            Items = allItems.Where(a =>
                ISOWeek.GetYear(a.WeekDate.ToLocalTime())       == FilterYear &&
                ISOWeek.GetWeekOfYear(a.WeekDate.ToLocalTime()) == FilterWeek
            ).ToList();

            // Filter fill-status view to user's mohala for non-admin
            if (!IsAdmin)
                Items = Items.Where(a => a.MohalaId == UserMohalaId).ToList();

            MohalaFillStatus = Items
                .GroupBy(a => a.MohalaId)
                .ToDictionary(g => g.Key, g => g.ToList());
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return Page();
    }

    // ── Amal Record handlers ──────────────────────────────────────
    public async Task<IActionResult> OnPostAddAsync()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";
        var mohalaId = HttpContext.Session.GetString("MohalaId") ?? "";

        try
        {
            // Non-admin can only add to their own Mohala
            if (role != "Admin")
            {
                Form.MohalaId   = mohalaId;
                Form.MohalaName = HttpContext.Session.GetString("MohalaName") ?? "";
            }

            var weekDate = DateTime.SpecifyKind(
                ISOWeek.ToDateTime(SelectedYear, SelectedWeek, DayOfWeek.Monday),
                DateTimeKind.Utc);
            var allTypes = await _db.GetAllAmalTypeAsync();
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
                    Status       = Form.Status,
                    PIC          = HttpContext.Session.GetString("UserName") ?? "",
                    CreateDate   = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear = SelectedYear, FilterWeek = SelectedWeek, ActiveTab = "records" });
    }

    public async Task<IActionResult> OnPostUpdateAsync()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";
        var mohalaId = HttpContext.Session.GetString("MohalaId") ?? "";

        try
        {
            // Non-admin can only edit records belonging to their Mohala
            if (role != "Admin" && Form.MohalaId != mohalaId)
            {
                ErrorMessage = "Access denied.";
                return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "records" });
            }
            Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
            await _db.UpdateAmalAsync(Form);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "records" });
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "records" });
        }
        try { await _db.DeleteAmalAsync(id); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "records" });
    }

    // ── AmalType handlers (Admin only) ────────────────────────────
    public async Task<IActionResult> OnPostAddTypeAsync()
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "records" });
        }
        try
        {
            TypeForm.CreateDate = DateTime.UtcNow;
            await _db.AddAmalTypeAsync(TypeForm);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "types" });
    }

    public async Task<IActionResult> OnPostUpdateTypeAsync()
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "records" });
        }
        try { await _db.UpdateAmalTypeAsync(TypeForm); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "types" });
    }

    public async Task<IActionResult> OnPostDeleteTypeAsync(string id)
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "records" });
        }
        try { await _db.DeleteAmalTypeAsync(id); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterYear, FilterWeek, ActiveTab = "types" });
    }
}
