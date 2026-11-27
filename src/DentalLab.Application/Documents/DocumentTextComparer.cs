// MP24: deterministic comparison. No model is involved and no semantic
// equivalence is claimed. The method and any fallback limitation are returned
// with the result so the UI never presents a coarse diff as a semantic review.

namespace DentalLab.Application.Documents;

public sealed record CompareLine(string Text, int? PageNumber, string? SectionTitle);

public sealed record CompareOutcome(
    bool Supported, string Method, string? Limitation,
    IReadOnlyList<CompareLine> Added, IReadOnlyList<CompareLine> Removed,
    IReadOnlyList<CompareLine> Unchanged);

public static class DocumentTextComparer
{
    private const int MaxLcsLines = 1_200;

    public static CompareOutcome Compare(
        IReadOnlyList<CompareLine> left, IReadOnlyList<CompareLine> right)
    {
        if (left.Count == 0 || right.Count == 0)
            return new CompareOutcome(false, "block-line-lcs-v1", "empty-extraction", [], [], []);
        if (left.Count > MaxLcsLines || right.Count > MaxLcsLines)
            return Coarse(left, right);

        var a = left.Select(l => Normalize(l.Text)).ToArray();
        var b = right.Select(r => Normalize(r.Text)).ToArray();
        var n = a.Length;
        var m = b.Length;
        var lcs = new int[n + 1, m + 1];
        for (var i = n - 1; i >= 0; i--)
        {
            for (var j = m - 1; j >= 0; j--)
            {
                lcs[i, j] = a[i] == b[j]
                    ? lcs[i + 1, j + 1] + 1
                    : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        var added = new List<CompareLine>();
        var removed = new List<CompareLine>();
        var unchanged = new List<CompareLine>();
        var x = 0;
        var y = 0;
        while (x < n && y < m)
        {
            if (a[x] == b[y])
            {
                unchanged.Add(left[x]);
                x++;
                y++;
            }
            else if (lcs[x + 1, y] >= lcs[x, y + 1])
            {
                removed.Add(left[x]);
                x++;
            }
            else
            {
                added.Add(right[y]);
                y++;
            }
        }
        while (x < n) removed.Add(left[x++]);
        while (y < m) added.Add(right[y++]);
        return new CompareOutcome(true, "block-line-lcs-v1", null, added, removed, unchanged);
    }

    private static CompareOutcome Coarse(
        IReadOnlyList<CompareLine> left, IReadOnlyList<CompareLine> right)
    {
        var leftSet = new HashSet<string>(left.Select(l => Normalize(l.Text)), StringComparer.Ordinal);
        var rightSet = new HashSet<string>(right.Select(r => Normalize(r.Text)), StringComparer.Ordinal);
        var added = right.Where(r => !leftSet.Contains(Normalize(r.Text))).ToList();
        var removed = left.Where(l => !rightSet.Contains(Normalize(l.Text))).ToList();
        var unchanged = left.Where(l => rightSet.Contains(Normalize(l.Text))).ToList();
        return new CompareOutcome(true, "block-set-diff-v1",
            "document-too-large-for-positional-diff; added/removed are set differences, not aligned lines",
            added, removed, unchanged);
    }

    private static string Normalize(string raw)
    {
        var cleaned = DocumentExtractionRules.CleanLine(raw);
        return cleaned.ToLowerInvariant();
    }
}
