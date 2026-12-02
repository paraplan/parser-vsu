using Paraplan.Parsers.Vsu.Discovery;

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("ParaplanParser/0.1 (+https://github.com/paraplan/parser-vsu)");

var result = await new Crawler(http).CrawlAsync();

foreach (var faculty in result.Faculties)
{
    var files = result.Files.Where(f => f.Faculty == faculty).ToList();
    Console.WriteLine($"{faculty.Name} [{faculty.Slug}] ({files.Count})");
    foreach (var file in files)
        Console.WriteLine($"  [{file.StudyForm,-8}] [{file.Kind,-8}] {file.Title}");
    Console.WriteLine();
}

foreach (var error in result.Errors)
    Console.Error.WriteLine($"ERROR {error.Page}: {error.Message}");

Console.WriteLine($"{result.Faculties.Count} faculties, {result.Files.Count} files, {result.Errors.Count} errors.");

// A non-zero exit code tells CI that something is wrong with the source.
return result.Errors.Count == 0 && result.Files.Count > 0 ? 0 : 1;
