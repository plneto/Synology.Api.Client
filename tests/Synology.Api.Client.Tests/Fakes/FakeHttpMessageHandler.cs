using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Xunit;

namespace Synology.Api.Client.Tests.Fakes;

/// <summary>
/// An <see cref="HttpMessageHandler"/> that answers every request with the same canned response
/// and records what was sent, so tests can assert on the request afterwards.
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpResponseMessage> _createResponse;
    private readonly List<RecordedRequest> _requests = [];

    private FakeHttpMessageHandler(Func<HttpResponseMessage> createResponse)
    {
        _createResponse = createResponse;
    }

    /// <summary>Responds with <paramref name="body"/> serialized as JSON (web defaults: camelCase).</summary>
    public static FakeHttpMessageHandler RespondingWith<T>(T body, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        return new FakeHttpMessageHandler(() => new HttpResponseMessage(statusCode)
        {
            Content = JsonContent.Create(body)
        });
    }

    /// <summary>Responds with a raw JSON string, e.g. a response captured from DSM.</summary>
    public static FakeHttpMessageHandler RespondingWithJson(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        return new FakeHttpMessageHandler(() => new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
    }

    public IReadOnlyList<RecordedRequest> Requests => _requests;

    /// <summary>The only request sent; fails the test if there were none or several.</summary>
    public RecordedRequest SingleRequest => Assert.Single(_requests);

    public HttpClient CreateHttpClient(Uri baseAddress)
    {
        return new HttpClient(this)
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(10) // fail fast instead of hanging for the 100 s default
        };
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Return to the caller before reading, like a real network send does. Without this, the
        // whole request could complete synchronously and hide content disposed too early.
        await Task.Yield();

        // Read everything now: the library disposes the request content once the call completes.
        var content = request.Content;
        var body = content is null ? null : await content.ReadAsStringAsync();

        var parts = content is MultipartFormDataContent multipart
            ? multipart
                .Select(part => new RecordedPart(
                    string.Join(";", part.Headers.GetValues("Content-Disposition")),
                    part.Headers.ContentType?.ToString(),
                    part is StreamContent))
                .ToList()
            : [];

        _requests.Add(new RecordedRequest(request.Method, request.RequestUri!, content?.Headers.ContentType, body, parts));

        return _createResponse();
    }
}

internal sealed class RecordedRequest
{
    public RecordedRequest(HttpMethod method, Uri uri, MediaTypeHeaderValue? contentType, string? body, IReadOnlyList<RecordedPart> parts)
    {
        Method = method;
        Uri = uri;
        ContentType = contentType;
        Body = body;
        Parts = parts;
    }

    public HttpMethod Method { get; }

    public Uri Uri { get; }

    /// <summary>The request content's Content-Type header (for multipart, includes the boundary).</summary>
    public MediaTypeHeaderValue? ContentType { get; }

    public string? Body { get; }

    /// <summary>The multipart form parts, if the request was multipart.</summary>
    public IReadOnlyList<RecordedPart> Parts { get; }

    /// <summary>The URL without the query string.</summary>
    public string Path => Uri.GetLeftPart(UriPartial.Path);

    /// <summary>The query string parsed the way a server does (form encoding: '+' is a space).</summary>
    public Dictionary<string, string> Query => Uri.Query.TrimStart('?')
        .Split(['&'], StringSplitOptions.RemoveEmptyEntries)
        .Select(pair => pair.Split(['='], 2))
        .ToDictionary(
            parts => Uri.UnescapeDataString(parts[0].Replace('+', ' ')),
            parts => parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : "");
}

internal sealed class RecordedPart
{
    public RecordedPart(string disposition, string? contentType, bool isFile)
    {
        Disposition = disposition;
        ContentType = contentType;
        IsFile = isFile;
    }

    /// <summary>The part's Content-Disposition header, exactly as sent.</summary>
    public string Disposition { get; }

    /// <summary>The part's Content-Type header, if any.</summary>
    public string? ContentType { get; }

    /// <summary>Whether this is the file part (as opposed to a form field).</summary>
    public bool IsFile { get; }
}
