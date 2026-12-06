#!/bin/sh
# Publishes a web sample (trimmed and compressed, as it would be put on a web site), serves it and opens it in your default
# browser. The server runs until you press Ctrl+C.
# usage: play.sh <path to the sample's .vbproj> [port]
# For everyday work "dotnet run" in the web project is enough; this is for checking what a published site really serves.
[ -n "$1" ] || { echo "usage: play.sh <project.vbproj> [port]"; exit 1; }
here=$(cd "$(dirname "$0")" && pwd)
port=${2:-5190}
dotnet publish -c Release -o "$here/bin/play" "$1" || exit 1
(sleep 2; xdg-open "http://127.0.0.1:$port/" || open "http://127.0.0.1:$port/") >/dev/null 2>&1 &
exec python3 "$here/serve.py" "$here/bin/play/wwwroot" "$port"
