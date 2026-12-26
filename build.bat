@echo off
setlocal
cd /d "%~dp0"

echo === 1/2 Yayinlaniyor (self-contained, tek dosya) ===
if exist publish rmdir /s /q publish
dotnet publish SmTurn.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -o publish
if errorlevel 1 goto :hata
if not exist "publish\SmTurn.exe" (
  echo publish\SmTurn.exe olusmadi.
  goto :hata
)

echo.
echo === 2/2 Setup olusturuluyor ===
set "ISCC="

rem 1) Bilinen klasorler ve kayit defteri (once surum 7, sonra 6)
call :tryver 7
call :tryver 6

rem 2) PATH
if not defined ISCC for %%X in (ISCC.exe) do if not "%%~$PATH:X"=="" set "ISCC=%%~$PATH:X"

rem 3) Son care: diskte ara
if not defined ISCC echo ISCC.exe aranıyor, biraz surebilir...
if not defined ISCC call :wherefind "%ProgramFiles%"
if not defined ISCC call :wherefind "%ProgramFiles(x86)%"
if not defined ISCC call :wherefind "%LocalAppData%\Programs"

if not defined ISCC goto :isccyok

echo Inno Setup: "%ISCC%"
"%ISCC%" "Setup\SmTurn.iss"
if errorlevel 1 goto :hata

echo.
echo TAMAM: Setup\Output klasorune bakin.
explorer "Setup\Output"
pause
exit /b 0

rem ---------------------------------------------------------------
:tryver
call :try "%ProgramFiles%\Inno Setup %1\ISCC.exe"
call :try "%ProgramFiles(x86)%\Inno Setup %1\ISCC.exe"
call :try "%LocalAppData%\Programs\Inno Setup %1\ISCC.exe"
call :regfind "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup %1_is1"
call :regfind "HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup %1_is1"
call :regfind "HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup %1_is1"
exit /b 0

:try
if defined ISCC exit /b 0
if exist "%~1" set "ISCC=%~1"
exit /b 0

:regfind
if defined ISCC exit /b 0
for /f "tokens=2,*" %%A in ('reg query "%~1" /v InstallLocation 2^>nul ^| find /i "InstallLocation"') do (
  call :try "%%~BISCC.exe"
  call :try "%%~B\ISCC.exe"
)
exit /b 0

:wherefind
if defined ISCC exit /b 0
if not exist "%~1" exit /b 0
for /f "delims=" %%F in ('where /r "%~1" ISCC.exe 2^>nul') do (
  if not defined ISCC set "ISCC=%%F"
)
exit /b 0

rem ---------------------------------------------------------------
:isccyok
echo.
echo Inno Setup (ISCC.exe) bulunamadi.
echo  1) https://jrsoftware.org/inno-setup/downloads adresinden Inno Setup 7 kurun.
echo  2) Ya da Setup\SmTurn.iss dosyasini Inno Setup ile acip Ctrl+F9 basin.
echo publish klasoru hazir; sadece 2. asama eksik.
pause
exit /b 1

:hata
echo.
echo HATA olustu, yukaridaki mesaji kontrol edin.
pause
exit /b 1
