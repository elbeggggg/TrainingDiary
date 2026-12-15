namespace TrainingDiary.Api.Models;

public sealed class UserSession
{
    public Guid Id { get; set; }
    public int UserId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
