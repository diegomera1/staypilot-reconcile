namespace StayPilot.Review;

public sealed record LedgerLine(
    string Reference, string Kind, string State, long AmountCents, string Currency, string? Parent);

public sealed record StatementLine(
    string LineId, string Reference, string Kind, long AmountCents, string Currency);

public sealed record Batch(string Source, LedgerLine[] Ledger, StatementLine[] Statement);

public sealed record Detail(
    string Reference, string? ExpectedKind, string? Parent, string? LedgerState,
    long ExpectedCents, long ReportedCents, long DifferenceCents,
    string Classification, string[] Reasons, StatementLine[] Lines);

public sealed record Totals(
    int References, int Matched, int Excluded, int Exceptions, int IgnoredReplays,
    int PostedLines, long ExpectedCents, long ReportedCents, long DifferenceCents);

public sealed record Report(
    string Property, string Currency, string Policy, string Status, Totals Totals, Detail[] Items);

public sealed class BatchError(string code, bool conflict = false) : Exception(code)
{
    public string Code { get; } = code;
    public bool Conflict { get; } = conflict;
}
