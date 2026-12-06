Imports VbPixelGameEngine

' The start up for the web page: tell the engine to use the browser backend and sound output (the browser has no built-in
' ones), then run the sample's own Main, which knows nothing about browsers. Nothing is passed to it: a page has no folder of
' modules, so the list starts empty and fills with the files the person drops on the page or chooses (the engine hands them
' to the sample's OnUserFilesDropped, as it does for files dropped on a desktop window).
Friend Module WebHost

  Sub Main()
    Backend.Fallback = BrowserPlatform.Backend
    AudioBackend.Fallback = BrowserAudioOutput.Backend
    Program.Main(Array.Empty(Of String)())
  End Sub

End Module
