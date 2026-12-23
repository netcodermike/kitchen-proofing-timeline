"""Verify sample output and malformed inputs with an already built project."""
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parent
COMMAND = ["dotnet", str(ROOT / "bin/Release/net8.0/App.dll")]


def run(path, expected_code=0):
    result = subprocess.run([*COMMAND, str(path)], cwd=ROOT, text=True, capture_output=True, timeout=20)
    assert result.returncode == expected_code, (result.returncode, result.stdout, result.stderr)
    return json.loads(result.stdout) if expected_code == 0 else result.stderr.strip()


def variant(data, expected_code=0):
    with TemporaryDirectory() as directory:
        path = Path(directory) / "input.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        return run(path, expected_code)


sample = json.loads((ROOT / "sample.json").read_text(encoding="utf-8"))
report = run(ROOT / "sample.json")
assert variant({}, 2), "Expected a clear error for missing input fields"

assert (report["recipeCount"], report["stepCount"], report["conflictCount"]) == (2, 6, 2)
assert report["earliestStart"] == "2026-12-02T23:01:00-05:00"
assert report["recipes"][1]["finish"] == "2026-12-03T00:10:00-05:00"
assert [(row["equipment"], row["start"], row["end"]) for row in report["conflicts"]] == [
    ("Mixer", "2026-12-02T23:06:00-05:00", "2026-12-02T23:11:00-05:00"),
    ("Oven", "2026-12-02T23:53:00-05:00", "2026-12-03T00:10:00-05:00"),
]
shifted = {**sample["recipes"][1], "finishBeforeMinutes": 27}
assert variant({**sample, "recipes": [sample["recipes"][0], shifted]})["conflictCount"] == 0
unit = {"finishBeforeMinutes": 0, "steps": [{"name": "Bake", "minutes": 8, "equipment": "Oven"}]}
touching = [{**unit, "name": "First"}, {**unit, "name": "Second", "finishBeforeMinutes": 8}]
assert variant({"target": "2026-12-03T00:00Z", "recipes": touching})["conflictCount"] == 0
assert "offset" in variant({**sample, "target": "2026-12-03T00:15"}, 2)
assert "requires" in variant({**sample, "recipes": [{**sample["recipes"][0], "steps": []}]}, 2)
print("Sample, edge case and invalid input checks passed.")

root = Path(__file__).resolve().parent
with TemporaryDirectory() as directory:
    path = Path(directory) / "case.json"
    data = json.loads((root / "sample.json").read_text(encoding="utf-8"))
    data.update({'recipes': [{'name': 'Roll', 'finishBeforeMinutes': 10, 'steps': [{'name': 'Rest', 'minutes': 30, 'equipment': 'tray'}]}]})
    path.write_text(json.dumps(data), encoding="utf-8")
    args = ['dotnet', 'bin/Release/net8.0/App.dll'] + [str(path)]
    actual = json.loads(subprocess.check_output(args, cwd=root, timeout=30))
    assert actual["leadMinutes"] == 40, actual
    path.write_text("{" + json.dumps(next(iter(data))) + ":-1," + json.dumps(data)[1:], encoding="utf-8")
    duplicate = subprocess.run(args, cwd=root, capture_output=True, timeout=30)
    assert duplicate.returncode == 2 and b"Duplicate field" in duplicate.stderr, duplicate

    data.update({'recipes': []})
    path.write_text(json.dumps(data), encoding="utf-8")
    bad = subprocess.run(args, cwd=root, capture_output=True, timeout=30)
    assert bad.returncode == 2 and bad.stderr and not bad.stdout, bad
print("leadMinutes and input validation passed.")
