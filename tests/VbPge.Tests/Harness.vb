Imports VbPixelGameEngine

' A tiny test harness: Check records a result, and RunHeadless runs a game on the windowless backend and hands back what it showed.
Friend Module Harness

  Public Failures As Integer
  Public Passed As Integer
  Public Skipped As Integer

  Public Sub Check(name As String, ok As Boolean)
    If ok Then Passed += 1 Else Failures += 1
    Console.WriteLine("{0,-5}{1}", If(ok, "ok", "FAIL"), name)
  End Sub

  Public Sub Skip(name As String, reason As String)
    Skipped += 1
    Console.WriteLine("skip {0} ({1})", name, reason)
  End Sub

  Public Function Near(p As Pixel, r As Integer, g As Integer, b As Integer, a As Integer, Optional tolerance As Integer = 1) As Boolean
    Return Math.Abs(CInt(p.R) - r) <= tolerance AndAlso Math.Abs(CInt(p.G) - g) <= tolerance AndAlso Math.Abs(CInt(p.B) - b) <= tolerance AndAlso Math.Abs(CInt(p.A) - a) <= tolerance
  End Function

  Public Function Near(v As Vf2d, x As Single, y As Single) As Boolean
    Return Math.Abs(v.x - x) < 0.001F AndAlso Math.Abs(v.y - y) < 0.001F
  End Function

  Public Function Lit(p As Pixel) As Boolean
    Return p.R > 0 OrElse p.G > 0 OrElse p.B > 0
  End Function

  ''' <summary>A game whose frames are a function.</summary>
  Public Class ScriptGame
    Inherits PixelGameEngine

    Public Frame As Action(Of ScriptGame, Integer)
    Public Frames As Integer = 3
    Private m_count As Integer

    Protected Overrides Function OnUserCreate() As Boolean
      Return True
    End Function

    Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
      m_count += 1
      Frame?.Invoke(Me, m_count)
      Return m_count < Frames
    End Function
  End Class

  ''' <summary>Runs <paramref name="frame"/> for a few frames on the windowless backend and returns the last frame it showed (decals included, drawn by the engine's software path).</summary>
  Public Function RunHeadless(width As Integer, height As Integer, frame As Action(Of ScriptGame, Integer)) As Sprite
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frame = frame}
    game.Construct(width, height, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() renderer)
    game.Start()
    Return renderer.LastFrame
  End Function

  ''' <summary>Runs <paramref name="frame"/> in a window on the OpenGL 3.3 backend. Returns False when this system has none (or it would not start).</summary>
  Public Function RunGpu(width As Integer, height As Integer, scale As Integer, frames As Integer, frame As Action(Of ScriptGame, Integer)) As Boolean
    Dim gl = Backend.Find("gl33")
    If gl Is Nothing Then Return False
    Dim ran = False
    Dim game As New ScriptGame With {.Frames = frames}
    game.Frame = Sub(g, n)
                   ran = True
                   frame(g, n)
                 End Sub
    If Not game.Construct(width, height, scale, scale) Then Return False
    game.Backend = gl
    game.Start()
    Return ran
  End Function

End Module
