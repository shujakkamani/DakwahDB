using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Services;
using Halkah.Helpers;
using Halkah.Models;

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

    // Karkun breakdowns
    public int KarkunUlamak { get; set; }
    public int KarkunRijal  { get; set; }

    // Karkun by Pengalaman
    public List<string> PengalamanLabels { get; set; } = new();
    public List<int>    PengalamanValues { get; set; } = new();

    // Karkun per Mohala (label → count)
    public List<string> MohalaLabels { get; set; } = new();
    public List<int>    MohalaValues { get; set; } = new();

    // Amal per week – last 8 weeks (label → count)
    public List<string> AmalWeekLabels { get; set; } = new();
    public List<int>    AmalWeekValues { get; set; } = new();

    // Azam by TypeOfKeluar
    public List<string> AzamTypeLabels { get; set; } = new();
    public List<int>    AzamTypeValues { get; set; } = new();

    // Global Halkah/Mohala filter
    public List<HalkahGroup> HalkahList { get; set; } = new();
    public List<Mohala>      MohalaList { get; set; } = new();
    public string SelectedHalkahId   { get; set; } = "";
    public string SelectedMohalaId   { get; set; } = "";
    public string SelectedHalkahName { get; set; } = "";
    public string SelectedMohalaName { get; set; } = "";
    public bool   FilterActive       { get; set; }

    public IndexModel(MongoDbService db) => _db = db;

    public async Task<IActionResult> OnGetAsync()
    {
        UserName = HttpContext.Session.GetString("UserName") ?? "";
        Role     = HttpContext.Session.GetString("Role") ?? "";

        try
        {
            var halkahList  = await _db.GetAllHalkahAsync();
            var mohalaList  = await _db.GetAllMohalaAsync();
            var karkunList  = await _db.GetAllKarkunAsync();
            var amalList    = await _db.GetAllAmalAsync();
            var azamList    = await _db.GetAllAzamAsync();

            // ── Global Halkah/Mohala view filter ──────────────────
            HalkahList = halkahList;   // full lists for the dropdowns
            MohalaList = mohalaList;
            (SelectedHalkahId, SelectedMohalaId) = FilterCookie.Read(Request);
            var scope = FilterCookie.ActiveScope(SelectedHalkahId, SelectedMohalaId, mohalaList);
            if (scope != null)
            {
                FilterActive = true;
                karkunList = karkunList.Where(k => scope.Contains(k.MohalaId)).ToList();
                amalList   = amalList.Where(a => scope.Contains(a.MohalaId)).ToList();
                azamList   = azamList.Where(a => scope.Contains(a.MohalaId)).ToList();
                mohalaList = mohalaList.Where(m => scope.Contains(m.Id!)).ToList();
                SelectedHalkahName = halkahList.FirstOrDefault(h => h.Id == SelectedHalkahId)?.Name ?? "";
                SelectedMohalaName = MohalaList.FirstOrDefault(m => m.Id == SelectedMohalaId)?.Name ?? "";
            }

            HalkahCount = string.IsNullOrEmpty(SelectedHalkahId) ? halkahList.Count : 1;
            MohalaCount = mohalaList.Count;
            KarkunCount = karkunList.Count;
            AmalCount   = amalList.Count;
            AzamCount   = azamList.Count;

            // Karkun category
            KarkunUlamak = karkunList.Count(k => k.Category == "Ulamak");
            KarkunRijal  = karkunList.Count(k => k.Category == "Rijal");

            // Karkun by Pengalaman
            var byPengalaman = karkunList
                .Where(k => !string.IsNullOrEmpty(k.Pengalaman))
                .GroupBy(k => k.Pengalaman)
                .OrderByDescending(g => g.Count());
            foreach (var g in byPengalaman)
            {
                PengalamanLabels.Add(g.Key);
                PengalamanValues.Add(g.Count());
            }
            var noPengalaman = karkunList.Count(k => string.IsNullOrEmpty(k.Pengalaman));
            if (noPengalaman > 0)
            {
                PengalamanLabels.Add("None");
                PengalamanValues.Add(noPengalaman);
            }

            // Karkun per Mohala (top 8)
            var byMohala = karkunList
                .Where(k => !string.IsNullOrEmpty(k.MohalaName))
                .GroupBy(k => k.MohalaName)
                .OrderByDescending(g => g.Count())
                .Take(8);
            foreach (var g in byMohala)
            {
                MohalaLabels.Add(g.Key);
                MohalaValues.Add(g.Count());
            }

            // Amal per week – last 8 weeks
            var today     = DateTime.UtcNow.Date;
            var weekStart = today.AddDays(-(int)today.DayOfWeek);
            for (int w = 7; w >= 0; w--)
            {
                var ws = weekStart.AddDays(-7 * w);
                var we = ws.AddDays(7);
                AmalWeekLabels.Add(ws.ToString("dd MMM"));
                AmalWeekValues.Add(amalList.Count(a => a.WeekDate >= ws && a.WeekDate < we));
            }

            // Azam by TypeOfKeluar
            var byType = azamList
                .Where(a => !string.IsNullOrEmpty(a.TypeOfKeluar))
                .GroupBy(a => a.TypeOfKeluar)
                .OrderByDescending(g => g.Count());
            foreach (var g in byType)
            {
                AzamTypeLabels.Add(g.Key);
                AzamTypeValues.Add(g.Count());
            }
        }
        catch { }
        return Page();
    }
}
