namespace StayPilot.Review;

/// <summary>Small fixed batches for the dashboard. Live requests never feed this class.</summary>
public static class Training
{
    public sealed record Scenario(string Key, string Name, string Description);

    public static readonly Scenario[] Scenarios =
    [
        new("offset","Wrong reference","An equal amount moved to a reference with no matching reservation."),
        new("duplicate","Duplicate refund","A second settlement line appeared for one refund. A separate replay kept its original line ID."),
        new("cent","One cent drift","A single settlement differs from the ledger by one cent."),
        new("clean","Exact match","All unique postings match. One identical export line appears twice.")
    ];

    public static bool Allowed(string property, string scenario) =>
        (property is "BRUMA" or "RIO") && Scenarios.Any(example => example.Key == scenario);

    private static Batch MakeBatch(string property, string scenario)
    {
        if (!Allowed(property, scenario)) throw new ArgumentException("Unknown training batch");
        LedgerLine Capture(int number, long cents, string purpose = "deposit") =>
            new($"{property}-P{number}", purpose, "paid", cents, "USD", null);
        var capture = property == "BRUMA" ? Capture(330, 5880) : Capture(910, 7500);
        var cancelled = new LedgerLine(capture.Reference.Replace("-P", "-R", StringComparison.Ordinal), "refund", "succeeded",
            capture.AmountCents, "USD", capture.Reference);
        LedgerLine[] ledger = property == "BRUMA"
            ? [Capture(110, 10080), Capture(111, 23520, "balance"), Capture(120, 7560), Capture(210, 7110), capture, cancelled]
            : [Capture(510, 8880), Capture(610, 14310), capture, cancelled];
        var lines = ledger.Select((line, i) =>
            new StatementLine($"{property}-L{101 + i}", line.Reference, line.Kind, line.AmountCents, line.Currency)).ToList();
        switch (scenario)
        {
            case "offset":
                lines[0] = lines[0] with { Reference = $"{property}-P999" };
                break;
            case "duplicate":
                var secondRefund = lines[^1] with { LineId = $"{property}-L204" };
                lines.Add(lines[0]);
                lines.Add(secondRefund);
                break;
            case "cent":
                lines[1] = lines[1] with { AmountCents = lines[1].AmountCents + 1 };
                break;
            case "clean":
                lines.Add(lines[0]);
                break;
        }
        return new Batch("simulator", ledger, [.. lines]);
    }

    public static Report Run(string property, string scenario) =>
        SettlementReview.Evaluate(property, MakeBatch(property, scenario));

    public static IResult Download(string property, string scenario, HttpContext context)
    {
        if (!Allowed(property, scenario)) return Results.Json(new { error = "unknown_example" }, statusCode: 404);
        context.Response.Headers.ContentDisposition = $"attachment; filename=\"{property}-{scenario}-report.json\"";
        return Results.Ok(Run(property, scenario));
    }
}
