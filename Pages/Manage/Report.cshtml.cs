using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Halkah.Models;
using Halkah.Services;
using Halkah.Helpers;
using System.Globalization;
using System.Text;

namespace Halkah.Pages.Manage;

public class ReportModel : PageModel
{
    private readonly MongoDbService _db;

    public List<HalkahGroup> HalkahList { get; set; } = new();
    public List<Mohala>   MohalaList   { get; set; } = new();
    public List<Karkun> KarkunList { get; set; } = new();
    public List<AmalType> AmalTypeList { get; set; } = new();
    public Mohala?        SelectedMohala { get; set; }

    // (WeekKey = WeekYear*100+WeekNum, Display label "Minggu N")
    public List<(int Key, string Label)> WeeksInMonth { get; set; } = new();

    // AmalTypeId → WeekKey → Value (aggregated)
    public Dictionary<string, Dictionary<int, string>> AmalData { get; set; } = new();

    // Summary counts available from DB
    public int TotalMohala  { get; set; }
    public int TotalMasjid  { get; set; }
    public int TotalSurau   { get; set; }
    public int TotalKarkun  { get; set; }

    // Karkun experience counts (scoped to current filter)
    public int UlamakCount1T   { get; set; }
    public int UlamakCount4B   { get; set; }
    public int UlamakCount40H  { get; set; }
    public int RijalCount4B    { get; set; }
    public int RijalCount40H   { get; set; }
    public int RijalCount3H    { get; set; }
    public int MasturatCount2B  { get; set; }
    public int MasturatCount40H { get; set; }
    public int MasturatCount10H { get; set; }
    public int MasturatCount3H  { get; set; }
    public int TotalMasturat    { get; set; }

    [BindProperty(SupportsGet = true)] public string FilterHalkahId { get; set; } = "";
    [BindProperty(SupportsGet = true)] public string FilterMohalaId { get; set; } = "";
    [BindProperty(SupportsGet = true)] public int    FilterMonth    { get; set; }
    [BindProperty(SupportsGet = true)] public int    FilterYear     { get; set; }

    public string MonthYearLabel => FilterMonth > 0 && FilterYear > 0
        ? new DateTime(FilterYear, FilterMonth, 1).ToString("MMMM yyyy").ToUpper()
        : "";

    public string SelectedHalkahName => string.IsNullOrEmpty(FilterHalkahId) ? "Semua"
        : HalkahList.FirstOrDefault(h => h.Id == FilterHalkahId)?.Name ?? "—";
    public string SelectedMohalaName => SelectedMohala?.Name ?? "Semua";

    public ReportModel(MongoDbService db) => _db = db;

