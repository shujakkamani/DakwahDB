using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;
using System.Security.Cryptography;
using System.Text;

namespace Halkah.Pages.Manage;

public class KarkunModel : PageModel
{
    private readonly MongoDbService _db;
    public List<Karkun> Items { get; set; } = new();
    public List<Mohala> MohalaList { get; set; } = new();
    [BindProperty] public Karkun Form { get; set; } = new();
    [BindProperty] public string PlainPassword { get; set; } = "";
    [TempData] public string? ErrorMessage { get; set; }

    public bool IsAdmin { get; set; } = false;
    public string UserMohalaId { get; set; } = "";

    public KarkunModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");

        var role = HttpContext.Session.GetString("Role") ?? "";
        IsAdmin = role == "Admin";
        UserMohalaId = HttpContext.Session.GetString("MohalaId") ?? "";

        try
        {
            var allItems = await _db.GetAllKarkunAsync();
            MohalaList = await _db.GetAllMohalaAsync();

            if (IsAdmin)
            {
                Items = allItems;
            }
            else
            {
                Items = allItems.Where(k => k.MohalaId == UserMohalaId).ToList();
                MohalaList = MohalaList.Where(m => m.Id == UserMohalaId).ToList();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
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
            if (!string.IsNullOrEmpty(PlainPassword))
                Form.PasswordHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(PlainPassword))).ToLower();
            await _db.UpdateKarkunAsync(Form);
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
