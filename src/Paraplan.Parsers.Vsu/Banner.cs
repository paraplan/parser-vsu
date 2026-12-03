using System.Reflection;

namespace Paraplan.Parsers.Vsu;

/// <summary>The logo and the version. Generated once with figlet (font "ANSI Shadow").</summary>
internal static class Banner
{
    public const string Logo = """
        ██╗   ██╗███████╗██╗   ██╗    ██████╗  █████╗ ██████╗ ███████╗███████╗██████╗
        ██║   ██║██╔════╝██║   ██║    ██╔══██╗██╔══██╗██╔══██╗██╔════╝██╔════╝██╔══██╗
        ██║   ██║███████╗██║   ██║    ██████╔╝███████║██████╔╝███████╗█████╗  ██████╔╝
        ╚██╗ ██╔╝╚════██║██║   ██║    ██╔═══╝ ██╔══██║██╔══██╗╚════██║██╔══╝  ██╔══██╗
         ╚████╔╝ ███████║╚██████╔╝    ██║     ██║  ██║██║  ██║███████║███████╗██║  ██║
          ╚═══╝  ╚══════╝ ╚═════╝     ╚═╝     ╚═╝  ╚═╝╚═╝  ╚═╝╚══════╝╚══════╝╚═╝  ╚═╝
        """;

    /// <summary>Assembly version without the commit hash that the SDK appends after '+'.</summary>
    public static string Version =>
        (Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];
}
