using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TrainingDiary.Api.Data;
using TrainingDiary.Api.Models;

namespace TrainingDiary.Api.Endpoints;

internal static class AuthEndpoints
{
    internal const string SessionClaim = "session_id";
    public static async Task<IResult> RegisterAsync(
        AuthRequest registration,
        HttpRequest request,
        TrainingDiaryDbContext database,
        DatabaseSetup setup,
        IPasswordHasher<DiaryUser> passwordHasher,
        CancellationToken cancellationToken)
    {
        if (!request.IsHttps)
        {
            return Results.BadRequest(new { code = "HTTPS_REQUIRED", message = "Отправь запрос через HTTPS." });
        }

        var login = registration.Login?.Trim() ?? string.Empty;
        if (login.Length is < 4 or > 100)
        {
            return Results.BadRequest(new { code = "INVALID_LOGIN", message = "Введи логин длиной от 4 до 100 символов." });
        }

        var password = registration.Password;
        if (string.IsNullOrWhiteSpace(password) || password.Length is < 8 or > 128)
        {
            return Results.BadRequest(new { code = "INVALID_PASSWORD", message = "Введи пароль длиной от 8 до 128 символов." });
        }

        var user = new DiaryUser { Login = login, PasswordHash = string.Empty };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        await setup.EnsureAsync(database, cancellationToken);
        database.Users.Add(user);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Results.Conflict(new { code = "LOGIN_TAKEN", message = "Этот логин уже занят. Выбери другой." });
        }

        return Results.Json(new { user.Id, user.Login }, statusCode: StatusCodes.Status201Created);
    }
    public static async Task<IResult> LoginAsync(
        AuthRequest credentials,
        HttpRequest request,
        TrainingDiaryDbContext database,
        DatabaseSetup setup,
        IPasswordHasher<DiaryUser> passwordHasher,
        IOptionsMonitor<BearerTokenOptions> bearerOptions,
        CancellationToken cancellationToken)
    {
        if (!request.IsHttps)
        {
            return Results.BadRequest(new { code = "HTTPS_REQUIRED", message = "Отправь запрос через HTTPS." });
        }

        var login = credentials.Login?.Trim() ?? string.Empty;
        var password = credentials.Password;
        if (login.Length is < 4 or > 100 || string.IsNullOrWhiteSpace(password) || password.Length is < 8 or > 128)
        {
            return InvalidCredentials();
        }

        await setup.EnsureAsync(database, cancellationToken);
        var user = await database.Users.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Login == login, cancellationToken);
        if (user is null || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password)
            == PasswordVerificationResult.Failed)
        {
            return InvalidCredentials();
        }

        const string scheme = BearerTokenDefaults.AuthenticationScheme;
        var options = bearerOptions.Get(scheme);
        var now = (options.TimeProvider ?? TimeProvider.System).GetUtcNow();
        var expiresAt = now.Add(options.BearerTokenExpiration);
        var session = new UserSession { Id = Guid.NewGuid(), UserId = user.Id, ExpiresAt = expiresAt };
        await database.Sessions.Where(value => value.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
        database.Sessions.Add(session);
        await database.SaveChangesAsync(cancellationToken);
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.Login),
                new Claim(SessionClaim, session.Id.ToString())
            ],
            scheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = expiresAt },
            scheme);

        return Results.Ok(new
        {
            tokenType = scheme,
            accessToken = options.BearerTokenProtector.Protect(ticket),
            expiresIn = (long)options.BearerTokenExpiration.TotalSeconds
        });
    }

    public static IResult GetCurrentUser(ClaimsPrincipal user)
    {
        if (!TryGetUserId(user, out var id))
        {
            return Results.Unauthorized();
        }

        return Results.Ok(new { id, login = user.Identity?.Name });
    }

    public static async Task<IResult> LogoutAsync(ClaimsPrincipal user, TrainingDiaryDbContext database,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(user.FindFirstValue(SessionClaim), out var sessionId) || !TryGetUserId(user, out var userId))
            return Results.Unauthorized();

        await database.Sessions.Where(value => value.Id == sessionId && value.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        return Results.NoContent();
    }

    internal static bool TryGetUserId(ClaimsPrincipal user, out int id) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out id);

    private static IResult InvalidCredentials() =>
        Results.Json(
            new { code = "INVALID_CREDENTIALS", message = "Проверь логин и пароль." },
            statusCode: StatusCodes.Status401Unauthorized);
}

internal sealed record AuthRequest(string? Login, string? Password);
