# Verification record

1 January 2027 UTC, application review revision `c14c997`. The original Rails project remained at `28ccc2d`. All data was synthetic.

| Check | Evidence |
| --- | --- |
| Runtime | Docker 29.5.2, Linux ARM64, SDK 10.0.405, ASP.NET Core 10.0.16, non-root runtime user 1654 and read-only application filesystem |
| Clean build | An independent Git archive with a new test Compose name, fresh service identities and a lock-based Node install passed `bash scripts/check.sh`. Dependency and container caches were available. |
| C# | 20 MSTest checks passed, no failures or skips. Fourteen domain checks and six API checks. Includes 100 deterministic reorderings and a scoped 20-request concurrent case. |
| Python | Six tests passed for independent controls, private field filtering, chronology, provider refusal and session handling. |
| Browser and contract | Eight Playwright tests passed. Three OpenAPI operations, eight built-in downloads, wrong property, stale tab data, summary discrepancy, private note export, keyboard-only operation and no-script mode. |
| Layout and accessibility | Widths 320, 390, 620, 891, 1280 and 1440 CSS pixels. No matched axe violations on four selected states. No human screen reader certification. |
| Dependency review | No OSV matches for the 40 resolved NuGet and 22 npm package/version pairs at the time. npm audit returned zero findings. OS packages and unknown vulnerabilities remain outside this check. |

The runtime may report ephemeral data-protection storage during startup in a read-only container. The demo does not depend on persisted session keys. Service identities are separate, generated for the local test and excluded from Git. No real bank, processor, credentials, external mail, account creation or cloud deployment was involved.

## Rails comparison

A clean PostgreSQL instance with a private Unix socket was seeded on a separate local port. The connector read four demo identity choices and used the two manager sessions. No original UUID, guest name, booking record or session value is included in the exports. The [mapping rules](adr/001-settlements.md) explain how the fixed CSV was prepared before comparison.

| Phase | Result |
| --- | --- |
| [Initial snapshot](../results/initial.json) | Casa Bruma matched 24 rows for $2,316.10. Río Claro matched three rows for $306.90. Both had zero net difference. |
| Wrong reference | A relabeled in-memory statement line produced one missing row and one orphan despite zero net difference. Both property credentials were also tried against the other property and returned 401. |
| [Omitted refund](../results/unreported.json) | A full $58.80 refund was simulated in the isolated Rails fixture. Reusing its idempotency key yielded the same result twice. Comparing with the initial statement found one missing BRUMA-R330 row and +5,880 cents. |
| [Corrected statement](../results/refunded.json) | The independent refund brought Casa Bruma to 25 matched movements for $2,257.30. Río Claro remained unchanged. A second refund line with a different identity triggered a −5,880 cent discrepancy. |

The supplemental test altered statement data in memory only. The local source adapter opens and closes demo sessions and makes no payment requests. A controlled refund was exercised separately in the disposable Rails simulator, which was shut down and removed after verification.

## Limits

These are engineering checks on small fictional snapshots. The 46-second [demonstration](demo.mp4) shows the separate interactive training set. It is independent of the larger Rails fixture. It does not establish production reliability, financial correctness outside this model or tax compliance. A hosted GitHub workflow has not run. For reproduction use the [README](../README.md).
