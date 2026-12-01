namespace ImoutoPicsBot.Data.Models;

public class PostsInfo
{
    public int Id { get; set; }
    
    public string? Category { get; set; }

    public DateTimeOffset LastPostedOn { get; set; }
}