using System.CommandLine;
using Paraplan.Parsers.Vsu;

var data = new Option<DirectoryInfo>("--data", "-d")
{
    Description = "Directory with downloaded files and the manifest.",
    DefaultValueFactory = _ => new DirectoryInfo(Path.Combine(RepositoryRoot(), "raw")),
};

var offline = new Option<bool>("--offline")
{
    Description = "Parse the files downloaded by the last run, without going online.",
};

var includePast = new Option<bool>("--include-past")
{
    Description = "Keep the past. By default the output starts yesterday, so today is never cut off.",
};

var output = new Option<FileInfo?>("--output", "-o")
{
    Description = "Write the parsed data to this JSON file.",
};

var root = new RootCommand("Downloads and parses the schedules of Vitebsk State University (vsu.by).")
{
    data,
    offline,
    includePast,
    output,
};

root.SetAction((result, cancellationToken) =>
{
    Banner.Print();
    var pipeline = new Pipeline(
        result.GetValue(data)!, result.GetValue(offline), result.GetValue(includePast), result.GetValue(output));
    return pipeline.RunAsync(cancellationToken);
});

return await root.Parse(args).InvokeAsync();

// The directory with the .slnx file, so Rider and `dotnet run` share one raw/ no matter where they start.
static string RepositoryRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        if (dir.EnumerateFiles("*.slnx").Any())
            return dir.FullName;
    }

    return Environment.CurrentDirectory;
}
