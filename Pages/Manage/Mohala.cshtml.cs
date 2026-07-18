using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;

namespace Halkah.Pages.Manage;

public class MohalaModel : PageModel
{
    private readonly MongoDbService _db;
    public List<Mohala> Items { get; set; } = new();
    public List<HalkahGroup> HalkahList { get; set; } = new();
    public string UserHalkahId { get; set; } = "";
    [BindProperty] public Mohala Form { get; set; } = new();

    public MohalaModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage("/Manage/Karkun");
        Items = await _db.GetAllMohalaAsync();
        HalkahList = await _db.GetAllHalkahAsync();
        var userMohalaId = HttpContext.Session.GetString("MohalaId") ?? "";
        UserHalkahId = Items.FirstOrDefault(m => m.Id == userMohalaId)?.HalkahId ?? "";
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
        Form.CreateDate = DateTime.UtcNow;
        await _db.AddMohalaAsync(Form);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateAsync()
    {
        Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
        await _db.UpdateMohalaAsync(Form);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await _db.DeleteMohalaAsync(id);
        return RedirectToPage();
    }
}
