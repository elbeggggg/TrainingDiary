using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TrainingDiary.Api.Data;
using TrainingDiary.Api.Models;

namespace TrainingDiary.Api.Endpoints;

internal static class TrainingEndpoints
{
    public static async Task<IResult> ListAsync(
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        var trainings = await database.Trainings
            .Where(training => training.UserId == userId)
            .OrderByDescending(training => training.Date)
            .ThenByDescending(training => training.Id)
            .Select(training => new TrainingResponse(training.Id, training.Date))
            .ToListAsync(cancellationToken);
        return Results.Ok(trainings);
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

        var training = await database.Trainings
            .Where(training => training.Id == id && training.UserId == userId)
            .Select(training => new TrainingResponse(training.Id, training.Date))
            .SingleOrDefaultAsync(cancellationToken);

        return training is null
            ? await MissingOrForbiddenAsync(id, database, cancellationToken)
            : Results.Ok(training);
    }

    public static async Task<IResult> CreateAsync(
        TrainingRequest request,
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        if (request.Date is not DateOnly date)
        {
            return MissingDate();
        }

        var training = new Training { Date = date, UserId = userId };
        database.Trainings.Add(training);
        await database.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/trainings/{training.Id}", new TrainingResponse(training.Id, date));
    }

    public static async Task<IResult> UpdateAsync(
        int id,
        TrainingRequest request,
        ClaimsPrincipal user,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!AuthEndpoints.TryGetUserId(user, out var userId))
        {
            return Results.Unauthorized();
        }

        if (request.Date is not DateOnly date)
        {
            return MissingDate();
        }

        var changed = await database.Trainings
            .Where(training => training.Id == id && training.UserId == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(training => training.Date, date), cancellationToken);

        return changed == 0
            ? await MissingOrForbiddenAsync(id, database, cancellationToken)
            : Results.Ok(new TrainingResponse(id, date));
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

        var deleted = await database.Trainings
            .Where(training => training.Id == id && training.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted == 0
            ? await MissingOrForbiddenAsync(id, database, cancellationToken)
            : Results.NoContent();
    }

    private static IResult MissingDate() =>
        Results.BadRequest(new { code = "DATE_REQUIRED", message = "Укажи дату тренировки." });

    internal static async Task<IResult> MissingOrForbiddenAsync(
        int id,
        TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        var exists = await database.Trainings.AnyAsync(training => training.Id == id, cancellationToken);
        return exists
            ? Results.Json(
                new { code = "TRAINING_FORBIDDEN", message = "Выбери тренировку из своего списка." },
                statusCode: StatusCodes.Status403Forbidden)
            : TrainingNotFound();
    }

    internal static IResult TrainingNotFound() =>
        Results.NotFound(new { code = "TRAINING_NOT_FOUND", message = "Тренировка не найдена. Обнови список." });

}

internal sealed record TrainingRequest(DateOnly? Date);
internal sealed record TrainingResponse(int Id, DateOnly Date);
