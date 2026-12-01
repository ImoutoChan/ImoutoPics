using ImoutoPicsBot.Data.Models;

namespace ImoutoPicsBot.Data;

public interface IPostInfoRepository
{
    IReadOnlyCollection<PostsInfo> GetHistory();

    void RecordPost(PostsInfo info, IReadOnlyCollection<(Media Media, long ChatId, int MessageId)> sent);
}
