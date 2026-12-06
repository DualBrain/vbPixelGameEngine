@echo off
rem Publishes a web sample (trimmed and compressed, as it would be put on a web site), serves it and opens it in your default
rem browser. The server runs until you press Ctrl+C in this window.
rem usage: play.cmd <path to the sample's .vbproj> [port]
rem For everyday work "dotnet run" in the web project is enough; this is for checking what a published site really serves.
if "%~1"=="" (echo usage: play.cmd ^<project.vbproj^> [port] & exit /b 1)
set PORT=%~2
if "%PORT%"=="" set PORT=5190
set OUT=%~dp0bin\play
dotnet publish -c Release -o "%OUT%" "%~1" || exit /b 1
start /b cmd /c "timeout /t 2 /nobreak >nul & start http://127.0.0.1:%PORT%/"
python "%~dp0serve.py" "%OUT%\wwwroot" %PORT%
