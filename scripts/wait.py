"""Wait for the local container to be ready. Do not follow redirects or accept other apps."""
import sys
import time
from loopback import Local

server = Local(int(sys.argv[1]))
for attempt in range(80):
    try:
        payload = server.call("/api/health")
        if payload != {"service": "staypilot-reconcile", "status": "ok"}:
            raise SystemExit("Unexpected server at the selected port.")
        print("Local container ready.")
        break
    except (OSError, RuntimeError, ValueError):
        time.sleep(0.5)
else:
    raise SystemExit("The local container did not become ready.")
