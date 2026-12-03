using System.Runtime.CompilerServices;

namespace Paraplan.Parsers.Vsu.Tests;

internal static class ModuleInitializer
{
    [ModuleInitializer]
    public static void Initialize() =>
        // Verify replaces dates and times with placeholders by default; here they are the data being checked.
        VerifierSettings.DontScrubDateTimes();
}
