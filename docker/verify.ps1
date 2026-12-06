# Runs the backend and the frontend pre-push checks and prints a joint verdict.
# Exit code: 0 when both pass, 1 when any fails (usable from a pre-push hook).
# Usage, from the docker folder: ./verify.ps1

$compose = Join-Path $PSScriptRoot 'docker-compose-local.yml'

# The images are rebuilt first so the checks run on the current code (the unchanged layers are cached).
docker compose -f $compose --profile verify build verify-backend verify-frontend
$buildCode = $LASTEXITCODE

$results = [ordered]@{}
if ($buildCode -eq 0) {
    foreach ($service in 'verify-backend', 'verify-frontend') {
        docker compose -f $compose --profile verify run --rm $service
        $results[$service] = $LASTEXITCODE
    }
}

Write-Host ''
Write-Host '=============================='
Write-Host ' Verificacion conjunta'
Write-Host '=============================='

if ($buildCode -ne 0) {
    Write-Host 'No se pudieron construir las imagenes de verificacion.'
    Write-Host 'NO SUBIR'
    exit 1
}

$labels = @{ 'verify-backend' = 'Backend'; 'verify-frontend' = 'Frontend' }
foreach ($service in $results.Keys) {
    $verdict = if ($results[$service] -eq 0) { 'LISTO PARA SUBIR' } else { 'NO SUBIR' }
    Write-Host ('{0}: {1}' -f $labels[$service], $verdict)
}

if (($results.Values | Where-Object { $_ -ne 0 }).Count -eq 0) {
    Write-Host 'LISTO PARA SUBIR'
    exit 0
}

Write-Host 'NO SUBIR'
exit 1
