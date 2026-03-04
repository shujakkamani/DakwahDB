using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Services;

namespace Halkah.Pages;

public class IndexModel : PageModel
{
    private readonly MongoDbService _db;
    public string UserName { get; set; } = "";
    public string Role { get; set; } = "";
    public int HalkahCount { get; set; }
    public int MohalaCount { get; set; }
    public int KarkunCount { get; set; }
    public int AmalCount { get; set; }
    public int AzamCount { get; set; }

    public IndexModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        UserName = HttpContext.Session.GetString("UserName") ?? "";
        Role = HttpContext.Session.GetString("Role") ?? "";
        if (string.IsNullOrEmpty(UserName))
            return RedirectToPage("/Login");
        try
        {
            HalkahCount = (await _db.GetAllHalkahAsync()).Count;
            MohalaCount = (await _db.GetAllMohalaAsync()).Count;
            KarkunCount = (await _db.GetAllKarkunAsync()).Count;
            AmalCount   = (await _db.GetAllAmalAsync()).Count;
            AzamCount   = (await _db.GetAllAzamAsync()).Count;
        }
        catch { }
        return Page();
    }
}
