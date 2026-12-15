# Run in Windows PowerShell with the same Windows account that owns LocalDB.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '..\TrainingDiary.Api\TrainingDiary.Api.csproj'
$runId = [guid]::NewGuid().ToString('N')
$databaseName = "TrainingDiary_Check_$runId"
$tempPath = Join-Path $env:TEMP $databaseName
$null = New-Item $tempPath -ItemType Directory
$master = 'Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=10'
$connection = New-Object System.Data.SqlClient.SqlConnection $master
$databaseCreated = $false
$serverProcess = $null

function Invoke-Sql([string]$sql) {
    $command = $connection.CreateCommand()
    try {
        $command.CommandText = $sql
        $null = $command.ExecuteNonQuery()
    } finally { $command.Dispose() }
}

function Request([string]$method, [string]$path, [int]$expected, [string]$token = '', $body = $null) {
    $options = @{ Uri = "$baseUrl$path"; Method = $method; UseBasicParsing = $true; TimeoutSec = 30 }
    if ($token) { $options.Headers = @{ Authorization = "Bearer $token" } }
    if ($null -ne $body) {
        $options.ContentType = 'application/json; charset=utf-8'
        $options.Body = [Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Compress))
    }
    try {
        $response = Invoke-WebRequest @options
        $status = [int]$response.StatusCode
    } catch {
        if ($null -eq $_.Exception.Response) { throw }
        $status = [int]$_.Exception.Response.StatusCode
        $_.Exception.Response.Dispose()
        $response = $null
    }
    if ($status -ne $expected) { throw "$method $path returned HTTP $status, expected $expected." }
    if ($null -ne $response -and $response.Content -and $response.Headers['Content-Type'] -like '*json*') {
        return ($response.Content | ConvertFrom-Json)
    }
}

function Check([bool]$condition, [string]$what) {
    if (-not $condition) { throw "Check failed: $what" }
}

