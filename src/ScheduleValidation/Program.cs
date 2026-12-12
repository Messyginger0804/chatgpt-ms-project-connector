using System.Text.Json;
using ScheduleValidation;

var preview = args.Length == 2 && args[0] == "--preview";
if (!preview && args.Length != 1)
{
    Console.Error.WriteLine("Usage: ScheduleValidation [--preview] <schedule.json>");
    return 2;
}
try
{
    var path = args[preview ? 1 : 0];
    if (string.IsNullOrEmpty(path))
    {
        Console.Error.WriteLine("Schedule file path must not be empty.");
        return 2;
    }
    if (new FileInfo(path).Length > ScheduleValidator.MaximumBytes)
    {
        Console.Error.WriteLine("Schedule exceeds 1 MiB.");
        return 2;
    }
    var json = File.ReadAllText(path);
    var result = preview ? SchedulePreview.Create(json) : null;
    var report = result?.Validation ?? ScheduleValidator.Validate(json);
    if (preview && report.IsValid)
    {
        Console.WriteLine(result!.Html);
        return 0;
    }
    var output = JsonSerializer.Serialize(report,
        new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    if (preview) Console.Error.WriteLine(output);
    else Console.WriteLine(output);
    return report.IsValid ? 0 : 1;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine("Unable to read the schedule file.");
    return 2;
}
