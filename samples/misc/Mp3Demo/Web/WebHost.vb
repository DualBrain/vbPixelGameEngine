Imports System.IO
Imports VbPixelGameEngine

' The start up for the web page: tell the engine to use the browser backend and sound output (the browser has no built-in
' ones), wait until the person has picked MP3 files in the page, put them where the sample looks for them (the current
' folder, which in a page is the runtime's in-memory file system), then run the sample's own Main, which knows nothing about
' browsers.
Friend Module WebHost

  Sub Main()
    Backend.Fallback = BrowserPlatform.Backend
    AudioBackend.Fallback = BrowserAudioOutput.Backend
    Run()
  End Sub

  ' Main has to return for the page to go on, so the waiting happens here
  Private Async Sub Run()
    Try
      Await BrowserInterop.WaitForFiles()
      For i = 0 To BrowserInterop.PickedCount() - 1
        File.WriteAllBytes(Path.GetFileName(BrowserInterop.PickedName(i)), BrowserInterop.PickedBytes(i))
      Next
      Program.Main(Array.Empty(Of String)())
    Catch ex As Exception
      Console.Error.WriteLine(ex.ToString())
    End Try
  End Sub

End Module
