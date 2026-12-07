Imports VbPixelGameEngine

' Camera2D, Palette and Animate2D together: a little hero walks about a world four times the size of the screen. The ground is colored
' from a Palette, the hero is a four frame Animate2D sequence (drawn in code, so there is nothing to load), and a Camera2D keeps the
' hero in view in whichever mode you pick.
'
'   Arrows / WASD   walk
'   1 .. 5          camera: Simple, EdgeMove, LazyFollow, FixedScreens, SlideScreens
'   P               next palette (Spectrum, ColdHot, Greyscale)
'   B               world boundary on or off
'   Escape          quit

Friend Module Program

  Sub Main()
    Dim game As New CameraDemo
    If game.Construct(320, 200, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend NotInheritable Class CameraDemo
  Inherits PixelGameEngine

  Private Enum Pose
    Idle
    Walk
  End Enum

  Private Const WorldTiles As Integer = 60
  Private Const TileSize As Integer = 16

  Private m_camera As Camera2D
  Private ReadOnly m_palettes As Palette() = {New Palette(Palette.Stock.Spectrum), New Palette(Palette.Stock.ColdHot), New Palette(Palette.Stock.Greyscale)}
  Private ReadOnly m_hero As New Animate2D.Animation(Of Pose)
  Private m_state As New Animate2D.AnimationState
  Private ReadOnly m_sheet As New Renderable
  Private m_paletteIndex As Integer
  Private m_position As New Vf2d(480.0F, 320.0F)
  Private m_facing As Single = 1.0F

  Public Sub New()
    AppName = "Camera, palette and animation"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    BuildSheet()

    Dim walk As New Animate2D.FrameSequence(0.12F, Animate2D.Style.PingPong)
    For i = 0 To 3
      walk.AddFrame(New Animate2D.Frame(m_sheet, New Vi2d(i * 16, 0), New Vi2d(16, 16)))
    Next
    Dim idle As New Animate2D.FrameSequence(0.5F, Animate2D.Style.Repeat)
    idle.AddFrame(New Animate2D.Frame(m_sheet, New Vi2d(0, 0), New Vi2d(16, 16)))
    idle.AddFrame(New Animate2D.Frame(m_sheet, New Vi2d(48, 0), New Vi2d(16, 16)))
    m_hero.AddState(Pose.Idle, idle)
    m_hero.AddState(Pose.Walk, walk)
    m_hero.ChangeState(m_state, Pose.Idle)

    m_camera = New Camera2D(New Vf2d(ScreenWidth, ScreenHeight))
    m_camera.SetMode(Camera2D.Mode.LazyFollow)
    ' The screens of the two screen modes are as big as the view (the default, 16 by 15, is for a view of that size)
    m_camera.ScreenSize = New Vi2d(ScreenWidth, ScreenHeight)
    m_camera.SetWorldBoundary(New Vf2d(0.0F, 0.0F), New Vf2d(WorldTiles * TileSize, WorldTiles * TileSize))
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False

    If GetKey(Key.K1).Pressed Then m_camera.SetMode(Camera2D.Mode.Simple)
    If GetKey(Key.K2).Pressed Then m_camera.SetMode(Camera2D.Mode.EdgeMove)
    If GetKey(Key.K3).Pressed Then m_camera.SetMode(Camera2D.Mode.LazyFollow)
    If GetKey(Key.K4).Pressed Then m_camera.SetMode(Camera2D.Mode.FixedScreens)
    If GetKey(Key.K5).Pressed Then m_camera.SetMode(Camera2D.Mode.SlideScreens)
    If GetKey(Key.P).Pressed Then m_paletteIndex = (m_paletteIndex + 1) Mod m_palettes.Length
    If GetKey(Key.B).Pressed Then m_camera.EnableWorldBoundary(Not m_camera.IsWorldBoundaryEnabled())

    ' Walk
    Dim move As New Vf2d(0.0F, 0.0F)
    If GetKey(Key.LEFT).Held OrElse GetKey(Key.A).Held Then move.x -= 1.0F
    If GetKey(Key.RIGHT).Held OrElse GetKey(Key.D).Held Then move.x += 1.0F
    If GetKey(Key.UP).Held OrElse GetKey(Key.W).Held Then move.y -= 1.0F
    If GetKey(Key.DOWN).Held OrElse GetKey(Key.S).Held Then move.y += 1.0F
    Dim walking = move.x <> 0.0F OrElse move.y <> 0.0F
    If walking Then
      m_position += move.Norm() * 90.0F * elapsedTime
      If move.x <> 0.0F Then m_facing = Math.Sign(move.x)
    End If
    Dim worldSize = WorldTiles * TileSize
    m_position = m_position.Max(New Vf2d(8.0F, 8.0F)).Min(New Vf2d(worldSize - 8.0F, worldSize - 8.0F))

    m_hero.ChangeState(m_state, If(walking, Pose.Walk, Pose.Idle))
    m_hero.UpdateState(m_state, elapsedTime)

    m_camera.SetTarget(m_position)
    m_camera.Update(elapsedTime)

    Dim view = m_camera.GetViewPosition()

    ' The ground, only the tiles that can be seen: each one's color is a sample of the palette
    Clear(Presets.Black)
    Dim palette = m_palettes(m_paletteIndex)
    Dim firstX = Math.Max(CInt(Math.Floor(view.x / TileSize)), 0)
    Dim firstY = Math.Max(CInt(Math.Floor(view.y / TileSize)), 0)
    Dim lastX = Math.Min(CInt(Math.Floor((view.x + ScreenWidth) / TileSize)), WorldTiles - 1)
    Dim lastY = Math.Min(CInt(Math.Floor((view.y + ScreenHeight) / TileSize)), WorldTiles - 1)
    For ty = firstY To lastY
      For tx = firstX To lastX
        Dim height = 0.5 + 0.25 * Math.Sin(tx * 0.35) + 0.25 * Math.Cos(ty * 0.27 + tx * 0.1)
        Dim x = CInt(tx * TileSize - view.x)
        Dim y = CInt(ty * TileSize - view.y)
        FillRect(x, y, TileSize - 1, TileSize - 1, palette.Sample(height))
      Next
    Next

    ' The screens of the fixed modes, as lines
    If m_camera.GetMode() >= Camera2D.Mode.FixedScreens Then
      Dim screen = m_camera.ScreenSize
      For gx = 0 To worldSize Step screen.x
        Dim sx = CInt(gx - view.x)
        If sx >= 0 AndAlso sx < ScreenWidth Then DrawLine(sx, 0, sx, ScreenHeight - 1, Presets.White)
      Next
      For gy = 0 To worldSize Step screen.y
        Dim sy = CInt(gy - view.y)
        If sy >= 0 AndAlso sy < ScreenHeight Then DrawLine(0, sy, ScreenWidth - 1, sy, Presets.White)
      Next
    End If

    ' The hero, from the animation, drawn as a decal (turned the way it walks)
    Dim frame = m_hero.GetFrame(m_state)
    Dim heroPos = m_position - view
    Dim scale As New Vf2d(m_facing, 1.0F)
    Dim origin = New Vf2d(heroPos.x - 8.0F * m_facing, heroPos.y - 8.0F)
    DrawPartialDecal(origin, frame.SourceImage.Decal(), frame.SourcePosition, frame.SourceSize, scale)

    DrawString(4, 4, "Camera: " & m_camera.GetMode().ToString() & If(m_camera.IsWorldBoundaryEnabled(), "  (boundary)", ""), Presets.White)
    DrawString(4, 14, "1-5 mode  P palette  B boundary  Arrows walk", Presets.White)
    Return True
  End Function

  ' Four frames of a small figure, 16 by 16 each, in a row: a body, a head and two legs that swing
  Private Sub BuildSheet()
    m_sheet.Create(64, 16)
    SetDrawTarget(m_sheet.Sprite())
    Clear(Pixel.Blank)
    Dim swing = {0, 2, 4, 2}
    For i = 0 To 3
      Dim x = i * 16
      Dim s = swing(i)
      FillRect(x + 5, 6, 6, 5, Presets.DarkBlue)
      FillCircle(x + 8, 4, 3, Presets.Yellow)
      DrawLine(x + 6, 11, x + 6 - 2 + s, 15, Presets.White)
      DrawLine(x + 10, 11, x + 10 + 2 - s, 15, Presets.White)
    Next
    SetDrawTarget(Nothing)
    m_sheet.Decal().Update()
  End Sub

End Class
