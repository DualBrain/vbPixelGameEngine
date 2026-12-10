Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Construct's cohesion and real window options, with a window resized by the (windowless) platform.
Friend Module WindowModeTests

  Private Structure Seen
    Public ScreenW, ScreenH As Integer
    Public PixelSize As Vi2d
    Public Canvas As Vi2d
  End Structure

  ' Starts a game, reports a window of the given size at frame 1, and notes what the game sees on each frame
  Private Function Run(screenW As Integer, screenH As Integer, pixel As Integer, cohesion As Boolean, realWindow As Boolean, windowW As Integer, windowH As Integer) As List(Of Seen)
    Dim seen As New List(Of Seen)
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = 4}
    game.Frame = Sub(g, n) seen.Add(New Seen With {.ScreenW = g.ScreenWidth, .ScreenH = g.ScreenHeight, .PixelSize = g.GetScreenPixelSize(), .Canvas = g.GetWindowSize()})
    game.Construct(screenW, screenH, pixel, pixel, False, False, cohesion, realWindow)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) If n = 1 Then host.UpdateWindowSize(windowW, windowH)), Function() renderer)
    game.Start()
    Return seen
  End Function

  Public Sub Run()
    Check("window modes: Area of the vectors", New Vi2d(3, 4).Area() = 12 AndAlso New Vf2d(1.5F, 4).Area() = 6.0F AndAlso New Vd2d(2, 2.5).Area() = 5.0)

    ' Stretching to fit, as it always did: a 100 by 50 screen in a 450 by 230 window is 450 by 225 across
    Dim plain = Run(100, 50, 2, False, False, 450, 230)
    Check("window modes: without options the picture fills the window as wide as it can", plain(1).PixelSize.x = 4 AndAlso plain(1).ScreenW = 100)

    ' Cohesion: 450 by 230 holds 4 whole pixels (400 by 200); 250 by 230 holds 2 (200 by 100); a window too small still gets 1
    Dim a = Run(100, 50, 2, True, False, 450, 230)
    Check("window modes: cohesion uses a whole number of pixels, 4 in a 450 by 230 window", a(1).PixelSize.x = 4 AndAlso a(1).PixelSize.y = 4 AndAlso a(1).ScreenW = 100)
    Dim b = Run(100, 50, 2, True, False, 250, 230)
    Check("window modes: cohesion takes the smaller of across and down, 2 in a 250 by 230 window", b(1).PixelSize.x = 2 AndAlso b(1).PixelSize.y = 2)
    Dim c = Run(100, 50, 2, True, False, 60, 40)
    Check("window modes: cohesion never goes below 1", c(1).PixelSize.x = 1 AndAlso c(1).PixelSize.y = 1)

    ' Real window: 100 by 50 at 2 by 2 pixels is a 200 by 100 screen. A window that is already that size leaves it alone;
    ' one made 300 by 150 is followed by the screen before the program draws its next frame (so the picture is never of another size)
    Dim same = Run(100, 50, 2, False, True, 200, 100)
    Check("window modes: a real window starts as big as the pixels asked for", same(0).ScreenW = 200 AndAlso same(0).ScreenH = 100 AndAlso same(3).ScreenW = 200)
    Dim r = Run(100, 50, 2, False, True, 300, 150)
    Check("window modes: a real window's screen follows the window, before the frame is drawn", r(0).ScreenW = 300 AndAlso r(0).ScreenH = 150 AndAlso r(3).ScreenW = 300)
    Check("window modes: a real window is one pixel to one", r(1).PixelSize.x = 1 AndAlso r(1).PixelSize.y = 1)
  End Sub

End Module
