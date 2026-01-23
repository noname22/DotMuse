namespace DotPilot.Core;

public static class Paths
{
    public static string Home { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DotPilot");

    public static string PreferencesFile => Path.Combine(Home, "preferences.toml");

    public static string RecentSolutionsFile => Path.Combine(Home, "recentSolutions.json");

    public static void EnsureHomeExists()
    {
        if (!Directory.Exists(Home))
            Directory.CreateDirectory(Home);
    }
}
