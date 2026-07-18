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

    public LoginModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnPostAsync()
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Password))).ToLower();
        var user = await _db.LoginAsync(Username, hash);
        if (user == null)
        {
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
