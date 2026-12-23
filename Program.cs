using System.Text.Json;
using System.Globalization;

try
{
    if (args.Length != 1)
        throw new ArgumentException("Pass one path to a JSON input file, such as sample.json.");
    string path = Path.GetFullPath(args[0]);
    using var data = JsonDocument.Parse(File.ReadAllText(path));
    CheckFields(data.RootElement);
    Console.WriteLine(JsonSerializer.Serialize(
        Analyze(data.RootElement),
        new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return 0;
}
catch (Exception error) when (error is IOException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or ArithmeticException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static string RequiredText(JsonElement item, string property)
{
    string? value = item.GetProperty(property).GetString();
    if (string.IsNullOrWhiteSpace(value))
        throw new ArgumentException($"{property} needs a value.");
    return value;
}

static void CheckFields(JsonElement node)
{
    if (node.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in node.EnumerateArray()) CheckFields(item);
    }
    else if (node.ValueKind == JsonValueKind.Object)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in node.EnumerateObject())
        {
            if (!keys.Add(field.Name)) throw new ArgumentException($"Duplicate field: {field.Name}");
            CheckFields(field.Value);
        }
    }
}

static object Analyze(JsonElement input)
{
    string targetText = RequiredText(input, "target");
    if (targetText.EndsWith('Z'))
        targetText = targetText[..^1] + "+00:00";
    if (!DateTimeOffset.TryParseExact(targetText, "yyyy-MM-dd'T'HH:mmzzz", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out DateTimeOffset target))
        throw new ArgumentException("target must be a date and time with an explicit UTC offset or Z.");

    var names = new HashSet<string>(StringComparer.Ordinal);
    var plans = new List<object>();
    var scheduled = new List<KitchenStep>();
    foreach (var recipe in input.GetProperty("recipes").EnumerateArray())
    {
        string name = RequiredText(recipe, "name");
        if (!names.Add(name))
            throw new ArgumentException("Recipe names must be unique.");
        int early = recipe.GetProperty("finishBeforeMinutes").GetInt32();
        if (early is < 0 or > 10080)
            throw new ArgumentException("finishBeforeMinutes must be from 0 through 10080.");
        DateTimeOffset finish = target.AddMinutes(-early);
        var steps = recipe.GetProperty("steps").EnumerateArray().ToArray();
        if (steps.Length == 0 || steps.Length > 100)
            throw new ArgumentException("Each recipe requires one to 100 ordered steps.");

        DateTimeOffset current = finish;
        var timeline = new KitchenStep[steps.Length];
        for (int i = steps.Length - 1; i >= 0; i--)
        {
            JsonElement step = steps[i];
            string label = RequiredText(step, "name");
            int duration = step.GetProperty("minutes").GetInt32();
            if (duration is <= 0 or > 1440)
                throw new ArgumentException("Each duration must be from 1 through 1440 minutes.");
            string? equipment = step.TryGetProperty("equipment", out var value) && value.ValueKind != JsonValueKind.Null
                ? RequiredText(step, "equipment") : null;
            var start = current.AddMinutes(-duration);
            timeline[i] = new KitchenStep(name, label, start, current, equipment, duration);
            current = start;
        }
        scheduled.AddRange(timeline);
        plans.Add(new { Name = name, Start = current, Finish = finish, Steps = timeline });
    }
    if (scheduled.Count == 0)
        throw new ArgumentException("Provide at least one recipe.");

    var conflicts = new List<object>();
    foreach (var group in scheduled.Where(step => step.Equipment != null).GroupBy(step => step.Equipment, StringComparer.Ordinal))
    {
        KitchenStep[] order = group.OrderBy(step => step.Start).ThenBy(step => step.Recipe, StringComparer.Ordinal).ToArray();
        for (int i = 0; i < order.Length; i++)
        {
            var first = order[i];
            for (int j = i + 1; j < order.Length && order[j].Start < first.End; j++)
            {
                var second = order[j];
                conflicts.Add(new { Equipment = group.Key, FirstRecipe = first.Recipe, FirstStep = first.Step,
                    SecondRecipe = second.Recipe, SecondStep = second.Step, Start = second.Start,
                    End = first.End < second.End ? first.End : second.End });
            }
        }
    }
    return new { LeadMinutes = (target - scheduled.Min(step => step.Start)).TotalMinutes,
        Target = target, EarliestStart = scheduled.Min(step => step.Start), RecipeCount = plans.Count,
        StepCount = scheduled.Count, ConflictCount = conflicts.Count, Conflicts = conflicts, Recipes = plans };
}

sealed record KitchenStep(string Recipe, string Step, DateTimeOffset Start, DateTimeOffset End, string? Equipment, int Minutes);
