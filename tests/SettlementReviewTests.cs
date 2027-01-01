using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StayPilot.Review;

namespace Tests;

[TestClass]
public sealed class SettlementReviewTests
{
    private static readonly LedgerLine Deposit = new("BRUMA-P1", "deposit", "paid", 5000, "USD", null);
    private static readonly LedgerLine Refund = new("BRUMA-R1", "refund", "succeeded", 5000, "USD", "BRUMA-P1");
    private static readonly StatementLine Sale = new("BRUMA-L1", "BRUMA-P1", "deposit", 5000, "USD");
    private static readonly StatementLine Return = new("BRUMA-L2", "BRUMA-R1", "refund", 5000, "USD");

    private static Report Run(LedgerLine[] ledger, StatementLine[] statement) =>
        SettlementReview.Evaluate("BRUMA", new("simulator", ledger, statement));

    private static void Invalid(string code, LedgerLine[] ledger, StatementLine[] statement) =>
        Assert.AreEqual(code, Assert.ThrowsExactly<BatchError>(() => Run(ledger, statement)).Code);

    [TestMethod]
    public void ParentAfterRefundIsValidAndNetIsZero()
    {
        var result = Run([Refund, Deposit], [Return, Sale]);
        Assert.AreEqual("balanced", result.Status);
        Assert.AreEqual(2, result.Totals.Matched);
        Assert.AreEqual(0L, result.Totals.ExpectedCents);
        Assert.AreEqual(0L, result.Totals.ReportedCents);
        Assert.AreEqual(-5000L, result.Items[1].ReportedCents);
        Assert.AreEqual(Deposit.Reference, result.Items[1].Parent);
    }

    [TestMethod]
    public void ReplayingTheExactSameLineDoesNotAddMoney()
    {
        var result = Run([Deposit], [Sale, Sale, Sale]);
        Assert.AreEqual(2, result.Totals.IgnoredReplays);
        Assert.AreEqual(1, result.Totals.PostedLines);
        Assert.AreEqual(5000L, result.Totals.ReportedCents);
        Assert.AreEqual("balanced", result.Status);
    }

    [TestMethod]
    public void SecondRefundIdCountsAsAnotherPostingAndRaisesAnException()
    {
        var duplicate = Return with { LineId = "BRUMA-L3" };
        var result = Run([Deposit, Refund], [Sale, Return, duplicate]);
        Assert.AreEqual(0, result.Totals.IgnoredReplays);
        Assert.AreEqual(-5000L, result.Totals.DifferenceCents);
        Assert.AreEqual("multiple_postings", result.Items[1].Reasons.Single());
        Assert.AreEqual("needs_review", result.Status);
    }

    [TestMethod]
    public void ConflictingLineIdsAndRepeatedLedgerIdsFailAtomically()
    {
        var problem = Assert.ThrowsExactly<BatchError>(() => Run([Deposit], [Sale, Sale with { AmountCents = 4999 }]));
        Assert.IsTrue(problem.Conflict);
        Assert.AreEqual("conflicting_line_id", problem.Code);
        Invalid("duplicate_ledger_reference", [Deposit, Deposit], [Sale]);
    }

    [TestMethod]
    public void NetZeroCanStillHideAMissingMovementAndAnOrphan()
    {
        var result = Run([Deposit], [Sale with { Reference = "BRUMA-P2" }]);
        Assert.AreEqual(0L, result.Totals.DifferenceCents);
        Assert.AreEqual(2, result.Totals.Exceptions);
        Assert.AreEqual("needs_review", result.Status);
        Assert.AreEqual("missing", result.Items[0].Reasons.Single());
        Assert.AreEqual("orphan", result.Items[1].Reasons.Single());
    }

    [TestMethod]
    public void SameMagnitudeWithDifferentMovementTypeNeedsInvestigation()
    {
        var balance = Run([Deposit], [Sale with { Kind = "balance" }]);
        Assert.AreEqual("kind_mismatch", balance.Items[0].Reasons.Single());
        Assert.AreEqual(0L, balance.Totals.DifferenceCents);
        var opposite = Run([Deposit], [Sale with { Kind = "refund" }]);
        Assert.AreEqual(-10000L, opposite.Totals.DifferenceCents);
        Assert.AreEqual("needs_review", opposite.Status);
    }

    [TestMethod]
    public void OneCentDifferenceIsNotRoundedAway()
    {
        var result = Run([Deposit], [Sale with { AmountCents = 5001 }]);
        Assert.AreEqual(1L, result.Totals.DifferenceCents);
        Assert.AreEqual("amount_mismatch", result.Items[0].Reasons.Single());
    }

    [TestMethod]
    public void AnEmptyExportNeverReportsACompletedReconciliation()
    {
        Assert.AreEqual("no_postings", Run([], []).Status);
        foreach (var state in new[] { "failed", "pending" })
        {
            var waiting = Deposit with { State = state };
            var report = Run([waiting], []);
            Assert.AreEqual("no_postings", report.Status);
            Assert.AreEqual(1, report.Totals.Excluded);
            Assert.AreEqual("unsettled_posting", Run([waiting], [Sale]).Items[0].Reasons.Single());
        }
    }

