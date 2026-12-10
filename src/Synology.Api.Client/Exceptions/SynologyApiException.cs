using System;
using System.Collections.Generic;
using Synology.Api.Client.ApiDescription;

namespace Synology.Api.Client.Exceptions;

public class SynologyApiException : Exception
{
    public string ApiMethod { get; }

    public IApiInfo ApiInfo { get; }

    public int ErrorCode { get; }

    public string ErrorDescription { get; }

    /// <summary>
    /// The additional errors DSM returned with the main error (e.g. one per failed path), in the
    /// order DSM sent them. Empty if there were none. They are also added to
    /// <see cref="Exception.Data"/>, keyed by "[code] description", for backward compatibility.
    /// </summary>
    public IReadOnlyList<SynologyApiErrorDetail> Details { get; internal set; } = [];

    public SynologyApiException(IApiInfo apiInfo, string apiMethod, int errorCode, string errorDescription = "")
        : this($"The Synology API Request failed.\n" +
               $"Error Code: \"{errorCode}\"\n" +
               $"Error Description: \"{errorDescription}\"\n" +
               $"API: \"{apiInfo.Name}\" \n" +
               $"Method: \"{apiMethod}\" \n" +
               $"Version: \"{apiInfo.Version}\"", apiInfo, apiMethod, errorCode, errorDescription)
    {
    }

    public SynologyApiException(
        string message,
        IApiInfo apiInfo,
        string apiMethod,
        int errorCode,
        string errorDescription,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ApiInfo = apiInfo;
        ApiMethod = apiMethod;
        ErrorCode = errorCode;
        ErrorDescription = errorDescription;
    }
}