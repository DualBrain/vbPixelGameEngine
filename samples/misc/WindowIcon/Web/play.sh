#!/bin/sh
# Publishes the web version (trimmed and compressed, as it would be put on a web site), serves it and opens it in your
# default browser. The server runs until you press Ctrl+C. (The sample is a web page, so it has to be served over http:
# opening index.html from the disk does not work.) The desktop version is the project one folder up.
here=$(cd "$(dirname "$0")" && pwd)
dotnet publish -c Release -o "$here/bin/play" "$here/WindowIcon.Web.vbproj" || exit 1
(sleep 2; xdg-open http://127.0.0.1:5190/ || open http://127.0.0.1:5190/) >/dev/null 2>&1 &
exec python3 "$here/../../BackendBrowser/serve.py" "$here/bin/play/wwwroot" 5190
