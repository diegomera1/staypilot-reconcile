# Security policy for StayPilot Settlement Review

This repository is intended for source review and isolated demonstrations. Run it on loopback. Never expose the demo server or its sample accounts to the internet. Use only local, synthetic fixtures. Do not paste credentials or real records into issues, logs, screenshots or pull requests. Keep local settings and generated data out of Git.

## Trust boundary

Local USD simulator data only. The service has no Stripe SDK, external charging API, provider key, database writer or remote callback. The receipt is a synthetic training artifact with no fiscal or banking status. The batch API requires a different generated service credential for each synthetic property. A key for one property cannot authorize the other. An authenticated caller can still submit fabricated data under its own references. Only the browser training examples support marking a follow-up. No note is sent to the server. Keep the container behind its local loopback mapping.

## Reporting

Report concerns privately to the repository owner through an established private channel. If GitHub private vulnerability reporting is available, use it. Include the affected commit, expected and observed behavior, and a minimal synthetic regression case. Do not test anyone else’s service. If credentials are ever disclosed, notify their owner privately and arrange revocation before any cleanup.

Only the current development branch is maintained. Review security advisories and rerun negative cases before any release.
