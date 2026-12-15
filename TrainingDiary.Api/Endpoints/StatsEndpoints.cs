using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TrainingDiary.Api.Data;

namespace TrainingDiary.Api.Endpoints;

internal static class StatsEndpoints
{
    public static async Task<IResult> GetSummaryAsync(
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        var summary = await database.Users
            .Where(account => account.Id == userId)
            .Select(account => new
            {
                TrainingCount = account.Trainings.Count,
                TotalVolumeKg = account.Trainings.SelectMany(training => training.Exercises)
                    .Sum(exercise => (decimal?)(exercise.WeightKg * exercise.Repetitions * exercise.Sets)) ?? 0m
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (summary is null)
        {
            return Results.Unauthorized();
        }

        var names = await database.Trainings
            .Where(training => training.UserId == userId)
            .SelectMany(training => training.Exercises)
            .Select(exercise => exercise.Name)
            .Distinct()
            .OrderBy(name => name)
            .ToListAsync(cancellationToken);

        return Results.Ok(new { summary.TrainingCount, summary.TotalVolumeKg, ExerciseNames = names });
    }

    public static async Task<IResult> GetProgressAsync(
        string? exerciseName,
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        var name = exerciseName?.Trim();
        if (name is null || name.Length is < 1 or > 150)
        {
            return Results.BadRequest(new { code = "EXERCISE_NAME_REQUIRED", message = "Выбери упражнение из списка." });
        }

        var progress = await (
            from training in database.Trainings
            where training.UserId == userId
            from exercise in training.Exercises
            where exercise.Name == name
            group exercise by training.Date into day
            orderby day.Key
            select new ExerciseProgressPoint(day.Key, day.Max(exercise => exercise.WeightKg)))
            .ToListAsync(cancellationToken);

        return Results.Ok(progress);
    }
}

internal sealed record ExerciseProgressPoint(DateOnly Date, decimal MaxWeightKg);
