using PlanningLab;

var token = Environment.GetEnvironmentVariable("PLANNING_LAB_TOKEN");
if (string.IsNullOrWhiteSpace(token) || token.Length < 32)
{
    Console.Error.WriteLine("Set PLANNING_LAB_TOKEN to a random value of at least 32 characters. This is a local, single-user development lab.");
    return 2;
}
await using var app = LabHost.Create(args, token);
await app.RunAsync();
return 0;