    [TestMethod]
    public void CapturedAndUnconfirmedReviewAmountsFollowRailsSemantics()
    {
        var payments = Run([Deposit with { State = "review" }, Refund with { State = "review" }], [Sale]);
        Assert.AreEqual(5000L, payments.Totals.ExpectedCents);
        Assert.AreEqual(2, payments.Totals.Exceptions);
        Assert.IsTrue(payments.Items.All(item => item.Reasons.Contains("manual_review")));
        Assert.AreEqual(0L, payments.Items[1].ExpectedCents);
    }

    [TestMethod]
    public void ParentMustBeACapturedPaymentForTheExactSameAmount()
    {
        Invalid("invalid_parent", [Refund], []);
        Invalid("invalid_parent", [Deposit with { State = "failed" }, Refund], []);
        Invalid("invalid_parent", [Deposit, Refund with { AmountCents = 2500 }], []);
        Invalid("invalid_parent", [Deposit, Refund with { Parent = "RIO-P1" }], []);
        Invalid("multiple_refunds", [Deposit, Refund, Refund with { Reference = "BRUMA-R2" }], []);
    }

    [TestMethod]
    public void PropertyScopeIsMandatoryOnLedgerStatementAndLineId()
    {
        Invalid("invalid_reference", [Deposit with { Reference = "RIO-P1" }], []);
        Invalid("invalid_reference", [Deposit], [Sale with { Reference = "RIO-P1" }]);
        Invalid("invalid_line_id", [Deposit], [Sale with { LineId = "RIO-L1" }]);
        Invalid("invalid_reference", [Deposit with { Reference = "BRUMA-P1\n" }], []);
        var source = Assert.ThrowsExactly<BatchError>(() => SettlementReview.Evaluate("BRUMA", new("stripe_test", [Deposit], [Sale])));
        Assert.AreEqual("simulator_required", source.Code);
    }

    [TestMethod]
    public void InvalidAmountsCurrencyAndStatesAreRejected()
    {
        foreach (var cents in new[] { 0L, -1L, SettlementReview.MaximumCents + 1, long.MaxValue })
        {
            Invalid("invalid_amount", [Deposit with { AmountCents = cents }], []);
            Invalid("invalid_amount", [Deposit], [Sale with { AmountCents = cents }]);
        }
        Invalid("invalid_currency", [Deposit], [Sale with { Currency = "EUR" }]);
        Invalid("invalid_currency", [Deposit with { Currency = "EUR" }], []);
        Invalid("invalid_kind", [Deposit with { Kind = "other" }], []);
        Invalid("invalid_state", [Deposit with { State = "succeeded" }], []);
        Invalid("invalid_state", [Deposit, Refund with { State = "paid" }], []);
    }

    [TestMethod]
    public void MaximumBatchIsSummedExactlyWithLongIntegers()
    {
        var ids = Enumerable.Range(1, SettlementReview.MaximumRows);
        long max = SettlementReview.MaximumCents;
        var ledger = ids.Select(i => Deposit with { Reference = $"BRUMA-P{i}", AmountCents = max }).ToArray();
        var statement = ids.Select(i => Sale with { Reference = $"BRUMA-P{i}", LineId = $"BRUMA-L{i}", AmountCents = max }).ToArray();
        var report = Run(ledger, statement);
        Assert.AreEqual(500_000_000_000L, report.Totals.ExpectedCents);
        Assert.AreEqual("balanced", report.Status);
        Invalid("too_many_rows", [.. ledger, Deposit], statement);
        Invalid("too_many_rows", ledger, [.. statement, Sale]);
    }

    [TestMethod]
    public void ReorderingAndReplayingAnExportPreservesTheCanonicalReport()
    {
        var rand = new Random(86431);
        var ledger = new List<LedgerLine>();
        var statement = new List<StatementLine>();
        for (int i = 1; i <= 30; i++)
        {
            int cents = rand.Next(1, 1000000);
            ledger.Add(Deposit with { Reference = $"BRUMA-P{i}", AmountCents = cents });
            if (i % 7 != 0) statement.Add(Sale with { Reference = $"BRUMA-P{i}", LineId = $"BRUMA-L{i}", AmountCents = i % 4 == 0 ? cents + 1 : cents });
        }
        statement.Add(statement.First());
        statement.Add(statement.Last() with { LineId = "BRUMA-L130" });
        var expected = JsonSerializer.Serialize(Run([.. ledger], [.. statement]));
        for (int i = 0; i < 100; i++)
        {
            var result = Run([.. ledger.OrderBy(_ => rand.Next())], [.. statement.OrderBy(_ => rand.Next())]);
            Assert.AreEqual(expected, JsonSerializer.Serialize(result));
            Assert.AreEqual(result.Totals.DifferenceCents, result.Items.Sum(row => row.DifferenceCents));
        }
    }
}
