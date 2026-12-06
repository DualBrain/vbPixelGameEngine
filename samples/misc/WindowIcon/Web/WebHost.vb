Imports VbPixelGameEngine

' The start up for the web page: tell the engine to use the browser backend (the browser has no built-in one), then run the
' sample's own Main, which knows nothing about browsers. The sample needs no sound, so the browser's audio is not set up.
Friend Module WebHost

  Sub Main()
    Backend.Fallback = BrowserPlatform.Backend
    Program.Main(Array.Empty(Of String)())
  End Sub

End Module
