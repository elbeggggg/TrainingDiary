using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using TrainingDiary.Api.Endpoints;

namespace TrainingDiary.Api.Data;

internal sealed class SessionValidation(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, TrainingDiaryDbContext database, DatabaseSetup setup)
    {
        var protectedRoute = context.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is not null;
        if (protectedRoute && context.User.Identity?.IsAuthenticated == true)
        {
            if (!Guid.TryParse(context.User.FindFirstValue(AuthEndpoints.SessionClaim), out var sessionId)
                || !AuthEndpoints.TryGetUserId(context.User, out var userId))
            {
                await context.ChallengeAsync();
                return;
            }
            await setup.EnsureAsync(database, context.RequestAborted);
            if (!await database.Sessions.AnyAsync(session => session.Id == sessionId
                    && session.UserId == userId && session.ExpiresAt > DateTimeOffset.UtcNow, context.RequestAborted))
            {
                await context.ChallengeAsync();
                return;
            }
        }
        await next(context);
    }
}
