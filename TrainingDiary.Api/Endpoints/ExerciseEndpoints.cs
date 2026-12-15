using System.Security.Claims;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TrainingDiary.Api.Data;
using TrainingDiary.Api.Models;

namespace TrainingDiary.Api.Endpoints;

internal static class ExerciseEndpoints
{
    public static async Task<IResult> ListAsync(
        int id,
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        var exercises = await database.Trainings
            .Where(training => training.Id == id && training.UserId == userId)
            .Select(training => training.Exercises.OrderBy(exercise => exercise.Id)
                .Select(exercise => new ExerciseResponse(
                    exercise.Id, exercise.Name, exercise.Sets, exercise.Repetitions, exercise.WeightKg))
                .ToList())
            .SingleOrDefaultAsync(cancellationToken);

        return exercises is null
            ? await TrainingEndpoints.MissingOrForbiddenAsync(id, database, cancellationToken)
            : Results.Ok(exercises);
    }

    public static async Task<IResult> GetAsync(
        int id,
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        var exercise = await OwnedExercises(id, userId, database)
            .Select(exercise => new ExerciseResponse(
                exercise.Id, exercise.Name, exercise.Sets, exercise.Repetitions, exercise.WeightKg))
            .SingleOrDefaultAsync(cancellationToken);

        return exercise is null
            ? await MissingOrForbiddenAsync(id, database, cancellationToken)
            : Results.Ok(exercise);
    }

    public static async Task<IResult> CreateAsync(
        int id,
        ExerciseRequest request,
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        var name = request.Name?.Trim();
        if (Validate(request, name) is { } validationError)
        {
            return validationError;
        }

        var ownsTraining = await database.Trainings
            .AnyAsync(training => training.Id == id && training.UserId == userId, cancellationToken);
        if (!ownsTraining)
        {
            return await TrainingEndpoints.MissingOrForbiddenAsync(id, database, cancellationToken);
        }

        var exercise = new TrainingExercise
        {
            TrainingId = id,
            Name = name!,
            Sets = request.Sets,
            Repetitions = request.Repetitions,
            WeightKg = request.WeightKg
        };
        database.Exercises.Add(exercise);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 547 })
        {
            var trainingExists = await database.Trainings
                .AnyAsync(training => training.Id == id, cancellationToken);
            if (trainingExists)
            {
                throw;
            }

            return TrainingEndpoints.TrainingNotFound();
        }

        return Results.Created($"/api/exercises/{exercise.Id}", new ExerciseResponse(
            exercise.Id, exercise.Name, exercise.Sets, exercise.Repetitions, exercise.WeightKg));
    }

    public static async Task<IResult> UpdateAsync(
        int id,
        ExerciseRequest request,
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        var name = request.Name?.Trim();
        if (Validate(request, name) is { } validationError)
        {
            return validationError;
        }

        var changed = await OwnedExercises(id, userId, database)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(exercise => exercise.Name, name!)
                .SetProperty(exercise => exercise.Sets, request.Sets)
                .SetProperty(exercise => exercise.Repetitions, request.Repetitions)
                .SetProperty(exercise => exercise.WeightKg, request.WeightKg), cancellationToken);

        return changed == 0
            ? await MissingOrForbiddenAsync(id, database, cancellationToken)
            : Results.Ok(new ExerciseResponse(id, name!, request.Sets, request.Repetitions, request.WeightKg));
    }

    public static async Task<IResult> DeleteAsync(
        int id,
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        var deleted = await OwnedExercises(id, userId, database).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0
            ? await MissingOrForbiddenAsync(id, database, cancellationToken)
            : Results.NoContent();
    }

    private static IQueryable<TrainingExercise> OwnedExercises(
        int id,
        int userId,
        TrainingDiaryDbContext database) =>
        database.Exercises.Where(exercise => exercise.Id == id &&
            database.Trainings.Any(training => training.Id == exercise.TrainingId && training.UserId == userId));

    private static IResult? Validate(ExerciseRequest request, string? name)
    {
        if (name is null || name.Length is < 1 or > 150)
        {
            return Results.BadRequest(new { code = "INVALID_EXERCISE_NAME", message = "Введи название упражнения длиной от 1 до 150 символов." });
        }

        if (request.Sets <= 0 || request.Repetitions <= 0)
        {
            return Results.BadRequest(new { code = "INVALID_EXERCISE_COUNTS", message = "Укажи положительное количество подходов и повторений." });
        }

        if (request.WeightKg is <= 0 or > 9_999_999.99m || decimal.Round(request.WeightKg, 2) != request.WeightKg)
        {
            return Results.BadRequest(new { code = "INVALID_EXERCISE_WEIGHT", message = "Укажи положительный вес до 9 999 999,99 кг с точностью до сотых." });
        }

        return null;
    }

    private static async Task<IResult> MissingOrForbiddenAsync(
        int id,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        var exists = await database.Exercises.AnyAsync(exercise => exercise.Id == id, cancellationToken);
        return exists
            ? Results.Json(
                new { code = "EXERCISE_FORBIDDEN", message = "Выбери упражнение из своей тренировки." },
                statusCode: StatusCodes.Status403Forbidden)
            : Results.NotFound(new { code = "EXERCISE_NOT_FOUND", message = "Упражнение не найдено. Обнови список." });
    }
}

internal sealed record ExerciseRequest(string? Name, int Sets, int Repetitions, decimal WeightKg);
internal sealed record ExerciseResponse(int Id, string Name, int Sets, int Repetitions, decimal WeightKg);
