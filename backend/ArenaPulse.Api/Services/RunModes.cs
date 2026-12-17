namespace ArenaPulse.Api.Services;

/// <summary>Values of <c>game_runs.mode</c>.</summary>
public static class RunModes
{
    public const string Standard = "standard";
    public const string Daily = "daily";

    public const string InvalidMessage = $"Must be '{Standard}' or '{Daily}'.";

    public static bool IsValid(string mode) => mode is Standard or Daily;
}
