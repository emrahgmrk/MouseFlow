@echo off
chcp 65001 >nul
rem ============================================================
rem  MouseFlow - tek dosya self-contained .exe derleme betigi
rem  Kullanim: build.bat   (proje kok dizininde calistirin)
rem ============================================================

where dotnet >nul 2>nul
if errorlevel 1 (
    echo HATA: dotnet bulunamadi. Once .NET 8 SDK kurun:
    echo   https://dotnet.microsoft.com/download/dotnet/8.0
    exit /b 1
)

echo [1/2] Bagimliliklar geri yukleniyor...
dotnet restore || exit /b 1

echo [2/2] Self-contained tek .exe uretiliyor (birkac dakika surebilir)...
dotnet publish -c Release -r win-x64 --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:EnableCompressionInSingleFile=true || exit /b 1

echo.
echo Tamamlandi:
echo   bin\Release\net8.0-windows\win-x64\publish\MouseFlow.exe
pause
