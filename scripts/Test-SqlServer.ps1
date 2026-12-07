param([string]$Image = 'mcr.microsoft.com/mssql/server:2022-latest')
$ErrorActionPreference = 'Stop'
$containerName = 'entitystorage-sql-tests-' + [guid]::NewGuid().ToString('N')
$password = 'Es!9' + [guid]::NewGuid().ToString('N')
$previousConnection = $env:ENTITYSTORAGE_TEST_SQLSERVER
$started = $false
try {
    # Local disposable Developer Edition instance. Running this script accepts the SQL Server EULA.
    docker run --detach --rm --name $containerName --publish '127.0.0.1::1433' --env 'ACCEPT_EULA=Y' --env 'MSSQL_PID=Developer' --env "MSSQL_SA_PASSWORD=$password" $Image | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not start SQL Server test container.' }
    $started = $true
    $ready = $false
    for ($attempt = 0; $attempt -lt 90; $attempt++) {
        $logs = docker logs $containerName 2>&1
        if ($logs -match 'SQL Server is now ready for client connections') { $ready = $true; break }
        Start-Sleep -Seconds 2
    }
    if (!$ready) { throw 'SQL Server test container did not become ready within 180 seconds.' }
    $binding = docker port $containerName 1433/tcp
    if ($LASTEXITCODE -ne 0 -or $binding -notmatch '^127\.0\.0\.1:(\d+)$') { throw 'Unexpected test container port binding.' }
    $port = $Matches[1]
    $env:ENTITYSTORAGE_TEST_SQLSERVER = "Server=127.0.0.1,$port;User ID=sa;Password=$password;Encrypt=True;TrustServerCertificate=True"
    $project = Join-Path $PSScriptRoot '../EntityStorage.Tests/EntityStorage.Tests.csproj'
    dotnet test $project --no-restore -v minimal -m:1 --filter 'TestCategory=SqlServerIntegration' --logger 'console;verbosity=normal'
    if ($LASTEXITCODE -ne 0) { throw 'SQL Server integration tests failed.' }
}
finally {
    $env:ENTITYSTORAGE_TEST_SQLSERVER = $previousConnection
    if ($started) { docker rm --force $containerName | Out-Null }
}
