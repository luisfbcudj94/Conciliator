using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using MediatR;
using Conciliator.Application.Features.FileProcessing;
using Conciliator.Infrastructure.Auth;

namespace Conciliator.Functions.Endpoints;

public class FileUploadEndpoints
{
    private const long MaxUploadSizeBytes = 150L * 1024 * 1024;
    private const string FileTooLargeMessage = "File is too large. Maximum supported size is 150MB";

    private readonly IMediator _mediator;
    private readonly TenantContext _tenant;
    private readonly ILogger<FileUploadEndpoints> _logger;

    public FileUploadEndpoints(IMediator mediator, TenantContext tenant, ILogger<FileUploadEndpoints> logger)
    {
        _mediator = mediator;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("UploadSourceFile")]
    public async Task<HttpResponseData> UploadSourceFile(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "files/upload/source")] HttpRequestData req)
    {
        return await HandleUpload(req, "source-files");
    }

    [Function("UploadTargetFile")]
    public async Task<HttpResponseData> UploadTargetFile(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "files/upload/target")] HttpRequestData req)
    {
        return await HandleUpload(req, "target-files");
    }

    private async Task<HttpResponseData> HandleUpload(HttpRequestData req, string containerName)
    {
        var boundary = GetBoundary(req.Headers);
        if (boundary is null)
        {
            var badReq = req.CreateResponse(HttpStatusCode.BadRequest);
            await badReq.WriteAsJsonAsync(new { message = "Content-Type must be multipart/form-data" });
            return badReq;
        }

        // Read multipart form data
        MultipartFormData? formData;
        try
        {
            formData = await req.ReadFromMultipartAsync(boundary);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            _logger.LogWarning("Upload rejected because request body is larger than allowed size");
            var payloadTooLarge = req.CreateResponse(HttpStatusCode.RequestEntityTooLarge);
            await payloadTooLarge.WriteAsJsonAsync(new { message = FileTooLargeMessage });
            return payloadTooLarge;
        }

        if (formData is null)
        {
            var badReq = req.CreateResponse(HttpStatusCode.BadRequest);
            await badReq.WriteAsJsonAsync(new { message = "No file provided" });
            return badReq;
        }

        if (formData.Length > MaxUploadSizeBytes)
        {
            _logger.LogWarning("Upload rejected because parsed file size {FileSizeBytes} exceeds limit", formData.Length);
            var payloadTooLarge = req.CreateResponse(HttpStatusCode.RequestEntityTooLarge);
            await payloadTooLarge.WriteAsJsonAsync(new { message = FileTooLargeMessage });
            return payloadTooLarge;
        }

        var fileName = formData.FileName;
        var fileType = Path.GetExtension(fileName);
        var fileStream = formData.Stream;
        var fileSize = formData.Length;

        _logger.LogInformation("Uploading {FileName} to {Container}", fileName, containerName);

        var result = await _mediator.Send(new UploadFileCommand(
            _tenant.TenantId, fileStream, fileName, fileType, fileSize, containerName));

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(result);
        return response;
    }

    private static string? GetBoundary(HttpHeadersCollection headers)
    {
        if (headers.TryGetValues("Content-Type", out var values))
        {
            var contentType = values.FirstOrDefault();
            if (contentType?.Contains("multipart/form-data") == true)
            {
                var parts = contentType.Split(';');
                foreach (var part in parts)
                {
                    var trimmed = part.Trim();
                    if (trimmed.StartsWith("boundary="))
                        return trimmed["boundary=".Length..].Trim('"');
                }
            }
        }
        return null;
    }
}

// Simple multipart form data model
public class MultipartFormData
{
    public string FileName { get; set; } = string.Empty;
    public Stream Stream { get; set; } = Stream.Null;
    public long Length { get; set; }
}

public static class MultipartExtensions
{
    public static async Task<MultipartFormData?> ReadFromMultipartAsync(this HttpRequestData req, string boundary)
    {
        var body = req.Body;
        using var ms = new MemoryStream();
        await body.CopyToAsync(ms);
        var bytes = ms.ToArray();

        // Split multipart headers and content using the first CRLFCRLF separator.
        var headerSeparator = Encoding.UTF8.GetBytes("\r\n\r\n");
        var headersEndIndex = IndexOf(bytes, headerSeparator, 0);
        if (headersEndIndex < 0) return null;

        var headerText = Encoding.UTF8.GetString(bytes, 0, headersEndIndex);
        var fileName = ExtractFileName(headerText);
        if (string.IsNullOrWhiteSpace(fileName)) return null;

        var contentStartIndex = headersEndIndex + headerSeparator.Length;

        // Locate the explicit multipart boundary marker to avoid leaking it into file bytes.
        var endBoundaryBytes = Encoding.UTF8.GetBytes($"\r\n--{boundary}");
        var contentEndIndex = LastIndexOf(bytes, endBoundaryBytes);
        if (contentEndIndex < 0 || contentEndIndex <= contentStartIndex) return null;

        var fileBytes = bytes[contentStartIndex..contentEndIndex];
        var fileStream = new MemoryStream(fileBytes);
        fileStream.Position = 0;

        return new MultipartFormData
        {
            FileName = fileName,
            Stream = fileStream,
            Length = fileBytes.Length,
        };
    }

    private static string? ExtractFileName(string headerText)
    {
        var match = Regex.Match(headerText, "filename=\"(?<name>[^\"]+)\"", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups["name"].Value : null;
    }

    private static int IndexOf(byte[] source, byte[] pattern, int startIndex)
    {
        if (pattern.Length == 0 || source.Length < pattern.Length) return -1;

        for (var i = startIndex; i <= source.Length - pattern.Length; i++)
        {
            var found = true;
            for (var j = 0; j < pattern.Length; j++)
            {
                if (source[i + j] != pattern[j])
                {
                    found = false;
                    break;
                }
            }

            if (found) return i;
        }

        return -1;
    }

    private static int LastIndexOf(byte[] source, byte[] pattern)
    {
        if (pattern.Length == 0 || source.Length < pattern.Length) return -1;

        for (var i = source.Length - pattern.Length; i >= 0; i--)
        {
            var found = true;
            for (var j = 0; j < pattern.Length; j++)
            {
                if (source[i + j] != pattern[j])
                {
                    found = false;
                    break;
                }
            }

            if (found) return i;
        }

        return -1;
    }
}
