Imports System.IO
Imports System.Reflection
Imports VbPixelGameEngine

' The start up for the web page: tell the engine to use the browser backend, sound engine and PNG decoder (the browser has no
' built-in ones), put the game's pictures where it expects them, then run the game's own Main, which knows nothing about browsers.
Friend Module WebHost

  Sub Main()
    Backend.Fallback = BrowserPlatform.Backend
    AudioBackend.Fallback = BrowserAudioOutput.Backend
    Sprite.ImageLoader = New ManagedPngLoader
    ExtractAssets()
    ' The page shows the loading of the game's pictures, so the game reports it
    ShadowOfTheBeast.LoadProgress = Sub(fraction, what) BrowserInterop.Progress(what, fraction)
    Program.Main()
  End Sub

  ' A web page has no folder of files next to the program, so the pictures travel inside it. The runtime's file system is in
  ' memory and writable: writing them out gives the game the "assets/name.png" files it opens.
  Private Sub ExtractAssets()
    Dim assembly = GetType(WebHost).Assembly
    For Each name In assembly.GetManifestResourceNames()
      If Not name.StartsWith("assets/", StringComparison.Ordinal) Then Continue For
      Directory.CreateDirectory(Path.GetDirectoryName(name))
      Using source = assembly.GetManifestResourceStream(name), target = File.Create(name)
        source.CopyTo(target)
      End Using
    Next
  End Sub

End Module
