Imports VbPixelGameEngine

' Decals and layers. A decal is a picture drawn as a shape: it can be turned, scaled by any amount, warped, tinted and blended
' with what is behind it, and its position need not be a whole pixel. A layer is a screen sized picture of its own, drawn behind
' the canvas (layer 0), that can be scrolled and tinted without redrawing it.
'
'   Space   switches the blend mode of the glow:  Additive, Multiplicative, Normal
'   L       shows or hides the background layer
'   Mouse   the warped quad's lower right corner follows it

Friend Module Program

  Sub Main()
    Dim game As New DecalDemo
    If game.Construct(256, 160, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class DecalDemo
  Inherits PixelGameEngine

  Private m_badge As Decal
  Private m_time As Single
  Private m_mode As Integer
  Private m_background As Integer

  Protected Overrides Function OnUserCreate() As Boolean
    AppName = "Decal Demo"

    ' A picture to turn: a round badge, drawn in code, smoothed when it is scaled
    Dim s As New Sprite(32, 32)
    For y = 0 To 31
      For x = 0 To 31
        Dim d = Math.Sqrt((x - 15.5) ^ 2 + (y - 15.5) ^ 2)
        If d > 15.5 Then
          s.SetPixel(x, y, New Pixel(0, 0, 0, 0))
        ElseIf d > 12 Then
          s.SetPixel(x, y, Presets.White)
        Else
          s.SetPixel(x, y, New Pixel(CByte(x * 8), CByte(y * 8), 255, 255))
        End If
      Next
    Next
    m_badge = New Decal(s, filter:=True)

    ' A layer behind the canvas: a field of squares that sways by changing its offset only
    m_background = CreateLayer()
    EnableLayer(CByte(m_background), True)
    SetDrawTarget(CByte(m_background), True)
    For y = 0 To ScreenHeight() - 1
      For x = 0 To ScreenWidth() - 1
        Dim on1 = ((x \ 16) + (y \ 16)) Mod 2 = 0
        Draw(x, y, If(on1, New Pixel(20, 28, 60), New Pixel(30, 40, 90)))
      Next
    Next
    SetDrawTarget(Nothing)
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    m_time += elapsedTime
    If GetKey(Key.SPACE).Pressed Then m_mode = (m_mode + 1) Mod 3
    If GetKey(Key.L).Pressed Then EnableLayer(CByte(m_background), Not GetLayers()(m_background).Show)

    SetLayerOffset(CByte(m_background), 0.1F * CSng(Math.Sin(m_time * 0.7)), 0.05F * CSng(Math.Cos(m_time * 0.5)))

    Clear(New Pixel(0, 0, 0, 0)) ' the canvas is see-through: the layer behind shows

    ' Turned, scaled and tinted by turns
    Dim a = m_time
    DrawRotatedDecal(New Vf2d(64, 70), m_badge, a, New Vf2d(16, 16), New Vf2d(2, 2))
    DrawRotatedDecal(New Vf2d(150, 70), m_badge, -a * 1.5F, New Vf2d(16, 16), New Vf2d(1.0F + 0.5F * CSng(Math.Sin(m_time * 2)), 1.0F), Presets.Yellow)

    ' A picture warped onto four corners: the right side leans toward the mouse
    Dim corner As New Vf2d(Math.Clamp(GetMouseX, 200, 250), Math.Clamp(GetMouseY, 100, 150))
    DrawWarpedDecal(m_badge, {New Vf2d(190, 20), New Vf2d(190, 80), corner, New Vf2d(250, 30)})

    ' A glow: one rectangle with a color at each corner, blended with what is behind
    Select Case m_mode
      Case 0 : SetDecalMode(DecalMode.Additive)
      Case 1 : SetDecalMode(DecalMode.Multiplicative)
      Case Else : SetDecalMode(DecalMode.Normal)
    End Select
    GradientFillRectDecal(New Vf2d(20, 110), New Vf2d(120, 40), New Pixel(255, 60, 60, 200), New Pixel(60, 60, 255, 200), New Pixel(60, 255, 60, 200), New Pixel(255, 255, 60, 200))
    SetDecalMode(DecalMode.Normal)

    ' Text, at sizes the pixel font cannot do
    DrawStringDecal(New Vf2d(4, 4), "decals and layers", Presets.White, New Vf2d(1.5F, 1.5F))
    DrawStringDecal(New Vf2d(4, 20), "small", Presets.Grey, New Vf2d(0.5F, 0.5F))
    DrawRotatedStringDecal(New Vf2d(190, 125), "turned", a * 0.5F, New Vf2d(24, 4), Presets.Cyan)
    DrawLineDecal(New Vf2d(4, 156), New Vf2d(CSng(4 + 120 * (0.5 + 0.5 * Math.Sin(m_time))), 156), Presets.White)

    Return Not GetKey(Key.ESCAPE).Pressed
  End Function

End Class
