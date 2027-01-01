# StayPilot Settlement Review

**In development · Local integration lab · C# and ASP.NET Core 10**

[Español](README.es.md) · [46-second recording](docs/demo.mp4) · [OpenAPI](contract/openapi.json) · [Observed evidence](docs/evidence.md) · [Study guide](docs/study.md)

[English captions](docs/demo.en.vtt) · [Subtítulos en español](docs/demo.es.vtt) · [StayPilot · Compatible source](https://github.com/diegomera1/staypilot/tree/cd208925b0bf6e66adebd4403dc953a744f375f5)

A booking ledger and a statement both total $482.70. One deposit is missing and a second reference has the same amount. Comparing only the totals would clear an incorrect batch. This service reviews every movement by property, reference, type and exact cents. A human can flag discrepancies without changing any payment.

![Offsetting discrepancies and separate follow-up list](docs/images/flagged.png)

## Local training

Use Bash, Docker Compose with Linux containers and Python 3.9 or later. The first build downloads public images and dependencies. No .NET installation, Cloudflare credentials, payment account or bank connection is required.

```sh
bash scripts/demo.sh
```

Open [the local desk](http://127.0.0.1:6220/). Switch between Casa Bruma and Río Claro Camp. Try **Wrong reference**, **Duplicate refund**, **One cent drift** and **Exact match**. Check the **Exceptions** view, expand a row, flag it and save a review note. The complete JSON report stays unchanged. Use Control+C to stop the demo, then `docker compose down` to remove the local containers.

[Full comparison](docs/images/comparison.png) · [Refund exception](docs/images/refund.png) · [Mobile layout](docs/images/mobile.png)

## Engineering walkthrough

![Equal totals, different movements](docs/decision.en.svg)

Compare the offsetting discrepancies before reconciling. Inspect each reference, transaction type and amount in integer cents. The connector supplies fictional records. Review flags never alter the booking ledger.

[Reproduce the checks](docs/evidence.md) · [Study guide](docs/study.md) · [AI assistance](docs/AI-ASSISTANCE.md)

## Architecture

```mermaid
flowchart LR
  Rails[StayPilot local simulator] -->|Read two demo ledgers| Client[Python adapter]
  Fixture[Independent CSV controls] --> Client
  Client -->|Scoped aliases and cents| Auth[ASP.NET Core service identity]
  Auth --> Input[Bounded strict JSON]
  Input --> Engine[C# reconciliation]
  Engine --> Output[Private JSON report]
  Examples[Training batches] --> Engine
  Engine -->|Built-in examples only| Desk[Razor Pages]
  Desk --> Flags[Tab-local review note]
```

The API holds no client balance or durable review state. It never performs a charge, refund or write to Rails. Successful input and error examples are validated against the [OpenAPI file](contract/openapi.json). Browser examples are separately defined training data and are never populated from submitted batches.

| Route | Use |
| --- | --- |
| `GET /api/health` | Local service identifier |
| `GET /api/v1/examples/{property}/{scenario}` | Built-in JSON download |
| `POST /api/v1/properties/{property}/reconciliations` | Read-only comparison with a separate local bearer identity for each property |

Service credentials live under `.local/service.env`. The setup utility generates them and keeps them out of Git. Do not use real credentials or copy customer names, complete payments or banking records into the examples.

## Optional Rails integration

Run the linked StayPilot revision on port 6211 with its fresh synthetic seed and billing simulator. Use a disposable, unmodified fixture instance. The adapter checks the number of bookings and payments and discards customer details. From this repository, with the review service on port 6220, run the following command.

```sh
python3 scripts/staypilot.py
```

Expected starting controls are [27 precomputed rows](fixtures/settlements.csv). The adapter compares the API result to the fixed export. It also submits a deliberately relabeled in-memory statement and verifies that a missing row plus an orphan are detected even though the net is unchanged.

To reproduce the refund test in a disposable StayPilot simulator, select the Casa Bruma manager, locate the cancelled booking for unit 103 with a $58.80 deposit and simulate its full refund once. Run the adapter again. The original statement now fails with one missing refund. Then run `python3 scripts/staypilot.py --refunded` to include the [independent refund line](fixtures/refunds.csv). No connector command issues refunds. The [evidence record](docs/evidence.md) includes actual examples of each result.

## Verify in isolation

Use Node 24.22.3 and a local Chromium installation. You can set `PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH` to an installed Chrome instead of installing a browser with Playwright.

```sh
npm ci --ignore-scripts
npx playwright install chromium
bash scripts/check.sh
```

The script runs Python tests, source formatting, a separate Compose project on port 6420 and browser/API tests. Building the application restores the locked .NET graph, checks whitespace, compiles with warnings treated as errors, runs MSTest and publishes into a local image. The optional Rails round trip is a separate procedure.

Local cloud cost was USD 0. The service has no real settlement ingestion, payouts, partial refunds, dispute handling, accounting approvals, fees, foreign exchange, tax treatment or production identity provider. Hosting .NET would require separately approved compute.

[Design and tradeoffs](docs/adr/001-settlements.md) · [Security](SECURITY.md) · [Contributing](CONTRIBUTING.md) · [AI assistance](docs/AI-ASSISTANCE.md). Original code and examples use [MIT](LICENSE). [Manrope](src/wwwroot/fonts/manrope.txt) and [Newsreader](src/wwwroot/fonts/newsreader.txt) retain their respective licenses.
