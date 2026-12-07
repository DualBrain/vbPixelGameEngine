Imports VbPixelGameEngine

' Pixel shaders with the Shade extension: a picture is drawn into another decal on the graphics card through an effect, and the
' result is drawn like any other decal. Shaders are GLSL, so this needs the OpenGL 3.3 backend, which the program asks for.
'
'   Space        next effect
'   Up, Down     the effect's setting (blur reach, threshold, scanline density)

Friend Module Program

  Sub Main()
    Dim game As New ShaderDemo
    Dim gl = Backend.Find("gl33")
    If gl Is Nothing Then
      Console.WriteLine("This demo needs the OpenGL 3.3 backend, which this system does not have.")
      Return
    End If
    game.Backend = gl ' the engine would otherwise start with Direct3D 11 on Windows
    If game.Construct(320, 180, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class ShaderDemo
  Inherits PixelGameEngine

  Private ReadOnly m_shade As New Shade
  Private m_source As Decal
  Private m_result As Decal
  Private m_effects As New List(Of (Name As String, Effect As Effect, Setting As String))
  Private m_current As Integer
  Private m_blur As Integer = 4
  Private m_threshold As Single = 0.5F
  Private m_frequency As Single = 400.0F
  Private m_time As Single

  Protected Overrides Function OnUserCreate() As Boolean
    AppName = "Shader Demo"

    ' A picture to work on, made in code: color ramps and some circles
    Dim s As New Sprite(128, 128)
    For y = 0 To 127
      For x = 0 To 127
        s.SetPixel(x, y, New Pixel(x * 2, y * 2, 255 - x * 2, 255))
      Next
    Next
    Dim colors() As Pixel = {New Pixel(255, 220, 40), New Pixel(30, 30, 40), New Pixel(240, 240, 240), New Pixel(220, 30, 60)}
    For i = 0 To 3
      Dim cx = 32 + (i Mod 2) * 64, cy = 32 + (i \ 2) * 64
      For y = -22 To 22
        For x = -22 To 22
          If x * x + y * y <= 22 * 22 Then s.SetPixel(cx + x, cy + y, colors(i))
        Next
      Next
    Next
    m_source = New Decal(s)
    m_result = New Decal(New Sprite(128, 128))

    ' The effects are made once. An effect that does not compile says why
    For Each e In {("Normal", Fx.Normal, ""), ("Greyscale", Fx.Greyscale, ""), ("Box blur", Fx.BoxBlur, "reach"),
                   ("Threshold", Fx.Threshold, "threshold"), ("Scanlines", Fx.Scanline, "lines"), ("Sobel edges", Fx.Sobel, "")}
      Dim effect = m_shade.MakeEffect(e.Item2)
      If effect.IsOK() Then
        m_effects.Add((e.Item1, effect, e.Item3))
      Else
        Console.WriteLine(e.Item1 & " failed: " & effect.GetStatus())
      End If
    Next
    Return m_effects.Count > 0
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    m_time += elapsedTime
    Dim n = m_effects.Count
    If GetKey(Key.SPACE).Pressed Then m_current = (m_current + 1) Mod n
    Dim step1 = If(GetKey(Key.UP).Pressed, 1, If(GetKey(Key.DOWN).Pressed, -1, 0))

    Dim item = m_effects(m_current)
    Select Case item.Name
      Case "Box blur"
        m_blur = Math.Clamp(m_blur + step1, 1, 12)
        item.Effect.SetUniform("box_width", m_blur)
      Case "Threshold"
        m_threshold = Math.Clamp(m_threshold + step1 * 0.05F, 0.0F, 1.0F)
        item.Effect.SetUniform("threshold", m_threshold)
      Case "Scanlines"
        m_frequency = Math.Clamp(m_frequency + step1 * 50.0F, 50.0F, 1000.0F)
        item.Effect.SetUniform("frequency", m_frequency)
        item.Effect.SetUniform("phase", m_time * 6.0F)
    End Select

    ' One pass: the picture goes in, the result lands in the other decal, all on the graphics card
    m_shade.SetSourceDecal(m_source)
    m_shade.SetTargetDecal(m_result)
    If m_shade.Start(item.Effect) = 0 Then
      m_shade.Clear()
      m_shade.DrawQuad(New Vf2d(-1, -1), New Vf2d(2, 2))
      m_shade.End()
    End If

    Clear(New Pixel(24, 24, 32))
    DrawDecal(New Vf2d(20, 30), m_source)
    DrawDecal(New Vf2d(172, 30), m_result)
    DrawStringDecal(New Vf2d(20, 12), "Original", Presets.Grey)
    DrawStringDecal(New Vf2d(172, 12), item.Name & If(item.Setting <> "", "  (" & item.Setting & ": " & Setting(item.Name) & ")", ""), Presets.White)
    DrawStringDecal(New Vf2d(20, 168), "Space: next effect   Up/Down: setting", Presets.Grey)
    Return True
  End Function

  Private Function Setting(name As String) As String
    Select Case name
      Case "Box blur" : Return m_blur.ToString()
      Case "Threshold" : Return m_threshold.ToString("0.00")
      Case Else : Return m_frequency.ToString("0")
    End Select
  End Function

End Class
