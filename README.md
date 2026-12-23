# Kitchen Proofing Timeline

Back-plan mixing, proofing, and baking windows around a target time across synthetic recipes.

![Excerpt of the sample command output](docs/demo.webp)

## Run

Install the .NET 8 SDK and run these commands from the repository root.

```sh
dotnet build --nologo -c Release
dotnet bin/Release/net8.0/App.dll sample.json
```

## Enter your timeline

Set the target as a date and minute with a UTC offset or Z. List each
recipe's steps in preparation order with a duration in whole minutes.
Set finishBeforeMinutes to zero to finish at the target, or supply an
offset for a recipe that should finish early. Named equipment is treated
as available to one step at a time. Omit equipment for unconstrained steps.

The builder puts each step directly before its successor. It reports
equipment conflicts without moving the entered deadlines. To try a
different schedule, change a recipe's offset or add an explicit waiting
step. The sample uses fictional durations to demonstrate the scheduler.

## Verify

After building, run `python check.py` with Python 3.11 or newer.
The checks cover the sample, edge cases, and invalid inputs.

## Report field `leadMinutes`

Minutes between the earliest required start and the target time, including early finish allowances.

Every JSON object must have unique field names, including nested records.
