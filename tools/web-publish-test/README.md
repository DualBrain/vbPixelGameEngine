# Checking a published web sample

Not part of the library or the samples: a small kit for internal testing.

In everyday work, `dotnet run` in a web project (the ones on the `Microsoft.NET.Sdk.WebAssembly` SDK) serves the page and opens the browser. It serves the plain build, which is untrimmed, uncompressed and large. A site is published instead: trimmed, with pre-compressed copies. Problems can show up only there (trimming removing something, compression headers), and this kit checks it:

```
play.cmd samples\games\SotB\Web\SotB.Web.vbproj        (Windows)
./play.sh samples/games/SotB/Web/SotB.Web.vbproj       (Linux, macOS)
```

It publishes to `bin/play` here (ignored by git), then serves it with `serve.py` (Python 3; sends the `.br` and `.gz` files with the right headers and turns caching off, so a test always sees the latest build) on `http://127.0.0.1:5190/` (a second argument changes the port) and opens it. The published `wwwroot` folder is plain static files that any static web host can serve.
