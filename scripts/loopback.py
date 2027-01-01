"""Small bounded HTTP client for loopback-only demonstration services. No system proxy."""
from http.client import HTTPConnection
from http.cookies import SimpleCookie
import json
from urllib.parse import urlsplit


class Local:
    def __init__(self, port: int):
        if not 1024 <= port <= 65535:
            raise ValueError("Use an unprivileged local port.")
        self.port = port
        self.origin = f"http://127.0.0.1:{port}"
        self.jar = SimpleCookie()

    def target(self, location: str) -> str:
        url = urlsplit(location)
        if (url.netloc or url.scheme) and f"{url.scheme}://{url.netloc}" != self.origin:
            raise ValueError("External redirect rejected")
        if not url.path.startswith("/") or url.path.startswith("//") or url.fragment:
            raise ValueError("Invalid local redirect")
        return url.path + (("?" + url.query) if url.query else "")

    def call(self, path, data=None, *, method=None, expected=200, headers=None):
        target = self.target(path)
        connection = HTTPConnection("127.0.0.1", self.port, timeout=10)
        method = method or ("POST" if data is not None else "GET")
        actual = {"Accept": "application/json", "Origin": self.origin, **(headers or {})}
        if self.jar:
            actual["Cookie"] = self.jar.output(header="", sep="; ").strip()
        payload = None
        if data is not None:
            payload = json.dumps(data, separators=(",", ":")).encode()
            actual["Content-Type"] = "application/json"
        try:
            connection.request(method, target, body=payload, headers=actual)
            res = connection.getresponse()
            if res.status != expected:
                raise RuntimeError(f"Local request returned HTTP {res.status}, expected {expected}")
            for name, value in res.getheaders():
                if name.lower() == "set-cookie":
                    self.jar.load(value)
            if expected == 303:
                return self.target(res.getheader("Location", ""))
            raw = res.read(2_000_001)
            if len(raw) > 2_000_000:
                raise ValueError("Local response too large")
            return json.loads(raw) if raw else None
        finally:
            connection.close()
