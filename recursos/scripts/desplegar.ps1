param(
    [ValidateSet('development','production')][string]$Ambiente = 'development',
    [switch]$Simular,
    [switch]$Confirmar,
    [switch]$VerificarEconomia
)
$ErrorActionPreference = 'Stop'
$ProjectId = $env:UGS_PROJECT_ID
if ([string]::IsNullOrWhiteSpace($ProjectId)) { throw 'Define UGS_PROJECT_ID en la sesión; no lo guardes en el script.' }
if ($Ambiente -eq 'production' -and -not $Confirmar) { throw 'Production requiere -Confirmar explícito.' }
$Root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$TestProject = Join-Path $Root 'Tienda/TestProject'
$ModuleSolution = Join-Path $Root 'Tienda/Tienda.sln'
$Config = @(
    'Assets/RemoteConfig/S06Economy.rc',
    'Assets/RemoteConfig/S08-rivales-npc.rc',
    'Assets/RemoteConfig/S10-progresion.rc',
    'Assets/RemoteConfig/S11-temporada.rc',
    'Assets/RemoteConfig/S12-campana-evento.rc',
    'Assets/UGS/Leaderboards/trofeos_dvsc.lb',
    'Assets/UGS/Access/S11-politica-ranking.ac'
) | ForEach-Object { Join-Path $Root $_ } | Where-Object { Test-Path $_ }
Write-Host "Destino UGS: $ProjectId / $Ambiente"
Write-Host 'Fase 1/4: pruebas .NET 9'
dotnet test $TestProject -c Release --no-restore --logger 'console;verbosity=minimal'
if ($LASTEXITCODE -ne 0) { throw "dotnet test finalizó con código $LASTEXITCODE; despliegue cancelado." }
if ($Simular) {
    Write-Host 'SIMULACIÓN: recursos UGS y módulo que se publicarían:'
    $Config | ForEach-Object { Write-Host "  $_" }
    Write-Host "  $ModuleSolution"
    exit 0
}
Write-Host 'Fase 2/4: configuraciones UGS (se omite backup ZIP por restricción de entrega)'
ugs deploy @Config --project-id $ProjectId --environment-name $Ambiente
if ($LASTEXITCODE -ne 0) { throw 'Falló despliegue de configuración UGS.' }
Write-Host 'Fase 3/4: módulo Cloud Code'
dotnet build $ModuleSolution -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación del módulo; despliegue cancelado.' }
ugs deploy $ModuleSolution --project-id $ProjectId --environment-name $Ambiente
if ($LASTEXITCODE -ne 0) { throw 'Falló el despliegue Tienda.sln.' }
Write-Host 'Fase 4/4: destino y marca del módulo requieren consulta de hora/version en UGS.'
if ($VerificarEconomia -and $Ambiente -ne 'development') { throw 'Verificación económica crea datos y solo se permite en development.' }
if ($VerificarEconomia) { Write-Warning 'Verificación económica remota no implementada en este script; ejecutar recursos/pruebas en development.' }
