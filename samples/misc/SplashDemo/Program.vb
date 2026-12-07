Imports VbPixelGameEngine

' A splash screen: the logo holds, shakes and bursts apart for about five seconds before the program's own updates begin.
' Making the extension as a field of the program's engine class is all it takes; it hooks the frames itself.

Friend Module Program

  Sub Main()
    Dim game As New SplashDemo
    If game.Construct(500, 250, 2, 2) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class SplashDemo
  Inherits PixelGameEngine

  Private ReadOnly m_splash As New SplashScreen(SplashScreen.EngineWordmark(), Nothing)
  Private m_time As Single

  Protected Overrides Function OnUserCreate() As Boolean
    AppName = "Splash Demo"
    m_splash.Title = "Splash Demo"
    m_splash.ShowProgress = True
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    ' Not called until the splash is done
    m_time += elapsedTime
    Clear(New Pixel(20, 24, 40))
    DrawString(New Vi2d(150, 110), "The program starts here.", Presets.White)
    DrawString(New Vi2d(150, 126), $"{m_time:0.0} seconds since the splash ended", Presets.Grey)
    Return Not GetKey(Key.ESCAPE).Pressed
  End Function

End Class
