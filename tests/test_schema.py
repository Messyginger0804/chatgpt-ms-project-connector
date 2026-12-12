"""Contract-only checks; these do not run Microsoft Project."""
import copy
import json
from decimal import Decimal
from pathlib import Path
import unittest

from jsonschema import Draft202012Validator, FormatChecker

ROOT = Path(__file__).resolve().parents[1]
SCHEMA = json.loads((ROOT / "contracts/schedule-v1.schema.json").read_text())
VALIDATOR = Draft202012Validator(SCHEMA, format_checker=FormatChecker())


def fixture(name="basic"):
    return json.loads((ROOT / f"fixtures/{name}.json").read_text())


class ScheduleSchemaTests(unittest.TestCase):
    def test_schema_is_valid(self):
        Draft202012Validator.check_schema(SCHEMA)

    def test_examples_validate(self):
        for path in sorted((ROOT / "fixtures").glob("*.json")):
            with self.subTest(path=path.name):
                VALIDATOR.validate(json.loads(path.read_text()))

    def test_labor_and_materials_are_separate(self):
        schedule = fixture("labor-materials")
        resources = {r["id"]: r for r in schedule["resources"]}
        labor, material = schedule["assignments"]
        self.assertEqual(Decimal(labor["workHours"]) * Decimal(resources[labor["resourceId"]]["hourlyRate"]), Decimal("500.00"))
        self.assertEqual(Decimal(material["quantity"]) * Decimal(resources[material["resourceId"]]["unitRate"]), Decimal("75.00"))
        self.assertEqual(schedule["currency"], {"code": "USD", "decimalPlaces": 2})
        self.assertNotIn("cost", schedule["tasks"][0])

    def test_invalid_shapes_have_field_paths(self):
        cases = [
            (lambda s: s.update(schemaVersion="2.0"), ["schemaVersion"]),
            (lambda s: s.update(startDate="2027-02-30"), ["startDate"]),
            (lambda s: s.update(projectRowId=1), []),
            (lambda s: s["tasks"][1]["duration"].update(unit="months"), ["tasks", 1, "duration", "unit"]),
            (lambda s: s["tasks"][1]["duration"].update(value="-1"), ["tasks", 1, "duration", "value"]),
            (lambda s: s["resources"][0].update(hourlyRate=50), ["resources", 0, "hourlyRate"]),
            (lambda s: s["assignments"][0].update(quantity="3"), ["assignments", 0]),
            (lambda s: s["tasks"][0].update(duration={"value": "1", "unit": "hours"}), ["tasks", 0]),
        ]
        for mutate, expected_path in cases:
            with self.subTest(path=expected_path):
                schedule = copy.deepcopy(fixture("labor-materials"))
                mutate(schedule)
                self.assertTrue(any(list(error.path) == expected_path for error in VALIDATOR.iter_errors(schedule)))

    def test_missing_essential_information_fails(self):
        for key in SCHEMA["required"]:
            with self.subTest(key=key):
                schedule = fixture()
                del schedule[key]
                self.assertFalse(VALIDATOR.is_valid(schedule))

    def test_multi_phase_fixture_has_separate_leaf_costs_and_calendar_exception(self):
        schedule = fixture("multi-phase")
        resources = {r["id"]: r for r in schedule["resources"]}
        labor = Decimal("0")
        material = Decimal("0")
        for assignment in schedule["assignments"]:
            resource = resources[assignment["resourceId"]]
            if assignment["kind"] == "work":
                labor += Decimal(assignment["workHours"]) * Decimal(resource["hourlyRate"])
            else:
                material += Decimal(assignment["quantity"]) * Decimal(resource["unitRate"])
        self.assertEqual((labor, material, labor + material), (Decimal("900.00"), Decimal("75.00"), Decimal("975.00")))
        self.assertEqual({d["type"] for d in schedule["dependencies"]}, {"FS", "SS", "FF"})
        self.assertIn({"date": "2027-01-05", "intervals": []}, schedule["calendars"][0]["exceptions"])
        self.assertEqual(sum(t["kind"] == "summary" for t in schedule["tasks"]), 3)
        self.assertEqual(sum(t["kind"] == "milestone" for t in schedule["tasks"]), 2)


if __name__ == "__main__":
    unittest.main()
