#!/bin/sh
# Publishes the sample (trimmed and compressed, as it would be put on a web site), serves it and opens it in your
# default browser. The server runs until you press Ctrl+C. (The game is a web page, so it has to be served over http:
# opening index.html from the disk does not work.)
here=$(cd "$(dirname "$0")" && pwd)
dotnet publish -c Release -o "$here/bin/play" "$here/SotB.Web.vbproj" || exit 1
(sleep 2; xdg-open http://127.0.0.1:5190/ || open http://127.0.0.1:5190/) >/dev/null 2>&1 &
exec python3 "$here/../../../misc/BackendBrowser/serve.py" "$here/bin/play/wwwroot" 5190
