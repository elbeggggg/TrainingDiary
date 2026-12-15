using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TrainingDiary.Client;

internal sealed class DiaryApi : IDisposable
{
    private readonly HttpClient _http;
    private readonly SessionFile _session;
    private string? _token;

    public DiaryApi()
    {
        var address = Environment.GetEnvironmentVariable("TRAININGDIARY_API_URL") ?? "https://localhost:7077/";
        if (!Uri.TryCreate(address, UriKind.Absolute, out var server) || server.Scheme != Uri.UriSchemeHttps)
            throw new DiaryApiException("Укажи HTTPS-адрес сервера в TRAININGDIARY_API_URL. Код: INVALID_SERVER.");
        _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = server,
            Timeout = TimeSpan.FromSeconds(15)
        };
        _session = new SessionFile(server);
    }

    public async Task<string?> RestoreAsync()
    {
        _token = _session.Read();
        if (_token is null) return null;
        try
        {
            return (await ReadAsync<CurrentUser>(HttpMethod.Get, "api/auth/me")).Login;
        }
        catch (DiaryApiException error) when (error.SessionExpired)
        {
            ClearSession();
            return null;
        }
    }

    public Task RegisterAsync(string login, string password) =>
        SendWithoutBodyAsync(HttpMethod.Post, "api/auth/register", new { login, password }, authorize: false);

    public async Task SignInAsync(string login, string password)
    {
        var response = await ReadAsync<SignInResponse>(
            HttpMethod.Post, "api/auth/login", new { login, password }, authorize: false);
        _session.Save(response.AccessToken);
        _token = response.AccessToken;
    }

    public Task LogoutAsync() => SendWithoutBodyAsync(HttpMethod.Post, "api/auth/logout");

    public void ClearSession()
    {
        _token = null;
        _session.Clear();
    }

    public Task<List<TrainingRow>> GetTrainingsAsync() =>
        ReadAsync<List<TrainingRow>>(HttpMethod.Get, "api/trainings");

    public Task<TrainingRow> CreateTrainingAsync(DateOnly date) =>
        ReadAsync<TrainingRow>(HttpMethod.Post, "api/trainings", new { date });

    public Task UpdateTrainingAsync(int id, DateOnly date) =>
        SendWithoutBodyAsync(HttpMethod.Put, $"api/trainings/{id}", new { date });

    public Task DeleteTrainingAsync(int id) =>
        SendWithoutBodyAsync(HttpMethod.Delete, $"api/trainings/{id}");

    public Task<List<ExerciseRow>> GetExercisesAsync(int trainingId) =>
        ReadAsync<List<ExerciseRow>>(HttpMethod.Get, $"api/trainings/{trainingId}/exercises");

    public Task CreateExerciseAsync(int trainingId, ExerciseInput exercise) =>
        SendWithoutBodyAsync(HttpMethod.Post, $"api/trainings/{trainingId}/exercises", exercise);

    public Task UpdateExerciseAsync(int id, ExerciseInput exercise) =>
        SendWithoutBodyAsync(HttpMethod.Put, $"api/exercises/{id}", exercise);

    public Task DeleteExerciseAsync(int id) =>
        SendWithoutBodyAsync(HttpMethod.Delete, $"api/exercises/{id}");

    public Task<StatsSummary> GetSummaryAsync() =>
        ReadAsync<StatsSummary>(HttpMethod.Get, "api/stats");

    public Task<List<ProgressPoint>> GetProgressAsync(string exerciseName) =>
        ReadAsync<List<ProgressPoint>>(HttpMethod.Get,
            $"api/stats/progress?exerciseName={Uri.EscapeDataString(exerciseName)}");

    public void Dispose() => _http.Dispose();

    private async Task<T> ReadAsync<T>(
        HttpMethod method, string path, object? body = null, bool authorize = true)
    {
        using var response = await SendAsync(method, path, body, authorize);
        try
        {
            return await response.Content.ReadFromJsonAsync<T>()
                ?? throw new DiaryApiException("Сервер вернул пустой ответ. Код: EMPTY_RESPONSE.");
        }
        catch (JsonException)
        {
            throw new DiaryApiException("Сервер вернул непонятный ответ. Код: INVALID_RESPONSE.");
        }
    }

    private async Task SendWithoutBodyAsync(
        HttpMethod method, string path, object? body = null, bool authorize = true)
    {
        using var response = await SendAsync(method, path, body, authorize);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, object? body = null, bool authorize = true)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (authorize)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        }

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request);
        }
        catch (HttpRequestException)
        {
            throw new DiaryApiException($"Сервер недоступен. Проверь, что он запущен на {_http.BaseAddress}. Код: CONNECTION_ERROR.");
        }
        catch (OperationCanceledException)
        {
            throw new DiaryApiException("Сервер долго не отвечает. Повтори запрос. Код: REQUEST_TIMEOUT.");
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            if (authorize && response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new DiaryApiException("Сеанс завершился. Войди ещё раз. Код: HTTP_401.", sessionExpired: true);
            }

            ApiError? error = null;
            try
            {
                error = await response.Content.ReadFromJsonAsync<ApiError>();
            }
            catch (JsonException)
            {
                // Some HTTP errors have no JSON body.
            }

            var status = (int)response.StatusCode;
            throw new DiaryApiException(error?.Message is { Length: > 0 } message
                ? $"{message} Код: {error.Code ?? $"HTTP_{status}"}."
                : $"Сервер отклонил запрос. Проверь введённые данные или попробуй позже. Код: HTTP_{status}.");
        }
    }

    private sealed record SignInResponse(string AccessToken);
    private sealed record CurrentUser(string Login);
    private sealed record ApiError(string? Code, string? Message);
}

internal sealed class DiaryApiException(string message, bool sessionExpired = false) : Exception(message)
{
    public bool SessionExpired { get; } = sessionExpired;
}

internal sealed record TrainingRow(int Id, DateOnly Date);
internal sealed record ExerciseRow(int Id, string Name, int Sets, int Repetitions, decimal WeightKg);
internal sealed record ExerciseInput(string Name, int Sets, int Repetitions, decimal WeightKg);
internal sealed record StatsSummary(int TrainingCount, decimal TotalVolumeKg, List<string> ExerciseNames);
internal sealed record ProgressPoint(DateOnly Date, decimal MaxWeightKg);
