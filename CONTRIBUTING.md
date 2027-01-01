# Contributing to StayPilot Settlement Review

Start with the English or Spanish README and the architecture decision records. Open a focused branch. Describe the failing case first, then implement the smallest change that fixes it. Include a negative test and a short note on the tradeoff. Keep user-facing changes keyboard accessible, verify a narrow viewport, and use fictional fixtures.

## Local gates

Use Docker Compose for local Linux containers, Python 3.9 or later, Node 24.22.3 and a Chromium browser. Follow `README.md` and run `bash scripts/check.sh`. The build restores locked packages, checks whitespace, treats compiler warnings as errors and runs the .NET tests. Add a negative test for every new movement rule. Keep the statement controls independent of the finance API.

Keep lockfiles in sync. Use a separate database or local state for tests. Never run cleanup scripts against shared resources. Document any AI assistance, the code you inspected yourself, the checks you ran, and what remains unverified. Commit messages should describe an actual change. Do not publish packages, data or deployments from CI.
