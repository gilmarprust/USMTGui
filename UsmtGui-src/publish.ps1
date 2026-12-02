<#
  Compila e copia para a pasta portable:
    UsmtGui.exe                (verificador, .NET Framework 4.8)  -> raiz
    runtime\UsmtGui.App.exe    (app WPF, .NET 10)                 -> runtime\
    runtime\UsmtGui.Setup.exe  (assistente, .NET Framework 4.8)   -> runtime\
  A raiz portable é a pasta acima de UsmtGui-src, por padrão.

  Uso:  .\publish.ps1            -> copia para ..\
        .\publish.ps1 -Output D:\USMT
#>
param(
    [string]$Output = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
$temp = Join-Path $env:TEMP 'UsmtGui-publish'
if (Test-Path $temp) { Remove-Item $temp -Recurse -Force }

dotnet test "$PSScriptRoot\tests\UsmtGui.Tests\UsmtGui.Tests.csproj" -c Release
if ($LASTEXITCODE -ne 0) { throw 'Os testes falharam.' }

dotnet publish "$PSScriptRoot\src\UsmtGui.Wpf\UsmtGui.Wpf.csproj" -c Release -o "$temp\app"
if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar o UsmtGui.exe.' }

dotnet build "$PSScriptRoot\src\UsmtGui.Setup\UsmtGui.Setup.csproj" -c Release -o "$temp\setup"
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o UsmtGui.Setup.exe.' }

dotnet build "$PSScriptRoot\src\UsmtGui.Launcher\UsmtGui.Launcher.csproj" -c Release -o "$temp\launcher"
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o UsmtGui.exe (verificador).' }

$runtime = Join-Path $Output 'runtime'
New-Item -ItemType Directory -Force $runtime | Out-Null
Copy-Item "$temp\launcher\UsmtGui.exe" $Output -Force
Copy-Item "$temp\app\UsmtGui.App.exe" $runtime -Force
Copy-Item "$temp\setup\UsmtGui.Setup.exe" $runtime -Force
Write-Host "UsmtGui.exe em $Output; UsmtGui.App.exe e UsmtGui.Setup.exe em $runtime"
