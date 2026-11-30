# Read only the public API URL; never pass the server .env to the Flutter compiler.
$ErrorActionPreference = 'Stop'
$apiUrl = $env:API_BASE_URL
if ($null -eq $apiUrl) {
    $envPath = Join-Path $PSScriptRoot '../.env'
    if (!(Test-Path -LiteralPath $envPath)) {
        throw 'Crie o .env na raiz a partir do .env.example.'
    }
    foreach ($line in Get-Content -LiteralPath $envPath) {
        if ($line -match '^\s*API_BASE_URL\s*=(.*)$') {
            $apiUrl = $Matches[1].Trim()
            if ($apiUrl.Length -ge 2 -and
                (($apiUrl.StartsWith('"') -and $apiUrl.EndsWith('"')) -or
                 ($apiUrl.StartsWith("'") -and $apiUrl.EndsWith("'")))) {
                $apiUrl = $apiUrl.Substring(1, $apiUrl.Length - 2)
            }
        }
    }
}
if ($null -eq $apiUrl) { throw 'Configure API_BASE_URL no .env (vazio seleciona demonstração).' }
Push-Location $PSScriptRoot
try {
    & flutter run "--dart-define=API_BASE_URL=$apiUrl" @args
    $flutterExitCode = $LASTEXITCODE
} finally {
    Pop-Location
}
exit $flutterExitCode
