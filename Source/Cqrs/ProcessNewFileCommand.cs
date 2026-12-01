using ImoutoPicsBot.Data;

namespace ImoutoPicsBot.Cqrs;

public record ProcessNewFileCommand(Stream File, string Filename, string? Category = null) : IRequest;

internal class ProcessNewFileCommandHandler : IRequestHandler<ProcessNewFileCommand>
{
    private readonly IMediaRepository _mediaRepository;
    private readonly IFileStorageRepository _fileStorageRepository;

    public ProcessNewFileCommandHandler(IMediaRepository mediaRepository, IFileStorageRepository fileStorageRepository)
    {
        _mediaRepository = mediaRepository;
        _fileStorageRepository = fileStorageRepository;
    }

    public async Task Handle(ProcessNewFileCommand command, CancellationToken ct)
    {
        var savedFile = await _fileStorageRepository.Save(command.File, command.Filename, ct);
        var added = false;
        try
        {
            added = _mediaRepository.TryAdd(savedFile.LocalFileName, savedFile.Md5, command.Category);
        }
        finally
        {
            if (!added)
                _fileStorageRepository.Delete(savedFile.LocalFileName);
        }
    }
}