try {
    & dotnet build $project --artifacts-path $tempPath -m:1 --nologo
    if ($LASTEXITCODE -ne 0) { throw 'API build failed.' }
    $connection.Open()
    Invoke-Sql "CREATE DATABASE [$databaseName]"
    $databaseCreated = $true
    $connection.ChangeDatabase($databaseName)
    $schema = Join-Path $PSScriptRoot '..\TrainingDiary.Api\Data\CreateTables.sql'
    Invoke-Sql (Get-Content -LiteralPath $schema -Raw)
    # Recreate the previous release's three-table database in this disposable database.
    Invoke-Sql @'
DROP TABLE dbo.Sessions;
INSERT INTO dbo.Users(Login, PasswordHash) VALUES ('legacy-user', 'test-fixture');
INSERT INTO dbo.Trainings(UserId, [Date]) SELECT Id, '2025-01-01' FROM dbo.Users WHERE Login='legacy-user';
INSERT INTO dbo.Exercises(TrainingId, Name, Sets, Repetitions, WeightKg)
SELECT Id, 'Legacy exercise', 3, 8, 40 FROM dbo.Trainings;
'@
    $connection.ChangeDatabase('master')

    $dll = Join-Path $tempPath 'bin\TrainingDiary.Api\debug\TrainingDiary.Api.dll'
    $logPath = Join-Path $tempPath 'server-output.log'
    $startInfo = New-Object Diagnostics.ProcessStartInfo
    $startInfo.FileName = (Get-Command dotnet).Source
    $startInfo.Arguments = '"' + $dll + '" --urls https://127.0.0.1:0'
    $startInfo.WorkingDirectory = Split-Path $dll
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $startInfo.EnvironmentVariables['ConnectionStrings__TrainingDiary'] = $master.Replace('Database=master', "Database=$databaseName")
    $startInfo.EnvironmentVariables['JournalDirectory'] = $tempPath
    $startInfo.EnvironmentVariables['Logging__LogLevel__Default'] = 'Warning'
    $startInfo.EnvironmentVariables['Logging__LogLevel__Microsoft.Hosting.Lifetime'] = 'Information'
    $serverProcess = [Diagnostics.Process]::Start($startInfo)
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        $lineTask = $serverProcess.StandardOutput.ReadLineAsync()
        $remaining = [int]($deadline - [DateTime]::UtcNow).TotalMilliseconds
        if ($remaining -le 0 -or -not $lineTask.Wait($remaining)) { throw 'Server startup timed out.' }
        $line = $lineTask.Result
        if ($null -eq $line) { throw 'Server stopped before opening its HTTPS endpoint.' }
        Add-Content $logPath $line
    } until ($line -match 'https://127\.0\.0\.1:(\d+)')
    $baseUrl = "https://localhost:$($Matches[1])"
    $remainingOutput = $serverProcess.StandardOutput.ReadToEndAsync()

    Check ((Request GET '/api/health' 200).status -eq 'ok') 'health'
    $null = Request GET '/swagger/index.html' 200
    $spec = Request GET '/swagger/v1/swagger.json' 200
    Check ($null -ne $spec.paths.'/api/auth/logout'.post) 'logout in Swagger'

    $a = @{ login = 'test-owner'; password = [guid]::NewGuid().ToString() }
    $b = @{ login = 'test-second'; password = [guid]::NewGuid().ToString() }
    $null = Request POST '/api/auth/register' 400 '' @{ login = 'abc'; password = $a.password }
    $null = Request POST '/api/auth/register' 400 '' @{ login = $a.login; password = 'short' }
    $firstUser = Request POST '/api/auth/register' 201 '' $a
    Invoke-Sql "IF NOT EXISTS (SELECT 1 FROM [$databaseName].dbo.Exercises WHERE Name='Legacy exercise' AND WeightKg=40) THROW 50000, 'Legacy data lost.', 1;"
    $null = Request POST '/api/auth/register' 409 '' $a
    $null = Request POST '/api/auth/register' 201 '' $b
    $null = Request POST '/api/auth/login' 401 '' @{ login = $a.login; password = 'wrong-password' }
    $login = Request POST '/api/auth/login' 200 '' $a
    Check ($login.expiresIn -eq 86400) '24-hour lifetime'
    $owner = $login.accessToken
    $other = (Request POST '/api/auth/login' 200 '' $b).accessToken
    Check ((Request GET '/api/auth/me' 200 $owner).id -eq $firstUser.id) 'current user'
    $null = Request GET '/api/trainings' 401
    $null = Request GET '/api/trainings' 401 'invalid'
    $null = Request POST '/api/trainings' 400 $owner @{ date = 'invalid-date' }

    $old = Request POST '/api/trainings' 201 $owner @{ date = '2026-01-01' }
    $new = Request POST '/api/trainings' 201 $owner @{ date = '2026-01-02' }
    $path = "/api/trainings/$($old.id)"
    $null = Request PUT $path 200 $owner @{ date = '2025-12-31' }
    Check ((Request GET $path 200 $owner).date -eq '2025-12-31') 'training update'
    $list = @(Request GET '/api/trainings' 200 $owner)
    Check ($list.Count -eq 2 -and $list[0].id -eq $new.id) 'date order'
    Check (@(Request GET '/api/trainings' 200 $other).Count -eq 0) 'private list'
    $null = Request GET $path 403 $other
    $null = Request DELETE $path 403 $other
    $null = Request GET '/api/trainings/0' 404 $owner

    $inputExercise = @{ name = 'Bench press'; sets = 3; repetitions = 8; weightKg = 40 }
    $null = Request POST "$path/exercises" 403 $other $inputExercise
    foreach ($field in 'sets','repetitions','weightKg') {
        $bad = $inputExercise.Clone()
        $bad[$field] = 0
        $null = Request POST "$path/exercises" 400 $owner $bad
        $bad[$field] = -1
        $null = Request POST "$path/exercises" 400 $owner $bad
    }
    $item = Request POST "$path/exercises" 201 $owner $inputExercise
    $itemPath = "/api/exercises/$($item.id)"
    Check (@(Request GET "$path/exercises" 200 $owner).Count -eq 1) 'exercise list'
    Check ((Request GET $itemPath 200 $owner).weightKg -eq 40) 'exercise read'
    $null = Request PUT $itemPath 403 $other $inputExercise
    $null = Request DELETE $itemPath 403 $other
    $inputExercise.weightKg = 45
    $null = Request PUT $itemPath 200 $owner $inputExercise
    $null = Request POST "/api/trainings/$($new.id)/exercises" 201 $owner $inputExercise
    $summary = Request GET '/api/stats' 200 $owner
    Check ($summary.trainingCount -eq 2 -and $summary.totalVolumeKg -eq 2160) 'training count and volume'
    foreach ($route in '/api/stats/progress/Bench%20press','/api/stats/progress?exerciseName=Bench%20press') {
        $points = @(Request GET $route 200 $owner)
        Check ($points.Count -eq 2 -and $points[0].date -eq '2025-12-31' -and $points[0].maxWeightKg -eq 45) 'progress by date'
    }
    Check ((Request GET '/api/stats' 200 $other).totalVolumeKg -eq 0) 'private statistics'
    $inputExercise.weightKg = 35
    $null = Request POST "$path/exercises" 201 $owner $inputExercise
    $byDay = @(Request GET '/api/stats/progress/Bench%20press' 200 $owner)
    Check ($byDay.Count -eq 2 -and $byDay[0].maxWeightKg -eq 45) 'maximum within one date'
    $null = Request DELETE $itemPath 204 $owner
    $null = Request GET $itemPath 404 $owner
    $cascade = Request POST "$path/exercises" 201 $owner $inputExercise
    $null = Request DELETE $path 204 $owner
    $null = Request GET "/api/exercises/$($cascade.id)" 404 $owner

    $secondSession = (Request POST '/api/auth/login' 200 '' $a).accessToken
    $null = Request POST '/api/auth/logout' 204 $owner
    $null = Request GET '/api/auth/me' 401 $owner
    $null = Request GET '/api/auth/me' 200 $secondSession
    Invoke-Sql "UPDATE [$databaseName].dbo.Sessions SET ExpiresAt = DATEADD(day,-1,SYSUTCDATETIME()) WHERE UserId = $([int]$firstUser.id)"
    $null = Request GET '/api/auth/me' 401 $secondSession
    $null = Request GET '/api/auth/me' 200 $other
    Write-Host 'OK: database upgrade, Swagger, validation, authentication, CRUD, ownership, statistics, cascade, expiry and logout.'
} finally {
    if ($null -ne $serverProcess) {
        if (-not $serverProcess.HasExited) { $serverProcess.Kill(); $serverProcess.WaitForExit() }
        if ($null -ne $remainingOutput) { Add-Content $logPath $remainingOutput.Result }
        $serverProcess.Dispose()
    }
    try {
        if ($databaseCreated) {
            $connection.ChangeDatabase('master')
            Invoke-Sql "ALTER DATABASE [$databaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE"
            Invoke-Sql "DROP DATABASE [$databaseName]"
        }
    } finally { $connection.Dispose() }
}
