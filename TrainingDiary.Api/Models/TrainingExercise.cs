namespace TrainingDiary.Api.Models;

public sealed class TrainingExercise
{
    public int Id { get; set; }
    public int TrainingId { get; set; }
    public required string Name { get; set; }
    public int Sets { get; set; }
    public int Repetitions { get; set; }
    public decimal WeightKg { get; set; }
}