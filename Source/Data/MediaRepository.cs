using ImoutoPicsBot.Data.Models;
using LiteDB;

namespace ImoutoPicsBot.Data;

internal class MediaRepository : IMediaRepository
{
    private readonly object _addLock = new();
    private readonly ILiteDatabase _database;

    public MediaRepository(ILiteDatabase database) => _database = database;

    public IReadOnlyCollection<Media> GetNotPosted()
    {
        var collection = GetCollection();

        return collection.Query().Where(x => !x.IsPosted).ToList();
    }

    public Media? GetByName(string fullFileName)
    {
        var collection = GetCollection();

        return collection.Query().Where(x => x.Name == fullFileName).FirstOrDefault();
    }

    public int GetNotPostedCount()
    {
        var collection = GetCollection();

        return collection.Query().Where(x => !x.IsPosted).Count();
    }

    public bool TryAdd(string name, string md5, string? category)
    {
        var collection = GetCollection();
        lock (_addLock)
        {
            if (collection.Find(x => x.Md5 == md5).Any(x => x.Category == category))
                return false;

            collection.Insert(new Media
            {
                Name = name,
                Md5 = md5,
                Category = category,
                AddedOn = DateTimeOffset.UtcNow
            });
            return true;
        }
    }

    private ILiteCollection<Media> GetCollection() => _database.GetCollection<Media>("media");
}
