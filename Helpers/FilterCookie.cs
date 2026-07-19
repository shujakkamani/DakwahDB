using Halkah.Models;
using Microsoft.AspNetCore.Http;

namespace Halkah.Helpers;

/// <summary>
/// Reads the global Halkah/Mohala view filter from cookies and turns the
/// selection into the set of in-scope Mohala ids. Used for DISPLAY only —
/// never for authorizing writes.
/// </summary>
public static class FilterCookie
{
    public const string HalkahKey = "fltHalkahId";
    public const string MohalaKey = "fltMohalaId";

    /// <summary>Raw cookie values ("" when absent).</summary>
    public static (string HalkahId, string MohalaId) Read(HttpRequest req)
        => (req.Cookies[HalkahKey] ?? "", req.Cookies[MohalaKey] ?? "");

    /// <summary>
    /// The set of Mohala ids in scope, or null when no filter is effectively
    /// active. Precedence: valid Mohala id → that one; else valid Halkah id →
    /// all its Mohalas; else null. Stale ids fall through to the next level.
    /// </summary>
    public static HashSet<string>? ActiveScope(string halkahId, string mohalaId, List<Mohala> allMohala)
    {
        if (!string.IsNullOrEmpty(mohalaId) && allMohala.Any(m => m.Id == mohalaId))
            return new HashSet<string> { mohalaId };

        if (!string.IsNullOrEmpty(halkahId))
        {
            var ids = allMohala.Where(m => m.HalkahId == halkahId)
                               .Select(m => m.Id!)
                               .ToHashSet();
            if (ids.Count > 0) return ids;
        }

        return null;
    }
}
