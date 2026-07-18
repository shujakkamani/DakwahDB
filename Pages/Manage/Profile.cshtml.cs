using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;
using System.Security.Cryptography;
using System.Text;

namespace Halkah.Pages.Manage;

public class ProfileModel : PageModel
{
    private readonly MongoDbService _db;

    public Karkun? CurrentKarkun { get; set; }

    [BindProperty] public string  Name             { get; set; } = "";
    [BindProperty] public int     Age              { get; set; }
    [BindProperty] public string  PhoneNo          { get; set; } = "";
    [BindProperty] public string  Address          { get; set; } = "";
    [BindProperty] public string  MarriedStatus    { get; set; } = "";
    [BindProperty] public int     WifeCount        { get; set; }
    [BindProperty] public List<string> PengalamanMasuratList { get; set; } = new();

    [BindProperty] public string CurrentPassword { get; set; } = "";
    [BindProperty] public string NewPassword     { get; set; } = "";
    [BindProperty] public string ConfirmPassword { get; set; } = "";

    [TempData] public string? SuccessMessage { get; set; }
    [TempData] public string? ErrorMessage   { get; set; }

    public ProfileModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Index");

        var karkunId = HttpContext.Session.GetString("KarkunId") ?? "";
        var all = await _db.GetAllKarkunAsync();
        CurrentKarkun = all.FirstOrDefault(k => k.Id == karkunId);

        if (CurrentKarkun != null)
        {
            Name          = CurrentKarkun.Name;
            Age           = CurrentKarkun.Age;
            PhoneNo       = CurrentKarkun.PhoneNo;
            Address       = CurrentKarkun.Address;
            MarriedStatus = CurrentKarkun.MarriedStatus;
            WifeCount     = CurrentKarkun.WifeCount;
            PengalamanMasuratList = CurrentKarkun.PengalamanMasuratList;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostSaveDetailsAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Index");

        var karkunId = HttpContext.Session.GetString("KarkunId") ?? "";
        var all = await _db.GetAllKarkunAsync();
        var karkun = all.FirstOrDefault(k => k.Id == karkunId);

        if (karkun == null)
        {
            ErrorMessage = "Profile not found.";
            return RedirectToPage();
        }

        karkun.Name          = Name;
        karkun.Age           = Age;
        karkun.PhoneNo       = PhoneNo;
        karkun.Address       = Address;
        karkun.MarriedStatus = MarriedStatus;
        karkun.WifeCount     = MarriedStatus == "Kahwin" ? WifeCount : 0;
        karkun.PengalamanMasuratList = MarriedStatus == "Kahwin"
            ? PengalamanMasuratList.Where(p => !string.IsNullOrEmpty(p)).ToList()
            : new List<string>();

        await _db.UpdateKarkunAsync(karkun);
        SuccessMessage = "Profile updated.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostChangePasswordAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Index");

        var karkunId = HttpContext.Session.GetString("KarkunId") ?? "";
        var all = await _db.GetAllKarkunAsync();
        var karkun = all.FirstOrDefault(k => k.Id == karkunId);

        if (karkun == null)
        {
            ErrorMessage = "Profile not found.";
            return RedirectToPage();
        }

        if (Hash(CurrentPassword) != karkun.PasswordHash)
        {
            ErrorMessage = "Current password is incorrect.";
            return RedirectToPage();
        }

        if (string.IsNullOrWhiteSpace(NewPassword))
        {
            ErrorMessage = "New password cannot be empty.";
            return RedirectToPage();
        }

        if (NewPassword != ConfirmPassword)
        {
            ErrorMessage = "New passwords do not match.";
            return RedirectToPage();
        }

        karkun.PasswordHash = Hash(NewPassword);
        await _db.UpdateKarkunAsync(karkun);
        SuccessMessage = "Password changed successfully.";
        return RedirectToPage();
    }

    private static string Hash(string input)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLower();
}
