"""Compare two synthetic Rails ledgers with an independent, fixed CSV. No payment write operations."""
import argparse
import csv
from datetime import date, timedelta
import json
from pathlib import Path

import keys
from loopback import Local

ROOT = Path(__file__).resolve().parents[1]
PROPERTIES = {"BRUMA": "Casa Bruma", "RIO": "Río Claro Camp"}
UNITS = ["101", "102", "103", "104", "C1", "C2", "C3", "T1", "T2", "T3"]
SESSION = "/api/v1/session"


def statement(code, refunded):
    files = ["settlements.csv"]
    if refunded:
        files.append("refunds.csv")
    values = []
    for filename in files:
        with (ROOT / "fixtures" / filename).open(encoding="utf-8", newline="") as fp:
            for row in csv.DictReader(fp):
                if row.pop("property") != code:
                    continue
                row["amountCents"] = int(row["amountCents"])
                values.append(row)
    return values


def references(bookings):
    # Scoped ordinal labels only. UUIDs and guest details never leave the read adapter.
    ordered = sorted(bookings, key=lambda value: (value["room_code"], value["check_in"]))
    position = {}
    aliases = {}
    for entry in ordered:
        unit = UNITS.index(entry["room_code"]) + 1
        rank = position.get(unit, 0) + 1
        if rank > 9 or entry["id"] in aliases:
            raise ValueError("Unexpected fixture identifier")
        position[unit] = rank
        aliases[entry["id"]] = unit * 100 + rank * 10
    return aliases


def trim(code, bookings, payments):
    refs = references(bookings)
    ledger = []
    for payment in payments:
        if payment["provider"] != "simulator" or payment["currency"] != "USD":
            raise ValueError("Only the local USD simulator is supported")
        kind = payment["purpose"]
        if kind not in {"deposit", "balance"}:
            raise ValueError("Invalid movement")
        number = refs[payment["booking_id"]] + int(kind == "balance")
        ref = f"{code}-P{number}"
        ledger.append({"reference": ref, "kind": kind, "state": payment["state"],
                       "amountCents": payment["amount_cents"], "currency": "USD", "parent": None})
        refund = payment["refund"]
        if refund is not None:
            ledger.append({"reference": f"{code}-R{number}", "kind": "refund",
                           "state": refund["state"], "amountCents": refund["amount_cents"],
                           "currency": "USD", "parent": ref})
    return sorted(ledger, key=lambda value: value["reference"])


def read_fixture(code, port):
    src = Local(port)
    session = src.call(SESSION)
    if session["billing_mode"] != "simulator":
        raise RuntimeError("Only the local simulator is supported")
    selected = [row for row in session["demo_accounts"]
                if row["role"] == "manager" and row["property"] == PROPERTIES[code]]
    if len(selected) != 1:
        raise RuntimeError("Unexpected fixture profile")
    login = src.call(SESSION, {"demo_id": selected[0]["id"]}, headers={"X-CSRF-Token": session["csrf"]})
    try:
        if (login["billing_mode"] != "simulator" or login["actor"]["role"] != "manager"
                or login["property"]["code"] != code or login["property"]["currency"] != "USD"):
            raise RuntimeError("Wrong profile, property or payment mode")
        today = date.fromisoformat(login["property"]["today"])
        start, end = today - timedelta(days=180), today + timedelta(days=180)
        bookings = src.call(f"/api/v1/bookings?from={start}&to={end}")["bookings"]
        pay = src.call("/api/v1/payments")["payments"]
        if (len(bookings), len(pay)) != {"BRUMA": (22, 24), "RIO": (3, 3)}[code]:
            raise RuntimeError("Expected an untouched StayPilot training database.")
        return trim(code, bookings, pay)
    finally:
        src.call(SESSION, {}, method="DELETE", headers={"X-CSRF-Token": login["csrf"]})


def compare(code, ledger, expected, api, tokens):
    route = f"/api/v1/properties/{code}/reconciliations"
    batch = {"source": "simulator", "ledger": ledger, "statement": expected}
    headers = {"Authorization": "Bearer " + tokens[code.lower()]}
    initial = api.call(route, batch, headers=headers)
    if api.call(route, batch, headers=headers) != initial:
        raise RuntimeError("Replayed batch produced a different result")
    other = "bruma" if code == "RIO" else "rio"
    api.call(route, batch, headers={"Authorization": "Bearer " + tokens[other]}, expected=401)
    if initial["property"] != code:
        raise RuntimeError("Unexpected scope")

    # Change only the in-memory test extract. Leave the Rails ledger untouched.
    transfer = {**expected[0], "reference": code + "-P999999"}
    offset = {**batch, "statement": [transfer, *expected[1:]]}
    altered = api.call(route, offset, headers=headers)
    errors = [item for item in altered["items"] if item["classification"] == "exception"]
    labels = sorted(reason for item in errors for reason in item["reasons"])
    proof = {"property": code, "status": initial["status"], "totals": initial["totals"],
             "replayMatched": True, "wrongCredential": 401, "changedReference": labels,
             "differenceAfterSwap": altered["totals"]["differenceCents"]}
    if initial["status"] != "balanced":
        proof["unmatched"] = [{"reference": row["reference"], "reasons": row["reasons"]}
                              for row in initial["items"] if row["classification"] == "exception"]
        return proof
    if labels != ["missing", "orphan"] or proof["differenceAfterSwap"] != 0:
        raise RuntimeError("Offsetting errors went undetected.")
    if code == "BRUMA" and expected[-1]["kind"] == "refund":
        second = {**expected[-1], "lineId": "BRUMA-L9001"}
        dupe = api.call(route, {**batch, "statement": [*expected, second]}, headers=headers)
        if (dupe["totals"]["differenceCents"] != -5880
                or not any("multiple_postings" in r["reasons"] for r in dupe["items"])):
            raise RuntimeError("Unexpected duplicate refund result")
        proof["duplicateRefundDifferenceCents"] = dupe["totals"]["differenceCents"]
    return proof


def integrate(port, service_port, refunded):
    tokens = keys.load()
    dst = Local(service_port)
    if dst.call("/api/health") != {"service": "staypilot-reconcile", "status": "ok"}:
        raise RuntimeError("Wrong service")
    return [compare(code, read_fixture(code, port), statement(code, refunded), dst, tokens)
            for code in PROPERTIES]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=int, choices=(6211, 6411), default=6211)
    parser.add_argument("--service", type=int, default=6220)
    parser.add_argument("--refunded", action="store_true", help="Include the precomputed refund row.")
    args = parser.parse_args()
    try:
        results = integrate(args.source, args.service, args.refunded)
    except (OSError, ValueError, RuntimeError, KeyError) as exc:
        raise SystemExit(f"Connector stopped ({type(exc).__name__}). Use the two local simulators and fresh seed data.") from None
    print(json.dumps(results, indent=2))
    if any(r["status"] != "balanced" for r in results):
        raise SystemExit(1)
