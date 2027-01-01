$ErrorActionPreference = "Stop"

Write-Host "Running unit tests..." -ForegroundColor Cyan
dotnet test tests\WinOptSuite.Core.Tests\WinOptSuite.Core.Tests.csproj -c Release

Write-Host "Publishing standalone single-file executable (win-x64)..." -ForegroundColor Cyan
dotnet publish src\WinOptSuite.App\WinOptSuite.App.csproj -c Release -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o dist\win-x64-standalone

Write-Host "Publishing lightweight framework-dependent executable (win-x64)..." -ForegroundColor Cyan
Remove-Item -Recurse -Force -ErrorAction SilentlyContinue src\WinOptSuite.App\obj
dotnet publish src\WinOptSuite.App\WinOptSuite.App.csproj -c Release -r win-x64 `
    --no-self-contained `
    -p:SelfContained=false `
    -p:PublishSingleFile=true `
    -o dist\win-x64-light

Write-Host "Done! Outputs are in .\dist\" -ForegroundColor Green
