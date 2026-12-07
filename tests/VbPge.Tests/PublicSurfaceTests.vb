Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Calls that olcPixelGameEngine's public API allows from outside the engine class. The test project is a different assembly, so this file only
' compiles while those members are public: a member made Friend or Protected by mistake breaks the build here.
Friend Module PublicSurfaceTests

  Public Sub Run()
    Dim textWidth = 0
    Dim sprite = RunHeadless(64, 32,
      Sub(g, n)
        g.Clear(Presets.Black)
        g.Draw(New Vi2d(1, 1))                         ' 1.24: Draw(pos) with the default color
        g.Draw(New Vi2d(2, 1), Presets.Red)
        textWidth = g.GetTextSize("ab").x              ' 2.x
        Dim prop = g.GetTextSizeProp("ab")
        g.DrawStringProp(New Vi2d(0, 8), "ab")
        g.DrawStringProp(New Vi2d(0, 16), "ab", Presets.Green, 1)
        g.DrawStringProp(0, 24, "ab", Presets.Green, 1)
        textWidth += prop.x + CInt(g.GetElapsedTime() * 0)
      End Sub)
    Check("Draw(pos), text sizes, proportional text and GetElapsedTime are public", textWidth > 0 AndAlso sprite IsNot Nothing)
    Check("Draw(pos) draws white and Draw(pos, color) draws that color", sprite.GetPixel(1, 1).R = 255 AndAlso sprite.GetPixel(2, 1).R = 255 AndAlso sprite.GetPixel(2, 1).G = 0)
  End Sub

End Module
