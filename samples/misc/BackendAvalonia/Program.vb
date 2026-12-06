Imports VbPixelGameEngine

' The same engine, drawn and driven by Avalonia instead of the library's own Windows or Linux code.
' See AvaloniaPlatform.vb for everything that is Avalonia specific; this file only chooses the backend.
'   Move the mouse, press keys, turn the wheel, hold the left button to draw. F11 toggles full screen.

Friend Module Program

  Sub Main()
    Dim game As New AvaloniaDemo
    If game.Construct(320, 200, 3, 3) Then
      game.Backend = AvaloniaPlatform.Backend ' <- the only line that is about Avalonia
      game.Start()
    End If
  End Sub

End Module

Friend Class AvaloniaDemo
  Inherits PixelGameEngine

  Private m_angle As Single
  Private m_wheel As Integer
  Private m_canvas As Sprite

  Public Sub New()
    AppName = "Avalonia backend"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    m_canvas = New Sprite(ScreenWidth, ScreenHeight)
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    m_angle += elapsedTime
    m_wheel += GetMouseWheel() \ 120

    ' Paint with the left button, erase with the right
    If GetMouse(0).Held Then m_canvas.SetPixel(GetMouseX(), GetMouseY(), Presets.Yellow)
    If GetMouse(1).Held Then FillCircleOnCanvas(GetMouseX(), GetMouseY(), 6)

    Clear(Presets.VeryDarkBlue)
    SetPixelMode(Pixel.Mode.Mask)
    DrawSprite(0, 0, m_canvas)
    SetPixelMode(Pixel.Mode.Normal)

    ' A turning wheel in the middle
    Dim cx = ScreenWidth \ 2, cy = ScreenHeight \ 2
    For i = 0 To 5
      Dim a = m_angle + i * MathF.PI / 3
      DrawLine(cx, cy, cx + CInt(40 * MathF.Cos(a)), cy + CInt(40 * MathF.Sin(a)), Presets.Cyan)
    Next
    DrawCircle(cx, cy, 40, Presets.Cyan)

    ' The mouse
    DrawLine(GetMouseX() - 6, GetMouseY(), GetMouseX() + 6, GetMouseY(), Presets.White)
    DrawLine(GetMouseX(), GetMouseY() - 6, GetMouseX(), GetMouseY() + 6, Presets.White)

    DrawString(4, 4, $"Mouse {GetMouseX()},{GetMouseY()}  Wheel {m_wheel}", Presets.White)
    DrawString(4, 14, $"Left {If(GetMouse(0).Held, "down", "up")}  Right {If(GetMouse(1).Held, "down", "up")}  Caps {If(CapsLock(), "on", "off")}", Presets.White)

    Dim held As New List(Of String)
    For Each k In [Enum].GetValues(Of Key)()
      If k <> Key.NONE AndAlso k <> Key.ENUM_END AndAlso GetKey(k).Held Then held.Add(k.ToString())
    Next
    DrawString(4, ScreenHeight - 22, "Keys: " & String.Join(" ", held), Presets.Yellow)
    DrawString(4, ScreenHeight - 12, "Esc quits   F11 full screen", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

  Private Sub FillCircleOnCanvas(x As Integer, y As Integer, r As Integer)
    For dy = -r To r
      For dx = -r To r
        If dx * dx + dy * dy <= r * r Then m_canvas.SetPixel(x + dx, y + dy, Pixel.Blank)
      Next
    Next
  End Sub

End Class
