using ImoutoPicsBot.Data.Models;
using LiteDB;

namespace ImoutoPicsBot.Data;

internal class PostInfoRepository : IPostInfoRepository
{
    private readonly ILiteDatabase _database;

    public PostInfoRepository(ILiteDatabase database) => _database = database;

    public IReadOnlyCollection<PostsInfo> GetHistory() => GetCollection().FindAll().ToList();

    public void RecordPost(PostsInfo info, IReadOnlyCollection<(Media Media, long ChatId, int MessageId)> sent)
    {
        var postedOn = DateTimeOffset.UtcNow;
        _database.BeginTrans();
        try
        {
            var media = _database.GetCollection<Media>("media");
            foreach (var (item, chatId, messageId) in sent)
            {
                item.IsPosted = true;
                item.PostedOn = postedOn;
                item.PostedChat = chatId;
                item.PostedMessageId = messageId;
                media.Update(item);
            }

            info.LastPostedOn = postedOn;
            GetCollection().Upsert(info);
            _database.Commit();
        }
        catch
        {
            _database.Rollback();
            throw;
        }
    }

    private ILiteCollection<PostsInfo> GetCollection() => _database.GetCollection<PostsInfo>("info");
}
