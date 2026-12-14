using Xunit;

namespace ScrollShot.Tests;

/// <summary>
/// A test that creates real windows on the desktop (they flash on screen, and the screen is grabbed).
/// Skipped unless the environment variable SCROLLSHOT_DESKTOP_TESTS is 1. Such tests must close every window and stop every
/// hook in a finally block.
/// </summary>
public sealed class DesktopFactAttribute : FactAttribute
{
    public const string Variable = "SCROLLSHOT_DESKTOP_TESTS";

    public DesktopFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) != "1")
            Skip = $"Desktop test: creates real windows. Set {Variable}=1 to run.";
    }
}
