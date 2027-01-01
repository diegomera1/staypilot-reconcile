using System.Text.RegularExpressions;

namespace StayPilot.Review;

/// <summary>
/// Reconcile a complete local snapshot. The result depends only on the supplied rows and property.
/// Amounts are magnitudes in cents. Only refund rows contribute a negative value.
/// </summary>
public static partial class SettlementReview
{
    public const int MaximumRows = 500;
    public const long MaximumCents = 1_000_000_000;
    public const string Policy = "simulator.usd.v1";

    [GeneratedRegex(@"\A(BRUMA|RIO)-[PR][1-9][0-9]{0,8}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReferenceSyntax();

    [GeneratedRegex(@"\A(BRUMA|RIO)-L[1-9][0-9]{0,8}\z", RegexOptions.CultureInvariant)]
    private static partial Regex LineSyntax();

    private static void Require(bool condition, string code = "invalid_batch")
    {
        if (!condition) throw new BatchError(code);
    }

    private static bool Scoped(string? value, string property, Regex syntax) =>
        value is not null && syntax.IsMatch(value) &&
        value.StartsWith(property + "-", StringComparison.Ordinal);

    private static bool IsCaptured(LedgerLine line) => (line.State is "paid" or "review") && line.Kind != "refund";

    private static void ValidateMovement(string property, string reference, string kind, long amount, string currency)
    {
        Require(Scoped(reference, property, ReferenceSyntax()), "invalid_reference");
        Require(kind is "deposit" or "balance" or "refund", "invalid_kind");
        Require(amount is > 0 and <= MaximumCents, "invalid_amount");
        Require(currency == "USD", "invalid_currency");
    }

    private static Dictionary<string, LedgerLine> ReadLedger(string property, LedgerLine[] rows)
    {
        var entries = new Dictionary<string, LedgerLine>(StringComparer.Ordinal);
        foreach (var entry in rows)
        {
            if (entry is null) throw new BatchError("invalid_ledger");
            ValidateMovement(property, entry.Reference, entry.Kind, entry.AmountCents, entry.Currency);
            if (!entries.TryAdd(entry.Reference, entry)) throw new BatchError("duplicate_ledger_reference", true);
            if (entry.Kind == "refund")
            {
                Require(entry.Reference[property.Length + 1] == 'R', "invalid_reference");
                Require(entry.State is "pending" or "succeeded" or "review", "invalid_state");
                Require(Scoped(entry.Parent, property, ReferenceSyntax()), "invalid_parent");
            }
            else
            {
                Require(entry.Reference[property.Length + 1] == 'P' && entry.Parent is null, "invalid_parent");
                Require(entry.State is "paid" or "pending" or "review" or "failed", "invalid_state");
            }
        }

        // A refund may precede its parent in the input. Resolve the relationship in a second pass.
        var refunded = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in entries.Values.Where(x => x.Kind == "refund"))
        {
            var parent = item.Parent!;
            Require(entries.TryGetValue(parent, out var capture) && IsCaptured(capture)
                && capture.AmountCents == item.AmountCents, "invalid_parent");
            Require(refunded.Add(parent), "multiple_refunds");
        }
        return entries;
    }

    private static Dictionary<string, StatementLine> ReadStatement(string property, StatementLine[] rows)
    {
        var posted = new Dictionary<string, StatementLine>(StringComparer.Ordinal);
        foreach (var entry in rows)
        {
            if (entry is null) throw new BatchError("invalid_statement");
            Require(Scoped(entry.LineId, property, LineSyntax()), "invalid_line_id");
            ValidateMovement(property, entry.Reference, entry.Kind, entry.AmountCents, entry.Currency);
            // Same ID and same content means an export replay. A second ID is a separate posting.
            if (!posted.TryAdd(entry.LineId, entry) && posted[entry.LineId] != entry)
                throw new BatchError("conflicting_line_id", true);
        }
        return posted;
    }

    private static long Signed(string kind, long magnitude) => kind == "refund" ? -magnitude : magnitude;

    private static Detail Compare(string reference, LedgerLine? entry, StatementLine[] lines)
    {
        var reasons = new List<string>();
        bool settled = entry is not null && (IsCaptured(entry) || entry.State == "succeeded");
        long expected = settled ? Signed(entry!.Kind, entry.AmountCents) : 0;
        long reported = lines.Sum(l => Signed(l.Kind, l.AmountCents));

        if (entry is null) reasons.Add("orphan");
        else
        {
            if (entry.State == "review") reasons.Add("manual_review");
            if (!settled && lines.Length != 0) reasons.Add("unsettled_posting");
            if (settled && lines.Length == 0) reasons.Add("missing");
            if (lines.Any(l => l.Kind != entry.Kind)) reasons.Add("kind_mismatch");
            if (lines.Any(l => l.AmountCents != entry.AmountCents)) reasons.Add("amount_mismatch");
        }
        if (lines.Length > 1) reasons.Add("multiple_postings");
        string classification = reasons.Count > 0 ? "exception" : settled ? "matched" : "excluded";
        return new Detail(reference, entry?.Kind, entry?.Parent, entry?.State, expected, reported,
            checked(reported - expected), classification, [.. reasons], lines);
    }

    public static Report Evaluate(string property, Batch? batch)
    {
        Require(property is "BRUMA" or "RIO", "unknown_property");
        if (batch?.Ledger is null || batch.Statement is null) throw new BatchError("invalid_batch");
        Require(batch.Source == "simulator", "simulator_required");
        Require(batch.Ledger.Length <= MaximumRows && batch.Statement.Length <= MaximumRows, "too_many_rows");
        var ledger = ReadLedger(property, batch.Ledger);
        var statement = ReadStatement(property, batch.Statement);
        var groups = statement.Values.ToLookup(item => item.Reference, StringComparer.Ordinal);
        var references = ledger.Keys.Union(groups.Select(g => g.Key), StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        var items = references.Select(reference =>
            Compare(reference, ledger.GetValueOrDefault(reference),
                groups[reference].OrderBy(line => line.LineId, StringComparer.Ordinal).ToArray())).ToArray();
        int exceptions = items.Count(i => i.Classification == "exception");
        int matched = items.Count(i => i.Classification == "matched");
        long expected = items.Sum(i => i.ExpectedCents);
        long reported = items.Sum(i => i.ReportedCents);
        string status = exceptions > 0 ? "needs_review" : matched == 0 ? "no_postings" : "balanced";
        var totals = new Totals(items.Length, matched, items.Length - exceptions - matched, exceptions,
            batch.Statement.Length - statement.Count, statement.Count, expected, reported, checked(reported - expected));
        return new Report(property, "USD", Policy, status, totals, items);
    }
}
