using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;
using Halkah.Helpers;

namespace Halkah.Pages.Manage;

public class AzamModel : PageModel
{
    private readonly MongoDbService _db;
    public List<Azam> Items { get; set; } = new();
    public List<Mohala> MohalaList { get; set; } = new();
    public List<HalkahGroup> HalkahList { get; set; } = new();
    public List<Karkun> KarkunList { get; set; } = new();
    public bool IsAdmin { get; set; }
    public string UserMohalaId { get; set; } = "";
    public string UserMohalaName { get; set; } = "";
    public string UserHalkahId { get; set; } = "";
    [BindProperty] public Azam Form { get; set; } = new();
    [TempData] public string? ErrorMessage { get; set; }

    public AzamModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";
        IsAdmin = role == "Admin";
        UserMohalaId   = HttpContext.Session.GetString("MohalaId")   ?? "";
        UserMohalaName = HttpContext.Session.GetString("MohalaName") ?? "";

        try
        {
            var allMohala = await _db.GetAllMohalaAsync();
            HalkahList = await _db.GetAllHalkahAsync();
            UserHalkahId = allMohala.FirstOrDefault(m => m.Id == UserMohalaId)?.HalkahId ?? "";

            MohalaList  = allMohala;
            KarkunList  = await _db.GetAllKarkunAsync();
            Items       = await _db.GetAllAzamAsync();

            var (fH, fM) = FilterCookie.Read(Request);
            var scope = FilterCookie.ActiveScope(fH, fM, MohalaList);
            if (scope != null)
                Items = Items.Where(a => scope.Contains(a.MohalaId)).ToList();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage();

        var role = HttpContext.Session.GetString("Role") ?? "";
        try
        {
            if (role != "Admin")
            {
                Form.MohalaId   = HttpContext.Session.GetString("MohalaId")   ?? "";
                Form.MohalaName = HttpContext.Session.GetString("MohalaName") ?? "";
            }
            Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
            Form.CreateDate = DateTime.UtcNow;
            await _db.AddAzamAsync(Form);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateAsync()
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage();
        }
        try
        {
            Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
            await _db.UpdateAzamAsync(Form);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage();
        }
        try { await _db.DeleteAzamAsync(id); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage();
    }
}
