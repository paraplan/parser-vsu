using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Fetching;

namespace Paraplan.Parsers.Vsu.Tests.Fetching;

public sealed class FetcherTests : IDisposable
{
    private static readonly ScheduleFile Schedule = new(
        new Faculty("matematiki-i-it", "Факультет математики и информационных технологий"),
        "Расписание занятий с 30.11.-5.12.2026",
        new Uri("https://www.vsu.by/images/rasp/2026-2027/1sem/FMiIT/11.27/schedule.xlsx"),
        ScheduleKind.Classes);

    private static readonly DateTimeOffset Uploaded = new(2026, 10, 16, 12, 17, 0, TimeSpan.Zero);

    private readonly TempDirectory _dir = new();
    private readonly FakeServer _server = new();

    [Fact]
    public async Task Downloads_new_file()
    {
        _server.Serve("v1", "\"etag-1\"");

        var result = await NewFetcher().FetchAsync(Schedule, TestContext.Current.CancellationToken);

        Assert.Equal(FetchStatus.New, result.Status);
        Assert.Equal("v1", await File.ReadAllTextAsync(result.Path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Sends_etag_and_skips_unchanged_file()
    {
        _server.Serve("v1", "\"etag-1\"");
        var fetcher = NewFetcher();
        await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        var result = await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        Assert.Equal("\"etag-1\"", _server.LastIfNoneMatch);
        Assert.Equal(FetchStatus.NotModified, result.Status);
        Assert.Equal("v1", await File.ReadAllTextAsync(result.Path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Downloads_again_when_local_copy_is_gone()
    {
        _server.Serve("v1", "\"etag-1\"");
        var fetcher = NewFetcher();
        var first = await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);
        File.Delete(first.Path);

        var result = await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        Assert.Null(_server.LastIfNoneMatch);
        Assert.Equal(FetchStatus.Unchanged, result.Status);
        Assert.True(File.Exists(result.Path));
    }

    [Fact]
    public async Task Treats_reupload_with_same_content_as_unchanged()
    {
        var fetcher = NewFetcher();
        _server.Serve("v1", "\"etag-1\"");
        await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        _server.Serve("v1", "\"etag-2\"");
        var result = await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        Assert.Equal(FetchStatus.Unchanged, result.Status);
    }

    [Fact]
    public async Task Detects_changed_content_and_keeps_history()
    {
        var manifest = NewManifest();
        var fetcher = NewFetcher(manifest);
        _server.Serve("v1", "\"etag-1\"");
        await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        _server.Serve("v2", "\"etag-2\"");
        var result = await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        Assert.Equal(FetchStatus.Changed, result.Status);
        Assert.Equal(2, manifest.Find(Schedule.Url)!.History.Count);
    }

    [Fact]
    public async Task Takes_publication_date_from_the_server()
    {
        var manifest = NewManifest();
        _server.Serve("v1", "\"etag-1\"", Uploaded);

        await NewFetcher(manifest).FetchAsync(Schedule, TestContext.Current.CancellationToken);

        Assert.Equal(Uploaded, manifest.Find(Schedule.Url)!.Published);
    }

    [Fact]
    public async Task Downloads_again_to_learn_a_missing_date()
    {
        _server.Serve("v1", "\"etag-1\"", lastModified: null);
        var fetcher = NewFetcher();
        await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        _server.Serve("v1", "\"etag-1\"", Uploaded);
        var result = await fetcher.FetchAsync(Schedule, TestContext.Current.CancellationToken);

        Assert.Null(_server.LastIfNoneMatch);
        Assert.Equal(FetchStatus.Unchanged, result.Status);
    }

    [Fact]
    public async Task Manifest_survives_save_and_load()
    {
        var manifest = NewManifest();
        _server.Serve("v1", "\"etag-1\"");
        await NewFetcher(manifest).FetchAsync(Schedule, TestContext.Current.CancellationToken);
        manifest.Save();

        var entry = NewManifest().Find(Schedule.Url);

        Assert.NotNull(entry);
        Assert.Equal("\"etag-1\"", entry.ETag);
        Assert.Equal(ScheduleKind.Classes, entry.Kind);
        Assert.Equal(Uploaded, entry.LastModified);
    }

    private Manifest NewManifest() => Manifest.Load(Path.Combine(_dir.Path, "manifest.json"));

    private Fetcher NewFetcher(Manifest? manifest = null) =>
        new(new HttpClient(_server), new Archive(_dir.Path), manifest ?? NewManifest());

    public void Dispose() => _dir.Dispose();

    /// <summary>
    /// Serves one file with an ETag and a Last-Modified date, and answers 304 without the date
    /// when the client already has the ETag, like Apache.
    /// </summary>
    private sealed class FakeServer : HttpMessageHandler
    {
        private string _content = "";
        private string _etag = "";
        private DateTimeOffset? _lastModified;

        public string? LastIfNoneMatch { get; private set; }

        public void Serve(string content, string etag) => Serve(content, etag, Uploaded);

        public void Serve(string content, string etag, DateTimeOffset? lastModified) =>
            (_content, _etag, _lastModified) = (content, etag, lastModified);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastIfNoneMatch = request.Headers.IfNoneMatch.FirstOrDefault()?.ToString();

            var response = LastIfNoneMatch == _etag
                ? new HttpResponseMessage(HttpStatusCode.NotModified)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(Encoding.UTF8.GetBytes(_content)) { Headers = { LastModified = _lastModified } },
                };
            response.Headers.ETag = EntityTagHeaderValue.Parse(_etag);
            return Task.FromResult(response);
        }
    }
}
