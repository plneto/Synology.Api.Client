using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Web;
using Synology.Api.Client.ApiDescription;
using Synology.Api.Client.Constants;
using Synology.Api.Client.Errors;
using Synology.Api.Client.Exceptions;
using Synology.Api.Client.Session;
using Synology.Api.Client.Shared.Models;

namespace Synology.Api.Client;

public class SynologyHttpClient : ISynologyHttpClient
{
    private readonly HttpClient _httpClient;

    public SynologyHttpClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<T> GetAsync<T>(IApiInfo apiInfo, string apiMethod, Dictionary<string, string?> queryParams, ISynologySession? session = null)
    {
        var uri = GetBaseUri(_httpClient.BaseAddress!, apiInfo.Path);
        var uriBuilder = new UriBuilder(uri);

        uriBuilder.Query = BuildQueryString(uriBuilder, apiInfo, apiMethod, queryParams, session);

        using var response = await _httpClient.GetAsync(uriBuilder.Uri);
        return await HandleSynologyResponse<T>(response, apiInfo, apiMethod);
    }

    public async Task<T> PostAsync<T>(IApiInfo apiInfo, string apiMethod, HttpContent? content, ISynologySession? session = null)
    {
        var uri = GetBaseUri(_httpClient.BaseAddress!, apiInfo.Path);
        var uriBuilder = new UriBuilder(uri);

        if (session != null)
        {
            uriBuilder.Query = "_sid=" + Uri.EscapeDataString(session.Sid);
        }

        //just for debugging to check values more easily
        //var headersAsString = content.Headers.ToString();
        //var contentAsString = await content.ReadAsStringAsync();

        using var response = await _httpClient.PostAsync(uriBuilder.Uri, content);
        return await HandleSynologyResponse<T>(response, apiInfo, apiMethod);
    }

    private static Uri GetBaseUri(Uri baseAddress, string apiPath)
    {
        var baseUri = baseAddress.ToString().TrimEnd('/');
        apiPath = apiPath.TrimStart('/');

        return new Uri(baseUri + "/" + apiPath);
    }

    private static string BuildQueryString(UriBuilder uriBuilder, IApiInfo apiInfo, string apiMethod, Dictionary<string, string?> queryParams, ISynologySession? session = null)
    {
        var query = HttpUtility.ParseQueryString(uriBuilder.Query);
        query["api"] = apiInfo.Name;
        query["version"] = apiInfo.Version.ToString();
        query["method"] = apiMethod;

        foreach (var curPair in queryParams)
        {
            query[curPair.Key] = curPair.Value;
        }

        if (!string.IsNullOrWhiteSpace(apiInfo.SessionName))
        {
            query["session"] = apiInfo.SessionName;
        }

        if (session != null)
        {
            query["_sid"] = session.Sid;
        }

        // Don't use query.ToString(): on .NET Framework it encodes non-ASCII characters in the
        // obsolete %uXXXX form, which DSM doesn't decode. Uri.EscapeDataString percent-encodes
        // UTF-8 the same way on every runtime.
        return string.Join("&", query.AllKeys.Select(key =>
        {
            var value = Uri.EscapeDataString(query[key] ?? string.Empty);
            return key is null ? value : Uri.EscapeDataString(key) + "=" + value;
        }));
    }

    private async Task<T> HandleSynologyResponse<T>(HttpResponseMessage httpResponse, IApiInfo apiInfo, string apiMethod)
    {
        switch (httpResponse.StatusCode)
        {
            case HttpStatusCode.OK:
                {
                    var response = await httpResponse.Content.ReadFromJsonAsync<ApiResponse<T>>();

                    HandleErrors(apiInfo, apiMethod, response);

                    if (typeof(T) == typeof(BaseApiResponse))
                    {
                        return (T)Activator.CreateInstance(typeof(T), [response!.Success])!;
                    }

                    return response!.Data;
                }
            default:
                throw new UnexpectedResponseStatusException(httpResponse.StatusCode);
        }
    }

    private void HandleErrors<T>(IApiInfo apiInfo, string apiMethod, ApiResponse<T>? response)
    {
        if (response is { Success: true })
        {
            return;
        }

        var errorDescription = GetErrorMessage(response?.Error?.Code ?? 0, apiInfo.Name);

        var synologyApiException = new SynologyApiException(apiInfo, apiMethod, response?.Error?.Code ?? 0, errorDescription);

        //add additional error details if present
        if (response?.Error?.Errors == null || !response.Error.Errors.Any())
        {
            throw synologyApiException;
        }

        var details = response.Error.Errors
            .Select(error => new SynologyApiErrorDetail(error.Code, GetErrorMessage(error.Code, apiInfo.Name), error.Path))
            .ToList();

        synologyApiException.Details = details;

        foreach (var detail in details)
        {
            // DSM can report the same code more than once (e.g. several missing paths), so number
            // repeated keys instead of letting Data.Add throw.
            var key = $"[{detail.Code}] {detail.Description}";
            var uniqueKey = key;

            for (var occurrence = 2; synologyApiException.Data.Contains(uniqueKey); occurrence++)
            {
                uniqueKey = $"{key} ({occurrence})";
            }

            synologyApiException.Data.Add(uniqueKey, detail.Path);
        }

        throw synologyApiException;
    }

    private string GetErrorMessage(int errorCode, string apiName)
    {
        var errorDescription = "";

        if (ErrorMessages.CommonErrors.ContainsKey(errorCode))
        {
            ErrorMessages.CommonErrors.TryGetValue(errorCode, out errorDescription);
        }
        else if (apiName == ApiNames.AuthApiName)
        {
            ErrorMessages.AuthApiErrors.TryGetValue(errorCode, out errorDescription);
        }
        else if (apiName.Contains("FileStation"))
        {
            ErrorMessages.FileStationApiErrors.TryGetValue(errorCode, out errorDescription);
        }
        else if (apiName == ApiNames.DownloadStationTaskApiName)
        {
            ErrorMessages.DownloadStationTaskApiErrors.TryGetValue(errorCode, out errorDescription);
        }
        else if (apiName == ApiNames.DownloadStationBtSearchApiName)
        {
            ErrorMessages.DownloadStationBtSearchApiErrors.TryGetValue(errorCode, out errorDescription);
        }

        return errorDescription ?? string.Empty;
    }
}