namespace Paraplan.Parsers.Vsu.Tests;

/// <summary>A unique temporary directory, deleted on dispose.</summary>
internal sealed class TempDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("paraplan-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
