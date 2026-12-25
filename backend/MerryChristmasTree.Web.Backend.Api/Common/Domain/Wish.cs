namespace MerryChristmasTree.Web.Backend.Domain;

public class Wish
{
    public Guid Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

// возможно, при написании желания/пожелания на новый год, высвечивать уже отправленные пожелания другими людьми
// 