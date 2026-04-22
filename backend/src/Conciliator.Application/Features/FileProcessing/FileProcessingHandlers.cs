using MediatR;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;

namespace Conciliator.Application.Features.FileProcessing;

// --- Upload File ---

public record UploadFileCommand(
    string TenantId,
    Stream FileStream,
    string FileName,
    string FileType,
    long FileSize,
    string ContainerName
) : IRequest<FileUpload>;

public class UploadFileCommandHandler : IRequestHandler<UploadFileCommand, FileUpload>
{
    private readonly IBlobStorageService _blobStorage;
    private readonly IFileStreamParser _parser;
    private readonly IFileRepository _fileRepo;

    public UploadFileCommandHandler(IBlobStorageService blobStorage, IFileStreamParser parser, IFileRepository fileRepo)
    {
        _blobStorage = blobStorage;
        _parser = parser;
        _fileRepo = fileRepo;
    }

    public async Task<FileUpload> Handle(UploadFileCommand request, CancellationToken ct)
    {
        // Tenant-isolated blob path
        var blobPath = await _blobStorage.UploadAsync(request.ContainerName, request.FileName, request.FileStream, ct);

        // Get metadata by re-downloading (stream may be consumed)
        using var metadataStream = await _blobStorage.DownloadAsync(request.ContainerName, blobPath, ct);
        var (rowCount, columns) = await _parser.GetMetadataAsync(metadataStream, request.FileType, ct);

        var fileUpload = new FileUpload
        {
            TenantId = request.TenantId,
            FileName = request.FileName,
            BlobPath = blobPath,
            FileType = request.FileType,
            FileSizeBytes = request.FileSize,
            RowCount = rowCount,
            Columns = columns,
        };

        // Persist file metadata so follow-up operations can resolve file IDs.
        fileUpload.JobId = fileUpload.Id;
        await _fileRepo.CreateAsync(fileUpload, ct);

        return fileUpload;
    }
}

// --- Get File Preview ---

public record GetFilePreviewQuery(string TenantId, string FileId, string ContainerName, int MaxRows = 100) : IRequest<List<DataRecord>>;

public class GetFilePreviewQueryHandler : IRequestHandler<GetFilePreviewQuery, List<DataRecord>>
{
    private readonly IBlobStorageService _blobStorage;
    private readonly IFileStreamParser _parser;
    private readonly IFileRepository _fileRepo;

    public GetFilePreviewQueryHandler(IBlobStorageService blobStorage, IFileStreamParser parser, IFileRepository fileRepo)
    {
        _blobStorage = blobStorage;
        _parser = parser;
        _fileRepo = fileRepo;
    }

    public async Task<List<DataRecord>> Handle(GetFilePreviewQuery request, CancellationToken ct)
    {
        var file = await _fileRepo.GetAsync(request.TenantId, request.FileId, ct);
        if (file is null) return [];

        using var stream = await _blobStorage.DownloadAsync(request.ContainerName, file.BlobPath, ct);
        return await _parser.ParsePreviewAsync(stream, file.FileType, request.MaxRows, ct);
    }
}
