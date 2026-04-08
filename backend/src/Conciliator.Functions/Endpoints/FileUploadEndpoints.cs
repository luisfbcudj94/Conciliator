using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using MediatR;
using Conciliator.Application.Features.FileProcessing;

namespace Conciliator.Functions.Endpoints;

public class FileUploadEndpoints
{
    private readonly IMediator _mediator;
    private readonly ILogger<FileUploadEndpoints> _logger;

    public FileUploadEndpoints(IMediator mediator, ILogger<FileUploadEndpoints> logger)
    {
        _mediator = mediator;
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
        var formData = await req.ReadFromMultipartAsync();
        if (formData is null)
        {
            var badReq = req.CreateResponse(HttpStatusCode.BadRequest);
            await badReq.WriteAsJsonAsync(new { message = "No file provided" });
            return badReq;
        }

        var fileName = formData.FileName;
        var fileType = Path.GetExtension(fileName);
        var fileStream = formData.Stream;
        var fileSize = formData.Length;

        _logger.LogInformation("Uploading {FileName} to {Container}", fileName, containerName);

        var result = await _mediator.Send(new UploadFileCommand(
            fileStream, fileName, fileType, fileSize, containerName));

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
    public static async Task<MultipartFormData?> ReadFromMultipartAsync(this HttpRequestData req)
    {
        // Simple multipart parser — reads the entire body and extracts the file
        var body = req.Body;
        using var ms = new MemoryStream();
        await body.CopyToAsync(ms);
        var bytes = ms.ToArray();

        // Find filename from Content-Disposition
        var content = System.Text.Encoding.UTF8.GetString(bytes);
        var fileNameIndex = content.IndexOf("filename=\"", StringComparison.OrdinalIgnoreCase);
        if (fileNameIndex == -1) return null;

        var start = fileNameIndex + "filename=\"".Length;
        var end = content.IndexOf('"', start);
        var fileName = content[start..end];

        // Find the file content (between double \r\n and boundary)
        var headerEnd = content.IndexOf("\r\n\r\n", fileNameIndex, StringComparison.Ordinal);
        if (headerEnd == -1) return null;

        var contentStart = headerEnd + 4;
        var contentStartBytes = System.Text.Encoding.UTF8.GetByteCount(content[..contentStart]);

        // Find the trailing boundary
        var boundaryIndex = Array.LastIndexOf(bytes, (byte)'\r');
        if (boundaryIndex <= contentStartBytes) boundaryIndex = bytes.Length;

        // Search backwards for `--` boundary marker
        for (var i = bytes.Length - 1; i >= contentStartBytes; i--)
        {
            if (i >= 2 && bytes[i - 1] == (byte)'-' && bytes[i - 2] == (byte)'-')
            {
                // Step back past the \r\n before the boundary
                var boundaryStart = i - 2;
                if (boundaryStart >= 2 && bytes[boundaryStart - 1] == (byte)'\n' && bytes[boundaryStart - 2] == (byte)'\r')
                    boundaryStart -= 2;
                boundaryIndex = boundaryStart;
                break;
            }
        }

        var fileBytes = bytes[contentStartBytes..boundaryIndex];
        var fileStream = new MemoryStream(fileBytes);

        return new MultipartFormData
        {
            FileName = fileName,
            Stream = fileStream,
            Length = fileBytes.Length,
        };
    }
}
