using ImoutoPicsBot.Configuration;
using ImoutoPicsBot.Data;
using ImoutoPicsBot.Data.Models;
using ImoutoPicsBot.ImageProcessing;
using Telegram.Bot.Types;

namespace ImoutoPicsBot.Cqrs;

public record TryPost : IRequest;

internal class TryPostHandler : IRequestHandler<TryPost>
{
    private const int MaxAlbumSize = 10;

    private readonly TimeSpan _postInterval;
    private readonly int _niceHoursStart;
    private readonly int _niceHoursEnd;
    private readonly string _targetChat;
    
    private readonly IMediaRepository _mediaRepository;
    private readonly IPostInfoRepository _postInfoRepository;
    private readonly IFileStorageRepository _fileStorageRepository;
    private readonly ITelegramBotClient _telegramBotClient;
    private readonly ITelegramPreparer _telegramPreparer;
    private readonly ILogger<TryPostHandler> _logger;

    public TryPostHandler(
        ITelegramBotClient telegramBotClient,
        IMediaRepository mediaRepository,
        IFileStorageRepository fileStorageRepository,
        IPostInfoRepository postInfoRepository,
        IConfiguration configuration,
        ITelegramPreparer telegramPreparer,
        ILogger<TryPostHandler> logger)
    {
        _telegramBotClient = telegramBotClient;
        _mediaRepository = mediaRepository;
        _fileStorageRepository = fileStorageRepository;
        _postInfoRepository = postInfoRepository;
        _telegramPreparer = telegramPreparer;
        _logger = logger;
        _postInterval = TimeSpan.FromHours(configuration.GetValue<int>("PostEveryHours"));
        _niceHoursStart = configuration.GetValue<int>("NiceHoursStart");
        _niceHoursEnd = configuration.GetValue<int>("NiceHoursEnd");
        _targetChat = configuration.GetRequiredValue<string>("TargetChat");
    }

    public async Task Handle(TryPost command, CancellationToken ct)
    {
        var pending = _mediaRepository.GetNotPosted();
        if (pending.Count == 0)
            return;

        var history = _postInfoRepository.GetHistory().ToLookup(x => x.Category);
        var now = DateTimeOffset.UtcNow;
        var hourInMsc = now.ToOffset(TimeSpan.FromHours(3)).Hour;
        var isNiceHour = hourInMsc >= _niceHoursStart && hourInMsc < _niceHoursEnd;

        foreach (var queue in pending.GroupBy(x => x.Category))
        {
            ct.ThrowIfCancellationRequested();
            var batch = queue.OrderBy(x => x.Id).Take(MaxAlbumSize).ToList();
            var info = history[queue.Key].FirstOrDefault() ?? new PostsInfo { Category = queue.Key };
            if (batch.Count < MaxAlbumSize && (!isNiceHour || now - info.LastPostedOn <= _postInterval))
                continue;

            try
            {
                await PostNext(batch, info, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogError(ex, "Unable to post category {Category}", queue.Key);
            }
        }
    }

    private async Task PostNext(IReadOnlyList<Media> batch, PostsInfo info, CancellationToken ct)
    {
        var streams = new List<Stream>();
        var prepared = new List<(Media Item, InputFileStream File, bool IsVideo)>();
        try
        {
            foreach (var item in batch)
            {
                try
                {
                    var (file, size) = _fileStorageRepository.Get(item.Name);
                    streams.Add(file);

                    var isVideo = Path.GetExtension(item.Name).ToLowerInvariant() is ".mp4" or ".webm" or ".swf";
                    var content = isVideo ? file : _telegramPreparer.Prepare(file, size);
                    if (content != file)
                        streams.Add(content);

                    prepared.Add((item, new InputFileStream(content, Path.GetFileName(item.Name)), isVideo));
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Unable to prepare {Name}", item.Name);
                }
            }

            if (prepared.Count == 0)
                return;

            Message[] messages;
            if (prepared.Count == 1)
            {
                var (_, file, isVideo) = prepared[0];
                var message = isVideo
                    ? await _telegramBotClient.SendVideoAsync(_targetChat, file, cancellationToken: ct)
                    : await _telegramBotClient.SendPhotoAsync(_targetChat, file, cancellationToken: ct);
                messages = new[] { message };
            }
            else
            {
                var album = prepared.Select(x => x.IsVideo
                    ? (IAlbumInputMedia)new InputMediaVideo(x.File)
                    : new InputMediaPhoto(x.File));
                messages = await _telegramBotClient.SendMediaGroupAsync(_targetChat, album, cancellationToken: ct);
            }

            var sent = prepared.Zip(messages, (file, message) => (file.Item, message.Chat.Id, message.MessageId));
            _postInfoRepository.RecordPost(info, sent.ToList());
        }
        finally
        {
            foreach (var stream in streams)
                await stream.DisposeAsync();
        }
    }
}
