# Gera app\Escudeiro.exe (arquivo único, não precisa instalar o .NET). Exige o SDK do .NET 10.
# Se o SDK não estiver no PATH, aponte a pasta dele em DOTNET_ROOT.
$ErrorActionPreference = 'Stop'
$dotnet = if ($env:DOTNET_ROOT -and (Test-Path "$env:DOTNET_ROOT\dotnet.exe")) { "$env:DOTNET_ROOT\dotnet.exe" } else { 'dotnet' }
& $dotnet publish "$PSScriptRoot\src" -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:ContinuousIntegrationBuild=true -o "$PSScriptRoot\app"
exit $LASTEXITCODE
