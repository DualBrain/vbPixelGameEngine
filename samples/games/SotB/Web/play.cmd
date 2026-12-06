@echo off
rem Publishes the sample (trimmed and compressed, as it would be put on a web site), serves it and opens it in your
rem default browser. The server runs until you press Ctrl+C in this window. (The game is a web page, so it has to be
rem served over http: opening index.html from the disk does not work.)
dotnet publish -c Release -o "%~dp0bin\play" "%~dp0SotB.Web.vbproj" || exit /b 1
start /b cmd /c "timeout /t 2 /nobreak >nul & start http://127.0.0.1:5190/"
python "%~dp0..\..\..\misc\BackendBrowser\serve.py" "%~dp0bin\play\wwwroot" 5190
