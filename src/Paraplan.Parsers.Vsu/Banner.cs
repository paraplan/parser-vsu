using System.Reflection;
using System.Text;

namespace Paraplan.Parsers.Vsu;

/// <summary>The logo printed at startup. Generated once with figlet (font "ANSI Shadow").</summary>
internal static class Banner
{
    private const string Logo = """
        ██╗   ██╗███████╗██╗   ██╗    ██████╗  █████╗ ██████╗ ███████╗███████╗██████╗
        ██║   ██║██╔════╝██║   ██║    ██╔══██╗██╔══██╗██╔══██╗██╔════╝██╔════╝██╔══██╗
        ██║   ██║███████╗██║   ██║    ██████╔╝███████║██████╔╝███████╗█████╗  ██████╔╝
        ╚██╗ ██╔╝╚════██║██║   ██║    ██╔═══╝ ██╔══██║██╔══██╗╚════██║██╔══╝  ██╔══██╗
         ╚████╔╝ ███████║╚██████╔╝    ██║     ██║  ██║██║  ██║███████║███████╗██║  ██║
          ╚═══╝  ╚══════╝ ╚═════╝     ╚═╝     ╚═╝  ╚═╝╚═╝  ╚═╝╚══════╝╚══════╝╚═╝  ╚═╝
        """;

    public static void Print()
    {
        // Box-drawing characters need UTF-8; some terminals (e.g. on Windows) default to another encoding.
        Console.OutputEncoding = Encoding.UTF8;

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(Logo);
        Console.ResetColor();

        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"Paraplan · Vitebsk State University schedule parser · v{Version}");
        Console.ResetColor();
        Console.WriteLine();
    }

    /// <summary>Assembly version without the commit hash that the SDK appends after '+'.</summary>
    private static string Version =>
        (Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];
}
