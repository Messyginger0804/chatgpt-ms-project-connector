using System.Text.Json;
using ScheduleValidation;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: ScheduleValidation <schedule.json>");
    return 2;
}
try
{
    if (new FileInfo(args[0]).Length > ScheduleValidator.MaximumBytes)
    {
        Console.Error.WriteLine("Schedule exceeds 1 MiB.");
        return 2;
    }
    var report = ScheduleValidator.Validate(File.ReadAllText(args[0]));
    Console.WriteLine(JsonSerializer.Serialize(report,
        new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return report.IsValid ? 0 : 1;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine("Unable to read the schedule file.");
    return 2;
}
