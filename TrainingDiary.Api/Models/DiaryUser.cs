namespace TrainingDiary.Api.Models;

public sealed class DiaryUser
{
    public int Id { get; set; }
    public required string Login { get; set; }
    public required string PasswordHash { get; set; }

    public ICollection<Training> Trainings { get; } = new List<Training>();
}