    // ── Shared load ──────────────────────────────────────────────────
    private async Task LoadDataAsync()
    {
        var now = DateTime.Now;
        if (FilterMonth == 0) FilterMonth = now.Month;
        if (FilterYear  == 0) FilterYear  = now.Year;

        // Seed Halkah/Mohala from the global cookie when not given explicitly
        var (ckHalkahId, ckMohalaId) = FilterCookie.Read(Request);
        if (!Request.Query.ContainsKey("FilterHalkahId") && !string.IsNullOrEmpty(ckHalkahId))
            FilterHalkahId = ckHalkahId;
        if (!Request.Query.ContainsKey("FilterMohalaId") && !string.IsNullOrEmpty(ckMohalaId))
            FilterMohalaId = ckMohalaId;

        HalkahList   = await _db.GetAllHalkahAsync();
        var allMohala = await _db.GetAllMohalaAsync();
        KarkunList   = await _db.GetAllKarkunAsync();
        AmalTypeList = await _db.GetAllAmalTypeAsync();

        // Filter Mohala by Halkah if selected
        MohalaList = string.IsNullOrEmpty(FilterHalkahId)
            ? allMohala
            : allMohala.Where(m => m.HalkahId == FilterHalkahId).ToList();

        SelectedMohala = string.IsNullOrEmpty(FilterMohalaId) ? null
            : MohalaList.FirstOrDefault(m => m.Id == FilterMohalaId);

        var filteredMohalaIds = new HashSet<string>(MohalaList.Select(m => m.Id!));

        // Summary counts scoped to current filter
        TotalMasjid = MohalaList.Count(m => m.Status == "Active" && m.Type == "Masjid");
        TotalSurau  = MohalaList.Count(m => m.Status == "Active" && m.Type == "Surau");
        TotalKarkun = string.IsNullOrEmpty(FilterMohalaId)
            ? KarkunList.Count(k => k.Status == "Active" && filteredMohalaIds.Contains(k.MohalaId))
            : KarkunList.Count(k => k.Status == "Active" && k.MohalaId == FilterMohalaId);

        // Bil. Mohala = distinct Mohala that have at least one Karkun
        TotalMohala = string.IsNullOrEmpty(FilterMohalaId)
            ? KarkunList.Where(k => filteredMohalaIds.Contains(k.MohalaId))
                        .Select(k => k.MohalaId).Distinct().Count()
            : KarkunList.Any(k => k.MohalaId == FilterMohalaId) ? 1 : 0;

        // Karkun experience counts (active, scoped to filter)
        var filteredKarkun = KarkunList.Where(k => k.Status == "Active" &&
            (string.IsNullOrEmpty(FilterMohalaId)
                ? filteredMohalaIds.Contains(k.MohalaId)
                : k.MohalaId == FilterMohalaId)).ToList();

        UlamakCount1T  = filteredKarkun.Count(k => k.Category == "Ulamak" && k.Pengalaman == "1T");
        UlamakCount4B  = filteredKarkun.Count(k => k.Category == "Ulamak" && k.Pengalaman == "4B");
        UlamakCount40H = filteredKarkun.Count(k => k.Category == "Ulamak" && k.Pengalaman == "40H");
        RijalCount4B   = filteredKarkun.Count(k => k.Category == "Rijal"  && k.Pengalaman == "4B");
        RijalCount40H  = filteredKarkun.Count(k => k.Category == "Rijal"  && k.Pengalaman == "40H");
        RijalCount3H   = filteredKarkun.Count(k => k.Category == "Rijal"  && k.Pengalaman == "3H");

        var allPm = filteredKarkun.SelectMany(k => k.PengalamanMasuratList).ToList();
        MasturatCount2B  = allPm.Count(p => p == "2B");
        MasturatCount40H = allPm.Count(p => p == "40H");
        MasturatCount10H = allPm.Count(p => p == "10H");
        MasturatCount3H  = allPm.Count(p => p == "3H");
        TotalMasturat    = allPm.Count;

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
        var weekKeySet = new HashSet<int>(WeeksInMonth.Select(w => w.Key));

        // Load Amal records scoped to filter
        var allAmal = string.IsNullOrEmpty(FilterMohalaId)
            ? await _db.GetAllAmalAsync()
            : await _db.GetAmalByMohalaAsync(FilterMohalaId);

        // When no specific Mohala chosen, restrict to the filtered Mohala set
        if (string.IsNullOrEmpty(FilterMohalaId))
            allAmal = allAmal.Where(a => filteredMohalaIds.Contains(a.MohalaId)).ToList();

        // Aggregate: typeId → weekKey → (numericSum, numericCount, totalCount)
        var accum = new Dictionary<string, Dictionary<int, (decimal numSum, int numCount, int total)>>();
        foreach (var amal in allAmal)
        {
            var d   = DateTime.SpecifyKind(amal.WeekDate, DateTimeKind.Utc);
            var key = ISOWeek.GetYear(d) * 100 + ISOWeek.GetWeekOfYear(d);
            if (!weekKeySet.Contains(key)) continue;
            if (!accum.ContainsKey(amal.AmalTypeId))
                accum[amal.AmalTypeId] = new();
            if (!accum[amal.AmalTypeId].ContainsKey(key))
                accum[amal.AmalTypeId][key] = (0, 0, 0);
            var cur = accum[amal.AmalTypeId][key];
            decimal numVal;
            bool isNum;
            if (decimal.TryParse(amal.Value, out numVal))
                isNum = true;
            else if (string.Equals(amal.Value, "Yes", StringComparison.OrdinalIgnoreCase))
                { numVal = 1; isNum = true; }
            else if (string.Equals(amal.Value, "No", StringComparison.OrdinalIgnoreCase))
                { numVal = 0; isNum = true; }
            else
                { numVal = 0; isNum = false; }

            if (isNum)
                accum[amal.AmalTypeId][key] = (cur.numSum + numVal, cur.numCount + 1, cur.total + 1);
            else
                accum[amal.AmalTypeId][key] = (cur.numSum, cur.numCount, cur.total + 1);
        }

        // Convert accumulator to AmalData strings
        foreach (var (typeId, weekDict) in accum)
        {
            AmalData[typeId] = new Dictionary<int, string>();
            foreach (var (key, (numSum, numCount, total)) in weekDict)
            {
                // All values numeric → show sum; otherwise show count of filled
                AmalData[typeId][key] = (numCount == total && total > 0)
                    ? numSum.ToString("0.##")
                    : total.ToString();
            }
        }
    }

    // ── Page GET ─────────────────────────────────────────────────────
    public async Task<IActionResult> OnGetAsync()
    {
        await LoadDataAsync();
        return Page();
    }

    // ── Excel export GET (?handler=Excel) ────────────────────────────
    public async Task<IActionResult> OnGetExcelAsync()
    {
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
