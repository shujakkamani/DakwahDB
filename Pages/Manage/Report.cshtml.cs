using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;
using System.Globalization;
using System.Text;

namespace Halkah.Pages.Manage;

public class ReportModel : PageModel
{
    private readonly MongoDbService _db;

    public List<Mohala>   MohalaList   { get; set; } = new();
    public List<AmalType> AmalTypeList { get; set; } = new();
    public Mohala?        SelectedMohala { get; set; }

    // (WeekKey = WeekYear*100+WeekNum, Display label "Minggu N")
    public List<(int Key, string Label)> WeeksInMonth { get; set; } = new();

    // AmalTypeId → WeekKey → Value
    public Dictionary<string, Dictionary<int, string>> AmalData { get; set; } = new();

    // Summary counts available from DB
    public int TotalMohala { get; set; }

    [BindProperty(SupportsGet = true)] public string FilterMohalaId { get; set; } = "";
    [BindProperty(SupportsGet = true)] public int    FilterMonth    { get; set; }
    [BindProperty(SupportsGet = true)] public int    FilterYear     { get; set; }

    public string MonthYearLabel => FilterMonth > 0 && FilterYear > 0
        ? new DateTime(FilterYear, FilterMonth, 1).ToString("MMMM yyyy").ToUpper()
        : "";

    public ReportModel(MongoDbService db) => _db = db;

    // ── Shared load ──────────────────────────────────────────────────
    private async Task LoadDataAsync()
    {
        var now = DateTime.Now;
        if (FilterMonth == 0) FilterMonth = now.Month;
        if (FilterYear  == 0) FilterYear  = now.Year;

        MohalaList   = await _db.GetAllMohalaAsync();
        AmalTypeList = await _db.GetAllAmalTypeAsync();
        TotalMohala  = MohalaList.Count(m => m.Status == "Active");
        SelectedMohala = string.IsNullOrEmpty(FilterMohalaId) ? null
            : MohalaList.FirstOrDefault(m => m.Id == FilterMohalaId);

        // ISO weeks that have at least one day in the selected month
        var seenKeys  = new HashSet<int>();
        var weekList  = new List<(int Key, int Ord)>();
        var firstDay  = new DateTime(FilterYear, FilterMonth, 1);
        var lastDay   = firstDay.AddMonths(1).AddDays(-1);
        for (var d = firstDay; d <= lastDay; d = d.AddDays(1))
        {
            var wy  = ISOWeek.GetYear(d);
            var wn  = ISOWeek.GetWeekOfYear(d);
            var key = wy * 100 + wn;
            if (seenKeys.Add(key))
                weekList.Add((key, seenKeys.Count));
        }
        WeeksInMonth = weekList.Select(w => (w.Key, $"Minggu {w.Ord}")).ToList();

        // Load and group Amal records
        var allAmal = string.IsNullOrEmpty(FilterMohalaId)
            ? await _db.GetAllAmalAsync()
            : await _db.GetAmalByMohalaAsync(FilterMohalaId);

        var weekKeySet = new HashSet<int>(WeeksInMonth.Select(w => w.Key));
        foreach (var amal in allAmal)
        {
            var d   = amal.WeekDate.ToLocalTime();
            var key = ISOWeek.GetYear(d) * 100 + ISOWeek.GetWeekOfYear(d);
            if (!weekKeySet.Contains(key)) continue;
            if (!AmalData.ContainsKey(amal.AmalTypeId))
                AmalData[amal.AmalTypeId] = new Dictionary<int, string>();
            AmalData[amal.AmalTypeId][key] = amal.Value;
        }
    }

    // ── Page GET ─────────────────────────────────────────────────────
    public async Task<IActionResult> OnGetAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
        await LoadDataAsync();
        return Page();
    }

    // ── Excel export GET (?handler=Excel) ────────────────────────────
    public async Task<IActionResult> OnGetExcelAsync()
    {
        if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            return RedirectToPage("/Login");
        await LoadDataAsync();

        var html  = BuildExcelHtml();
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(html)).ToArray();
        var mohala   = SelectedMohala?.Name ?? "Semua";
        var filename = $"LaporanMingguan_{mohala}_{new DateTime(FilterYear, FilterMonth, 1):MMM_yyyy}.xls";
        return File(bytes, "application/vnd.ms-excel", filename);
    }

    // ── Helper: compute JUMLAH for one AmalType row ──────────────────
    public string GetJumlah(string typeId, string valueType)
    {
        if (!AmalData.TryGetValue(typeId, out var weekData)) return "";
        var vals = WeeksInMonth
            .Select(w => weekData.GetValueOrDefault(w.Key, ""))
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .ToList();
        if (!vals.Any()) return "";
        if (valueType == "Number" && vals.All(v => decimal.TryParse(v, out _)))
            return vals.Sum(v => decimal.Parse(v)).ToString("0.##");
        return "";   // non-numeric types: leave total blank
    }

    // ── Build plain HTML table for Excel ─────────────────────────────
    private string BuildExcelHtml()
    {
        var wCols = WeeksInMonth.Count;
        var sb = new StringBuilder();
        sb.AppendLine("<html><head><meta charset='utf-8'/></head><body>");
        sb.AppendLine("<table border='1' cellpadding='4' style='border-collapse:collapse;font-family:Arial;font-size:10pt'>");

        // Title row
        sb.AppendLine($"<tr>" +
            $"<td colspan='4'><b>LAPORAN MINGGUAN</b></td>" +
            $"<td colspan='{wCols + 1}'><b>HALKAH/MOHALA: {SelectedMohala?.HalkahName ?? ""} / {SelectedMohala?.Name ?? "Semua Mohala"}</b></td>" +
            $"</tr>");

        // Month label
        sb.AppendLine($"<tr><td colspan='{4 + wCols + 1}'><b>BULAN: {MonthYearLabel}</b></td></tr>");

        // Column headers
        sb.Append("<tr><th>No.</th><th>PENGELUARAN JEMAAH / AMAL</th><th>Pencapaian Sebelum</th><th>Azaim Jord Halkah</th>");
        foreach (var (_, label) in WeeksInMonth) sb.Append($"<th>{label}</th>");
        sb.AppendLine("<th>JUMLAH</th></tr>");

        // Data rows
        int rowNum = 1;
        foreach (var t in AmalTypeList)
        {
            sb.Append($"<tr><td>{rowNum++}</td><td>{t.Name}</td><td></td><td></td>");
            foreach (var (key, _) in WeeksInMonth)
            {
                var val = AmalData.GetValueOrDefault(t.Id ?? "")?.GetValueOrDefault(key, "") ?? "";
                sb.Append($"<td align='center'>{val}</td>");
            }
            sb.AppendLine($"<td align='center'><b>{GetJumlah(t.Id ?? "", t.ValueType)}</b></td></tr>");
        }

        // Summary rows
        sb.AppendLine($"<tr><td colspan='{4 + wCols + 1}'></td></tr>");
        sb.AppendLine($"<tr><td colspan='4'><b>Bil. Mohala</b></td><td colspan='{wCols + 1}'>{TotalMohala}</td></tr>");

        sb.AppendLine("</table></body></html>");
        return sb.ToString();
    }
}
