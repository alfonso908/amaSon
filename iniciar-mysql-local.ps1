$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

if (!(Test-Path -LiteralPath '.env' -PathType Leaf)) {
    throw 'Falta .env. Configura MySQL local siguiendo el README.'
}

$configuracion = @{}
foreach ($linea in Get-Content -LiteralPath '.env') {
    if ($linea -cmatch '^\s*(BD_SERVIDOR|BD_PUERTO|BD_NOMBRE|BD_USUARIO|BD_PASSWORD|MYSQL_USER|MYSQL_PASSWORD|MYSQL_ROOT_PASSWORD)\s*=(.*)$') {
        $configuracion[$Matches[1]] = $Matches[2].Trim()
    }
}
if ($configuracion['BD_SERVIDOR'] -ne '127.0.0.1' -or
    $configuracion['BD_PUERTO'] -ne '3306' -or $configuracion['BD_NOMBRE'] -ne 'amason') {
    throw 'El lanzador requiere BD_SERVIDOR=127.0.0.1, BD_PUERTO=3306 y BD_NOMBRE=amason en .env.'
}
if (!$configuracion['MYSQL_USER'] -or !$configuracion['MYSQL_PASSWORD'] -or !$configuracion['MYSQL_ROOT_PASSWORD'] -or
    $configuracion['BD_USUARIO'] -cne $configuracion['MYSQL_USER'] -or
    $configuracion['BD_PASSWORD'] -cne $configuracion['MYSQL_PASSWORD']) {
    throw 'Configura MYSQL_ROOT_PASSWORD y usa el mismo usuario y contrasena para BD_ y MYSQL_ en .env.'
}

$docker = (Get-Command docker.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if (!$docker) {
    $docker = @(
        "$env:ProgramFiles\Docker\Docker\resources\bin\docker.exe"
        "$env:LOCALAPPDATA\Programs\DockerDesktop\resources\bin\docker.exe"
    ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$docker) {
    throw 'Instala Docker Desktop para Windows.'
}

# El motor Linux de Docker Desktop se alcanza por una tuberia local de Windows.
Remove-Item Env:DOCKER_CONTEXT -ErrorAction SilentlyContinue
$motor = @('--host', 'npipe:////./pipe/dockerDesktopLinuxEngine')
$ErrorActionPreference = 'Continue'
& $docker @motor version --format '{{.Server.Version}}' 2>$null | Out-Null
$ErrorActionPreference = 'Stop'
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Arrancando Docker Desktop...'
    & $docker desktop start --timeout 120
    if ($LASTEXITCODE -ne 0) {
        throw 'Docker Desktop no pudo arrancar.'
    }
}

foreach ($variable in @('MYSQL_ROOT_PASSWORD', 'MYSQL_USER', 'MYSQL_PASSWORD')) {
    Remove-Item "Env:$variable" -ErrorAction SilentlyContinue
}

Write-Host 'Esperando a MySQL local en 127.0.0.1:3306...'
& $docker @motor compose --env-file .env -p amason-web-local -f docker-compose.yml -f docker-compose.local.yml up -d --wait --wait-timeout 180 mysql
if ($LASTEXITCODE -ne 0) {
    throw 'MySQL local no pudo arrancar. Revisa la salida de Docker.'
}
