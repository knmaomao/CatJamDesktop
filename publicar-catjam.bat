@echo off
setlocal

rem ============================================================
rem  Gera o CatJamDesktop.exe pronto para usar (versao Release).
rem
rem  Como usar:
rem   1. Copie este arquivo para dentro da pasta CatJamDesktop
rem      (a que tem o arquivo CatJamDesktop.csproj).
rem   2. De dois cliques nele.
rem   3. O programa pronto aparece na subpasta "publish".
rem
rem  Requisito: .NET 10 SDK instalado (o mesmo que voce ja usa
rem  para compilar o projeto).
rem ============================================================

cd /d "%~dp0"

if not exist "CatJamDesktop.csproj" (
  echo ERRO: CatJamDesktop.csproj nao encontrado nesta pasta.
  echo Copie este .bat para a pasta CatJamDesktop e tente de novo.
  pause
  exit /b 1
)

echo Gerando o executavel... (a primeira vez pode demorar alguns minutos)
echo.

dotnet publish CatJamDesktop.csproj ^
  -c Release ^
  -r win-x64 ^
  --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:DebugType=None ^
  -p:DebugSymbols=false ^
  -o "%~dp0publish"

if errorlevel 1 (
  echo.
  echo A publicacao falhou. Leia a mensagem de erro acima.
  pause
  exit /b 1
)

rem O video do gato precisa ficar em Assets\ ao lado do .exe.
rem Garante que a pasta foi copiada.
if not exist "%~dp0publish\Assets\catjam.webm" (
  mkdir "%~dp0publish\Assets" 2>nul
  copy /y "%~dp0Assets\catjam.webm" "%~dp0publish\Assets\catjam.webm" >nul
)

echo.
echo Pronto! Seu programa esta em:
echo   %~dp0publish\CatJamDesktop.exe
echo.
echo Para mover o programa para outro lugar, leve a pasta "publish"
echo inteira (o .exe e a pasta Assets precisam ficar juntos).
echo.

explorer "%~dp0publish"
pause
endlocal
