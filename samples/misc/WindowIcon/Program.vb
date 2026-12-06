Imports System.IO
Imports VbPixelGameEngine

' Sets the window's icon: the title bar and task bar on Windows and Linux, the tab's icon in a web page. Every program has the
' engine's own icon (the three blocks) until it asks for another, and one call changes it:
'
'     SetWindowIcon(sprite)     any Sprite: loaded from an image file, or drawn in code as here. A square one of 64 x 64 or
'                               more is best; other sizes are scaled to fit, and the alpha is the icon's transparency.
'     SetWindowIcon(Nothing)    back to the engine's own icon
'
' It can be called before Start (the window opens with the icon) or at any time, as often as you like. It is up to the
' backend how, and whether, to show it (a backend of your own decides; see IWindowIcon and EngineIcon.RenderFor).
'
'   1   the engine's icon        2   a face drawn in code        3   a clock, drawn again every second
'   4   an image file (when one is named: WindowIcon icon.png)
'
' An executable's own icon in the file explorer is not the window's: that is set when the program is built (the
' ApplicationIcon property in the project file).

Friend Module Program

  Sub Main(args As String())
    Dim game As New WindowIconDemo(If(args.Length > 0, args(0), Nothing))
    If game.Construct(340, 150, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class WindowIconDemo
  Inherits PixelGameEngine

  Private ReadOnly m_file As String
  Private m_fromFile As Sprite
  Private m_face As Sprite
  Private m_clock As Sprite
  Private m_default As Sprite ' what the window shows when nothing is set: the engine's own icon, only here to be drawn
  Private m_mode As Integer = 1
  Private m_lastSecond As Integer = -1

  Public Sub New(imageFile As String)
    m_file = imageFile
    AppName = "Window icon"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    m_face = MakeFace()
    m_default = New Sprite(64, 64)
    Dim rgba = EngineIcon.Render(64)
    For y = 0 To 63
      For x = 0 To 63
        Dim o = (y * 64 + x) * 4
        m_default.SetPixel(x, y, New Pixel(rgba(o), rgba(o + 1), rgba(o + 2), rgba(o + 3)))
      Next
    Next
    m_clock = New Sprite(64, 64)
    If m_file IsNot Nothing AndAlso File.Exists(m_file) Then m_fromFile = New Sprite(m_file)
    Return True
  End Function

  ' A sprite is a picture in memory, and the engine draws into one the way it draws on the screen
  Private Function MakeFace() As Sprite
    Dim face As New Sprite(64, 64)
    SetDrawTarget(face)
    Clear(New Pixel(0, 0, 0, 0)) ' transparent: the icon is a round face, not a square
    FillCircle(32, 32, 30, Presets.Yellow)
    DrawCircle(32, 32, 30, Presets.Black)
    FillCircle(22, 24, 4, Presets.Black)
    FillCircle(42, 24, 4, Presets.Black)
    For x = 17 To 47
      Dim dy = CInt(Math.Round(Math.Sqrt(Math.Max(0.0, 15.0 * 15.0 - (x - 32.0) * (x - 32.0))) * 0.8))
      DrawLine(x, 36 + dy \ 2, x, 37 + dy \ 2, Presets.Black)
    Next
    SetDrawTarget(Nothing)
    Return face
  End Function

  Private Sub DrawClock(seconds As Integer)
    SetDrawTarget(m_clock)
    Clear(New Pixel(0, 0, 0, 0))
    FillCircle(32, 32, 30, Presets.White)
    DrawCircle(32, 32, 30, Presets.DarkBlue)
    DrawCircle(32, 32, 29, Presets.DarkBlue)
    For i = 0 To 3
      Dim a = i * Math.PI / 2
      FillCircle(CInt(32 + Math.Sin(a) * 24), CInt(32 - Math.Cos(a) * 24), 2, Presets.DarkBlue)
    Next
    Dim angle = seconds / 60.0 * 2 * Math.PI
    DrawLine(32, 32, CInt(32 + Math.Sin(angle) * 22), CInt(32 - Math.Cos(angle) * 22), Presets.Red)
    FillCircle(32, 32, 3, Presets.Red)
    SetDrawTarget(Nothing)
  End Sub

  Private Function Current() As Sprite
    Select Case m_mode
      Case 2 : Return m_face
      Case 3 : Return m_clock
      Case 4 : Return m_fromFile
      Case Else : Return Nothing
    End Select
  End Function

  Private Sub Choose(mode As Integer)
    m_mode = mode
    m_lastSecond = -1
    If mode <> 3 Then SetWindowIcon(Current())
  End Sub

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    If GetKey(Key.K1).Pressed Then Choose(1)
    If GetKey(Key.K2).Pressed Then Choose(2)
    If GetKey(Key.K3).Pressed Then Choose(3)
    If GetKey(Key.K4).Pressed AndAlso m_fromFile IsNot Nothing Then Choose(4)

    ' The clock is drawn and handed over once a second, not every frame
    Dim second = DateTime.Now.Second
    If m_mode = 3 AndAlso second <> m_lastSecond Then
      m_lastSecond = second
      DrawClock(second)
      SetWindowIcon(m_clock)
    End If

    Clear(Presets.VeryDarkBlue)
    DrawString(10, 8, "Window icon", Presets.White)

    ' The icon as the program set it, on a checker so that its transparency shows
    For y = 0 To 63 Step 8
      For x = 0 To 63 Step 8
        FillRect(270 + x, 20 + y, 8, 8, If((((x + y) \ 8) And 1) = 1, Presets.DarkGrey, Presets.Grey))
      Next
    Next
    Dim shown = Current()
    SetPixelMode(Pixel.Mode.Alpha)
    DrawSprite(270, 20, If(shown, m_default))
    SetPixelMode(Pixel.Mode.Normal)

    Dim names = {"the engine's icon", "a face, drawn in code", "a clock, redrawn each second", "an image file"}
    For i = 0 To 3
      Dim text = $"{i + 1}  {names(i)}"
      If i = 3 AndAlso m_fromFile Is Nothing Then text = "4  an image file (none given)"
      DrawString(10, 30 + i * 12, text, If(m_mode = i + 1, Presets.Yellow, If(i = 3 AndAlso m_fromFile Is Nothing, Presets.DarkGrey, Presets.White)))
    Next
    DrawString(10, 90, "SetWindowIcon(sprite)", Presets.Cyan)
    DrawString(10, 102, "SetWindowIcon(Nothing)", Presets.Cyan)
    DrawString(10, 124, "Look at the title bar, the task bar", Presets.Grey)
    DrawString(10, 134, "or the browser tab.", Presets.Grey)

    Return True

  End Function

End Class
