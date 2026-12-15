namespace TrainingDiary.Api.Models;

public sealed class Training
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateOnly Date { get; set; }

    public ICollection<TrainingExercise> Exercises { get; } = new List<TrainingExercise>();
}
