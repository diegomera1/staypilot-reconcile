using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StayPilot.Review;

public sealed class Dashboard : PageModel
{
    public Training.Scenario Scenario { get; private set; } = null!;
    public Report Report { get; private set; } = null!;
    public string ViewMode { get; private set; } = "all";
    public Detail[] Visible { get; private set; } = [];
    public string Label => Report.Property == "BRUMA" ? "Casa Bruma" : "Río Claro Camp";
    public string ReportUrl => $"/api/v1/examples/{Report.Property}/{Scenario.Key}";
    public string Link(string? property = null, string? batch = null, string view = "all") =>
        $"/?property={property ?? Report.Property}&batch={batch ?? Scenario.Key}&view={view}";

    public IActionResult OnGet(string property = "BRUMA", string batch = "offset", string view = "all")
    {
        if (!Training.Allowed(property, batch) || view is not ("all" or "exception" or "matched"))
            return BadRequest();
        Report = Training.Run(property, batch);
        Scenario = Training.Scenarios.Single(sample => sample.Key == batch);
        ViewMode = view;
        Visible = Report.Items.Where(d => view == "all" || d.Classification == view)
            .OrderBy(d => d.Classification == "exception" ? 0 : 1)
            .ThenBy(d => d.Reference, StringComparer.Ordinal)
            .ToArray();
        return Page();
    }

    public static string Money(long cents, bool signed = false) =>
        (cents < 0 ? "−" : signed && cents > 0 ? "+" : "") + "$" + (Math.Abs((decimal)cents) / 100m).ToString("N2", CultureInfo.InvariantCulture);

    public static string Kind(string? kind) => kind switch
    {
        "deposit" => "Deposit",
        "balance" => "Balance",
        "refund" => "Refund",
        _ => "Unlinked"
    };

    public static string Issue(string code) => code switch
    {
        "orphan" => "Unlinked line",
        "missing" => "Missing line",
        "multiple_postings" => "Two postings",
        "amount_mismatch" => "Amount differs",
        "kind_mismatch" => "Type differs",
        "manual_review" => "Check ledger",
        "unsettled_posting" => "Not settled",
        _ => "Matched"
    };

    public static string NextStep(string code) => code switch
    {
        "orphan" => "Locate the original movement before assigning this line to a booking.",
        "missing" => "Check the statement for a different reference or a delay in reporting.",
        "multiple_postings" => "Two different line IDs reference one movement. Verify the provider evidence before taking action.",
        "amount_mismatch" => "Compare the amount in cents against the original booking record.",
        "kind_mismatch" => "Check whether this is a deposit, balance or refund.",
        "manual_review" => "Confirm the state of the original ledger entry.",
        "unsettled_posting" => "Check the provider result before treating this movement as settled.",
        _ => "The movement type and amount agree with a single statement posting."
    };
}
