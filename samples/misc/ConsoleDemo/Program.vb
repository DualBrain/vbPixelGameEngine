Imports VbPixelGameEngine

' The engine's console: press F1 to open it, type a command and press Enter, press F1 again to close it.
'
'   help                 lists the commands
'   color r g b          the ball's color (0 to 255 each)
'   speed n              how fast the ball moves, in pixels per second
'   clear                empties the console
'
' Up and Down walk through the commands that were understood. While the console is open the time given to OnUserUpdate is 0
' (ConsoleShow's second argument), so the ball waits. Console.WriteLine goes to the console too (ConsoleCaptureStdOut), and
' ConsoleOut.WriteLine is the way to write to it without changing standard output.

Friend Module Program

  Sub Main()
    Dim game As New ConsoleDemo
    If game.Construct(320, 200, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class ConsoleDemo
  Inherits PixelGameEngine

  Private m_x As Single = 160, m_y As Single = 100
  Private m_vx As Single = 1.0F, m_vy As Single = 0.7F
  Private m_speed As Single = 90.0F
  Private m_color As Pixel = Presets.Orange
  Private m_seconds As Single

  Protected Overrides Function OnUserCreate() As Boolean
    AppName = "Console Demo"
    ConsoleCaptureStdOut(True)
    Console.WriteLine("Console demo: type help")
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    If GetKey(Key.F1).Pressed Then ConsoleShow(Key.F1)
    If GetKey(Key.ESCAPE).Pressed AndAlso Not IsConsoleShowing() Then Return False

    ' Nothing moves while the console is open: elapsedTime is 0
    m_seconds += elapsedTime
    m_x += m_vx * m_speed * elapsedTime
    m_y += m_vy * m_speed * elapsedTime
    If m_x < 8 OrElse m_x > ScreenWidth() - 8 Then m_vx = -m_vx : m_x = Math.Clamp(m_x, 8.0F, ScreenWidth() - 8.0F)
    If m_y < 8 OrElse m_y > ScreenHeight() - 8 Then m_vy = -m_vy : m_y = Math.Clamp(m_y, 8.0F, ScreenHeight() - 8.0F)

    Clear(Presets.VeryDarkBlue)
    FillCircle(CInt(m_x), CInt(m_y), 8, m_color)
    DrawString(4, 4, $"F1: console   time {m_seconds:0.0}", Presets.White)
    Return True
  End Function

  Public Overrides Function OnConsoleCommand(command As String) As Boolean
    Dim words = command.Split(" "c, StringSplitOptions.RemoveEmptyEntries)
    If words.Length = 0 Then Return False

    Select Case words(0).ToLowerInvariant()
      Case "help"
        ConsoleOut.WriteLine("help, color r g b, speed n, clear")
      Case "clear"
        ConsoleClear()
      Case "speed"
        Dim n As Single
        If words.Length = 2 AndAlso Single.TryParse(words(1), n) Then
          m_speed = n
          ConsoleOut.WriteLine("speed is " & n)
        Else
          ConsoleOut.WriteLine("speed n")
          Return False
        End If
      Case "color"
        Dim r, g, b As Integer
        If words.Length = 4 AndAlso Integer.TryParse(words(1), r) AndAlso Integer.TryParse(words(2), g) AndAlso Integer.TryParse(words(3), b) Then
          m_color = New Pixel(CByte(Math.Clamp(r, 0, 255)), CByte(Math.Clamp(g, 0, 255)), CByte(Math.Clamp(b, 0, 255)))
          Console.WriteLine("color is {0} {1} {2}", m_color.R, m_color.G, m_color.B)
        Else
          ConsoleOut.WriteLine("color r g b")
          Return False
        End If
      Case Else
        ConsoleOut.WriteLine("unknown: " & words(0))
        Return False
    End Select
    Return True
  End Function

End Class
