using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;
using Halkah.Helpers;
using System.Security.Cryptography;
using System.Text;

namespace Halkah.Pages.Manage;

public class KarkunModel : PageModel
{
    private readonly MongoDbService _db;
    public List<Karkun> Items { get; set; } = new();
    public List<Mohala> MohalaList { get; set; } = new();
    public List<HalkahGroup> HalkahList { get; set; } = new();
    [BindProperty] public Karkun Form { get; set; } = new();
    [BindProperty] public string PlainPassword { get; set; } = "";
    [TempData] public string? ErrorMessage { get; set; }

    public bool IsAdmin { get; set; } = false;
    public string UserMohalaId { get; set; } = "";
    public string UserHalkahId { get; set; } = "";
    public string SelectedHalkahId { get; set; } = "";
    public string SelectedMohalaId { get; set; } = "";

    public KarkunModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";
        IsAdmin = role == "Admin";
        UserMohalaId = HttpContext.Session.GetString("MohalaId") ?? "";

        try
        {
            var allItems = await _db.GetAllKarkunAsync();
            MohalaList = await _db.GetAllMohalaAsync();
            HalkahList = await _db.GetAllHalkahAsync();
            UserHalkahId = MohalaList.FirstOrDefault(m => m.Id == UserMohalaId)?.HalkahId ?? "";

            (SelectedHalkahId, SelectedMohalaId) = FilterCookie.Read(Request);
            var scope = FilterCookie.ActiveScope(SelectedHalkahId, SelectedMohalaId, MohalaList);
            Items = scope != null
                ? allItems.Where(k => scope.Contains(k.MohalaId)).ToList()
                : allItems;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage();

        var role = HttpContext.Session.GetString("Role") ?? "";
        var mohalaId = HttpContext.Session.GetString("MohalaId") ?? "";

        try
        {
            if (!string.IsNullOrEmpty(PlainPassword))
                Form.PasswordHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(PlainPassword))).ToLower();

            // Non-admin users can only add to their own Mohala
            if (role != "Admin")
            {
                Form.MohalaId = mohalaId;
                Form.MohalaName = HttpContext.Session.GetString("MohalaName") ?? "";
                Form.Role = "User"; // non-admin cannot create Admin accounts
            }

            Form.CreateDate = DateTime.UtcNow;
            await _db.AddKarkunAsync(Form);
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
            // Preserve existing username and password (managed via Profile page)
            var all = await _db.GetAllKarkunAsync();
            var existing = all.FirstOrDefault(k => k.Id == Form.Id);
            if (existing != null)
            {
                Form.Username     = existing.Username;
                Form.PasswordHash = existing.PasswordHash;
            }
            await _db.UpdateKarkunAsync(Form);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostResetPasswordAsync(string id)
    {
        if (HttpContext.Session.GetString("Role") != "Admin")
        {
            ErrorMessage = "Access denied.";
            return RedirectToPage();
        }
        try
        {
            var all = await _db.GetAllKarkunAsync();
            var karkun = all.FirstOrDefault(k => k.Id == id);
            if (karkun != null)
            {
                karkun.PasswordHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("abcd1234"))).ToLower();
                await _db.UpdateKarkunAsync(karkun);
            }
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
        try { await _db.DeleteKarkunAsync(id); }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        return RedirectToPage();
    }
}
