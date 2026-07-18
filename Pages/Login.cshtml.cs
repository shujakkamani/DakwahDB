using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Services;
using System.Security.Cryptography;
using System.Text;

namespace Halkah.Pages;

public class LoginModel : PageModel
{
    private readonly MongoDbService _db;

    [BindProperty] public string Username { get; set; } = "";
    [BindProperty] public string Password { get; set; } = "";
    public string ErrorMessage { get; set; } = "";
    public string DbStatus { get; set; } = "";
    public long KarkunCount { get; set; } = 0;

    public LoginModel(MongoDbService db) => _db = db;

    public async Task OnGetAsync()
    {
        var (success, message, count) = await _db.TestConnectionAsync();
        DbStatus = success ? $"OK - {message} Karkun records: {count}" : $"ERROR - {message}";
        KarkunCount = count;
    }

    public string DebugHash { get; set; } = "";
    public string DebugDoc { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Password))).ToLower();
        DebugHash = hash;
        var user = await _db.LoginAsync(Username, hash);
        if (user == null)
        {
            var (s, m, c) = await _db.TestConnectionAsync();
            DbStatus = s ? $"OK - {m} Karkun records: {c}" : $"ERROR - {m}";
            var first = await _db.GetFirstKarkunAsync();
            if (first != null)
                DebugDoc = $"DB has: Username='{first.Username}' | PasswordHash='{first.PasswordHash}' | Status='{first.Status}'";
            else
                DebugDoc = "No documents found in Karkun collection.";
            ErrorMessage = "Invalid username or password.";
            return Page();
        }
        HttpContext.Session.SetString("UserName", user.Name);
        HttpContext.Session.SetString("KarkunId", user.Id ?? "");
        HttpContext.Session.SetString("Role", user.Role);
        HttpContext.Session.SetString("MohalaId", user.MohalaId ?? "");
        HttpContext.Session.SetString("MohalaName", user.MohalaName ?? "");
        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostLoginAjaxAsync()
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Password))).ToLower();
        var user = await _db.LoginAsync(Username, hash);
        if (user == null)
            return new JsonResult(new { success = false, message = "Invalid username or password." });

        HttpContext.Session.SetString("UserName", user.Name);
        HttpContext.Session.SetString("KarkunId", user.Id ?? "");
        HttpContext.Session.SetString("Role", user.Role);
        HttpContext.Session.SetString("MohalaId", user.MohalaId ?? "");
        HttpContext.Session.SetString("MohalaName", user.MohalaName ?? "");
        return new JsonResult(new { success = true });
    }
}
