using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;

namespace Halkah.Pages.Manage;

public class HalkahModel : PageModel
{
    private readonly MongoDbService _db;
    public List<HalkahGroup> Items { get; set; } = new();
    [BindProperty] public HalkahGroup Form { get; set; } = new();

    public HalkahModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        Items = await _db.GetAllHalkahAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage();
        Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
        Form.CreateDate = DateTime.UtcNow;
        await _db.AddHalkahAsync(Form);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateAsync()
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage();
        Form.PIC = HttpContext.Session.GetString("UserName") ?? "";
        await _db.UpdateHalkahAsync(Form);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
            return RedirectToPage();
        await _db.DeleteHalkahAsync(id);
        return RedirectToPage();
    }
}
