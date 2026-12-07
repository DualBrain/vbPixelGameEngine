Imports VbPixelGameEngine

' The two window options of Construct: cohesion and a real window. Start it with an argument:
'
'   (none)      the picture is stretched to fit the window, whatever size, keeping its shape
'   cohesion    the picture grows by whole pixels only (2x, 3x, ...) and sits in the middle with a border
'   real        the screen is as big as the window: resize the window and there are more or fewer pixels to draw on
'
' Resize the window to see the difference. Escape quits.

Friend Module Program

  Sub Main(args As String())
    Dim mode = If(args.Length > 0, args(0).ToLowerInvariant(), "")
    Dim game As New WindowModeDemo(mode)
    If game.Construct(160, 90, 4, 4, False, False, mode = "cohesion", mode = "real") Then
      game.Start()
    End If
  End Sub

End Module

Friend NotInheritable Class WindowModeDemo
  Inherits PixelGameEngine

  Private ReadOnly m_mode As String

  Public Sub New(mode As String)
    m_mode = mode
    AppName = "Window modes: " & If(mode = "", "stretch", mode)
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False
    Clear(New Pixel(24, 28, 44))
    ' A border on the very edge of the screen, the corners, and a cross, so the whole of the screen can be seen
    DrawRect(0, 0, ScreenWidth - 1, ScreenHeight - 1, Presets.Yellow)
    DrawLine(0, 0, ScreenWidth - 1, ScreenHeight - 1, New Pixel(80, 90, 140))
    DrawLine(0, ScreenHeight - 1, ScreenWidth - 1, 0, New Pixel(80, 90, 140))
    FillCircle(GetMouseX, GetMouseY, 3, Presets.Red)
    DrawString(6, 6, "Screen " & ScreenWidth.ToString() & " x " & ScreenHeight.ToString(), Presets.White)
    DrawString(6, 16, "Pixel " & GetScreenPixelSize().x.ToString() & " x " & GetScreenPixelSize().y.ToString() & " window pixels", Presets.White)
    DrawString(6, 26, "Window " & GetWindowSize().x.ToString() & " x " & GetWindowSize().y.ToString(), Presets.Grey)
    Return True
  End Function

End Class
