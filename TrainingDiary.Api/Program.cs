using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using TrainingDiary.Api.Data;
using TrainingDiary.Api.Endpoints;
using TrainingDiary.Api.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<DatabaseSetup>();

builder.Services.AddDbContext<TrainingDiaryDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("TrainingDiary")
        ?? throw new InvalidOperationException("Не настроено подключение к базе «Дневника тренировок».");
    options.UseSqlServer(connectionString);
});
builder.Services.AddScoped<IPasswordHasher<DiaryUser>, PasswordHasher<DiaryUser>>();
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme)
    .AddBearerToken(options => options.BearerTokenExpiration = TimeSpan.FromHours(24));
builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Дневник тренировок", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "Вставь accessToken из ответа на запрос входа."
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
    options.OperationFilter<PublicAccessDocumentation>();
});

var app = builder.Build();

if (app.Configuration.GetValue<bool>("InitializeDatabase"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Инициализация базы доступна в режиме разработки.");
    }

    await using var scope = app.Services.CreateAsyncScope();
    var database = scope.ServiceProvider.GetRequiredService<TrainingDiaryDbContext>();
    await scope.ServiceProvider.GetRequiredService<DatabaseSetup>().EnsureAsync(database, CancellationToken.None);
    Console.WriteLine("База TrainingDiary готова. Таблицы Users, Trainings, Exercises и Sessions доступны.");
    return;
}

app.UseMiddleware<RequestJournal>();
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var error = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    var badRequest = error is BadHttpRequestException { StatusCode: 400 };
    var databaseFailure = error is System.Data.Common.DbException or DbUpdateException
        || error?.GetBaseException() is System.Data.Common.DbException;
    context.Response.StatusCode = badRequest ? 400 : databaseFailure ? 503 : 500;
    await context.Response.WriteAsJsonAsync(badRequest
        ? new { code = "INVALID_REQUEST", message = "Проверь формат даты и значения полей." }
        : databaseFailure
            ? new { code = "DATABASE_ERROR", message = "Ошибка базы данных. Проверь работу SQL Server и повтори запрос." }
            : new { code = "SERVER_ERROR", message = "Сервер не смог выполнить запрос. Повтори попытку позже." });
}));
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseMiddleware<SessionValidation>();
app.UseAuthorization();
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/api/auth/register", AuthEndpoints.RegisterAsync);
app.MapPost("/api/auth/login", AuthEndpoints.LoginAsync);
app.MapGet("/api/auth/me", AuthEndpoints.GetCurrentUser).RequireAuthorization();
app.MapPost("/api/auth/logout", AuthEndpoints.LogoutAsync).RequireAuthorization();

var trainings = app.MapGroup("/api/trainings").RequireAuthorization();
trainings.MapGet("", TrainingEndpoints.ListAsync);
trainings.MapGet("/{id:int}", TrainingEndpoints.GetAsync);
trainings.MapPost("", TrainingEndpoints.CreateAsync);
trainings.MapPut("/{id:int}", TrainingEndpoints.UpdateAsync);
trainings.MapDelete("/{id:int}", TrainingEndpoints.DeleteAsync);

trainings.MapGet("/{id:int}/exercises", ExerciseEndpoints.ListAsync);
trainings.MapPost("/{id:int}/exercises", ExerciseEndpoints.CreateAsync);

var exercises = app.MapGroup("/api/exercises").RequireAuthorization();
exercises.MapGet("/{id:int}", ExerciseEndpoints.GetAsync);
exercises.MapPut("/{id:int}", ExerciseEndpoints.UpdateAsync);
exercises.MapDelete("/{id:int}", ExerciseEndpoints.DeleteAsync);

var stats = app.MapGroup("/api/stats").RequireAuthorization();
stats.MapGet("", StatsEndpoints.GetSummaryAsync);
stats.MapGet("/progress", StatsEndpoints.GetProgressAsync);
stats.MapGet("/progress/{exerciseName}", StatsEndpoints.GetProgressAsync);

app.Run();
