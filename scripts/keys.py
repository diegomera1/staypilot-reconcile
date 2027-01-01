"""Create private local-only fixture keys, once. Never print their values."""
import os
import re
import secrets
from pathlib import Path

DIRECTORY = Path(__file__).resolve().parents[1] / ".local"
FILE = DIRECTORY / "service.env"
TEAMS = ["bruma","rio"]


def name(team):
    return f"REVIEW_{team.upper()}_KEY"


def load():
    if FILE.is_symlink() or DIRECTORY.is_symlink():
        raise SystemExit("Refusing to follow a settings link")
    if os.name != "nt" and FILE.stat().st_mode & 0o077:
        raise SystemExit("Keep .local/service.env private with mode 0600")
    data = dict(line.split("=", 1) for line in FILE.read_text().splitlines())
    result = {team: data.get(name(team), "") for team in TEAMS}
    if not all(re.fullmatch("[a-f0-9]{64}", key) for key in result.values()):
        raise SystemExit("Invalid service identity file")
    if len(set(result.values())) != len(TEAMS):
        raise SystemExit("Use distinct service identities")
    return result


def setup():
    if FILE.is_symlink() or DIRECTORY.is_symlink():
        raise SystemExit("Refusing to follow a settings link")
    DIRECTORY.mkdir(mode=0o700, exist_ok=True)
    values = "".join(f"{name(t)}={secrets.token_hex(32)}\n" for t in TEAMS)
    try:
        fd = os.open(FILE, os.O_CREAT | os.O_WRONLY | os.O_EXCL, 0o600)
    except FileExistsError:
        pass
    else:
        with os.fdopen(fd, "w") as fh:
            fh.write(values)
    load()
    print("Two local service identities are configured.")


if __name__ == "__main__":
    setup()
