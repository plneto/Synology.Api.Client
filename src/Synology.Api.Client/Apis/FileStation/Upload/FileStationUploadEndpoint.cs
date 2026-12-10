using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Synology.Api.Client.ApiDescription;
using Synology.Api.Client.Apis.FileStation.Upload.Models;
using Synology.Api.Client.Session;

namespace Synology.Api.Client.Apis.FileStation.Upload;

public class FileStationUploadEndpoint : IFileStationUploadEndpoint
{
    private readonly ISynologyHttpClient _synologyHttpClient;
    private readonly IApiInfo _apiInfo;
    private readonly ISynologySession _session;

    public FileStationUploadEndpoint(ISynologyHttpClient synologyHttpClient, IApiInfo apiInfo, ISynologySession session)
    {
        _synologyHttpClient = synologyHttpClient;
        _apiInfo = apiInfo;
        _session = session;
    }

    /// <inheritdoc />
    public Task<FileStationUploadResponse> UploadAsync(string filePath, string destination, bool overwrite)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentNullException(nameof(filePath));
        }

        if (string.IsNullOrWhiteSpace(destination))
        {
            throw new ArgumentNullException(nameof(destination));
        }

        // Don't dispose the file content here: this method returns before the request body is
        // sent, so a `using` would dispose it mid-upload (ObjectDisposedException). SendRequest
        // disposes it once the request has completed.
        return UploadAsync(File.ReadAllBytes(filePath), Path.GetFileName(filePath), destination, overwrite);
    }

    /// <inheritdoc />
    public Task<FileStationUploadResponse> UploadAsync(byte[] bytes, string filename, string destination, bool overwrite)
    {
        if (bytes is null)
        {
            throw new ArgumentNullException(nameof(bytes));
        }

        if (string.IsNullOrWhiteSpace(filename))
        {
            throw new ArgumentNullException(nameof(filename));
        }

        if (string.IsNullOrWhiteSpace(destination))
        {
            throw new ArgumentNullException(nameof(destination));
        }

        var memoryStream = new MemoryStream(bytes);
        var fileContent = GetFileContent(memoryStream, filename);

        return SendRequest(fileContent, destination, overwrite);
    }

    public Task<FileStationUploadResponse> UploadStreamAsync(Stream stream, string filename, string destination, bool overwrite)
    {
        if (string.IsNullOrWhiteSpace(filename))
        {
            throw new ArgumentNullException(nameof(filename));
        }

        if (string.IsNullOrWhiteSpace(destination))
        {
            throw new ArgumentNullException(nameof(destination));
        }

        // The stream belongs to the caller: leave it open so they can reuse or dispose it.
        return SendRequest(GetFileContent(stream, filename), destination, overwrite, leaveStreamOpen: true);
    }

    private async Task<FileStationUploadResponse> SendRequest(StreamContent fileContent, string destination, bool overwrite, bool leaveStreamOpen = false)
    {
        var boundary = Guid.NewGuid().ToString();

        var formData = new MultipartFormDataContent(boundary);

        try
        {
            // The request will fail if there are quotes around the boundary value
            formData.Headers.ContentType = new MediaTypeHeaderValue("multipart/form-data");
            formData.Headers.ContentType.Parameters.Add(new NameValueHeaderValue("boundary", boundary));

            var overwriteValue = overwrite ? "true" : "false";
            if (_apiInfo.Version >= 3)
            {
                overwriteValue = overwrite ? "overwrite" : "skip";
            }

            formData.Add(GetStringContent("api", _apiInfo.Name));
            formData.Add(GetStringContent("version", _apiInfo.Version.ToString()));
            formData.Add(GetStringContent("method", "upload"));
            formData.Add(GetStringContent("path", destination));
            formData.Add(GetStringContent("overwrite", overwriteValue));
            //formData.Add(GetStringContent("create_parents", "true/false"));

            formData.Add(fileContent);

            // Await before disposing: formData (and the file content it owns) must stay alive
            // until the request body has been sent, or the upload fails with
            // ObjectDisposedException.
            return await _synologyHttpClient.PostAsync<FileStationUploadResponse>(_apiInfo, "upload", formData, _session);
        }
        finally
        {
            // Disposing formData disposes every part, including the file part's stream. Skip it
            // for a caller's stream; the other parts are in-memory and hold no resources.
            if (!leaveStreamOpen)
            {
                formData.Dispose();
            }
        }
    }

    private StringContent GetStringContent(string name, string value)
    {
        var sc = new StringContent(value);
        sc.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data")
        {
            Name = $"\"{name}\""
        };

        //the API does not like the "Content-Type" header
        sc.Headers.ContentType = null;

        return sc;
    }

    private StreamContent GetFileContent(Stream stream, string filename)
    {
        var fileContent = new StreamContent(stream);

        // this is required to send non ascii characters in the filename
        var urlEncodedFilename = Uri.EscapeDataString(filename);
        var headerValue = $@"form-data; name=""file""; filename=""{filename}""; filename*=UTF-8''{urlEncodedFilename}";
        var bytes = Encoding.UTF8.GetBytes(headerValue);
        headerValue = bytes.Aggregate("", (current, b) => current + (char)b);

        fileContent.Headers.Add("Content-Disposition", headerValue);

        return fileContent;
    }
}