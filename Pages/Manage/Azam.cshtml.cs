using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;

namespace Halkah.Pages.Manage;

public class AzamModel : PageModel
{
    private readonly MongoDbService _db;
    public List<Azam> Items { get; set; } = new();
    public List<Mohala> MohalaList { get; set; } = new();
    public List<Karkun> KarkunList { get; set; } = new();
    [BindProperty] public Azam Form { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string FilterMohalaId { get; set; } = "";
    [TempData] public string? ErrorMessage { get; set; }

    public AzamModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage("/Manage/Karkun");
        try
        {
            MohalaList = await _db.GetAllMohalaAsync();
            KarkunList = await _db.GetAllKarkunAsync();
            Items = string.IsNullOrEmpty(FilterMohalaId)
                ? await _db.GetAllAzamAsync()
                : await _db.GetAzamByMohalaAsync(FilterMohalaId);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        try
        {
            Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
            Form.CreateDate = DateTime.UtcNow;
            await _db.AddAzamAsync(Form);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterMohalaId });
    }

    public async Task<IActionResult> OnPostUpdateAsync()
    {
        try
        {
            Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
            await _db.UpdateAzamAsync(Form);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterMohalaId });
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        try { await _db.DeleteAzamAsync(id); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage(new { FilterMohalaId });
    }
}
