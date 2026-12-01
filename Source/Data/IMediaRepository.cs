using ImoutoPicsBot.Data.Models;

namespace ImoutoPicsBot.Data;

public interface IMediaRepository
{
    IReadOnlyCollection<Media> GetNotPosted();
    
    Media? GetByName(string fullFileName);
    
    bool TryAdd(string name, string md5, string? category);
    
    int GetNotPostedCount();
}
