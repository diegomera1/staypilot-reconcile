import json
from unittest import TestCase, mock

from loopback import Local
import staypilot


def booking():
    return {"room_code": "101", "check_in": "2027-01-01", "id": "private-booking", "guest_name": "private"}


def movement():
    return {"provider": "simulator", "currency": "USD", "booking_id": "private-booking",
            "purpose": "deposit", "amount_cents": 10080, "state": "paid",
            "refund": None, "id": "private-item", "guest_name": "private-customer"}


class BridgeTest(TestCase):
    def test_csv_is_fixed_independently_of_the_api(self):
        expected = [("BRUMA", False, 24, 231610), ("BRUMA", True, 25, 225730), ("RIO", True, 3, 30690)]
        for code, after, count, cents in expected:
            values = staypilot.statement(code, after)
            self.assertEqual(count, len(values))
            self.assertEqual(cents, sum(row["amountCents"] * (-1 if row["kind"] == "refund" else 1)
                                        for row in values))
            self.assertEqual(count, len({row["lineId"] for row in values}))

    def test_sends_only_aliases_and_links_a_refund_to_its_local_parent(self):
        payment = movement()
        payment["refund"] = {"id": "private", "amount_cents": 10080, "state": "succeeded"}
        result = staypilot.trim("BRUMA", [booking()], [payment])
        self.assertNotIn("private", json.dumps(result))
        self.assertEqual([row["reference"] for row in result], ["BRUMA-P110", "BRUMA-R110"])
        self.assertEqual(result[1]["parent"], result[0]["reference"])

    def test_chronology_is_independent_of_source_order(self):
        next_one = {**booking(), "check_in": "2027-01-10", "id": "next"}
        self.assertEqual(staypilot.references([next_one, booking()]), {"next": 120, "private-booking": 110})
        with self.assertRaises(ValueError):
            staypilot.references([booking(), booking()])

    def test_refuses_unknown_or_remote_providers_and_other_currencies(self):
        for changes in ({"currency": "EUR"}, {"provider": "stripe_test"}, {"purpose": "adjustment"}):
            with self.assertRaises(ValueError):
                staypilot.trim("BRUMA", [booking()], [{**movement(), **changes}])

    def test_stops_before_sign_in_if_the_source_is_not_the_simulator(self):
        with mock.patch.object(Local, "call", return_value={"billing_mode": "stripe_test"}) as call:
            with self.assertRaises(RuntimeError):
                staypilot.read_fixture("BRUMA", 6411)
            self.assertEqual(call.call_count, 1)

    def test_closes_a_wrongly_scoped_session_without_reading_bookings(self):
        with mock.patch.object(Local, "call") as request:
            request.side_effect = [
                {"billing_mode": "simulator", "csrf": "session-test", "demo_accounts": [
                    {"role": "manager", "property": "Casa Bruma", "id": "demo"}]},
                {"billing_mode": "simulator", "actor": {"role": "manager"},
                 "property": {"code": "RIO"}, "csrf": "test"},
                None,
            ]
            with self.assertRaises(RuntimeError):
                staypilot.read_fixture("BRUMA", 6411)
            self.assertEqual(request.call_count, 3)
            self.assertEqual(request.call_args.kwargs["method"], "DELETE")
