Imports VbPixelGameEngine
Imports VbPixelGameEngine.Hardware3D

' The Hardware3D helpers: a grid of cubes seen through an orbit camera or a first person camera, with the cube under the mouse found by
' sending a ray through the screen and lit up, and the point of the floor under the mouse marked. Each face of a cube takes its picture
' from one cross shaped texture (made here), so you can tell which face is which.
'
'   Left drag       turn around the middle      Right drag    slide the view      Wheel   zoom
'   Tab             orbit camera / first person  W A S D       walk (first person)
'   Q E, Left Right turn (first person)          C             culling: none, counterclockwise, clockwise      Escape   quit

Friend Module Program

  Sub Main()
    Dim game As New OrbitCameraDemo
    If game.Construct(480, 270, 2, 2) Then
      game.Start()
    End If
  End Sub

End Module

Friend NotInheritable Class OrbitCameraDemo
  Inherits PixelGameEngine

  Private ReadOnly m_orbit As New Camera3DOrbit
  Private ReadOnly m_fps As New Camera3DSimpleFPS
  Private m_useOrbit As Boolean = True
  Private m_cube As Mesh
  Private m_texture As Decal
  Private m_cull As CullMode = CullMode.CCW
  Private m_hover As Integer = -1
  Private m_floorPoint As Vf3d
  Private m_haveFloor As Boolean
  Private m_lastMouse As Vi2d

  Private Const Grid As Integer = 5
  Private Const Spacing As Single = 2.0F
  Private Const EyeHeight As Single = 1.5F

  Public Sub New()
    AppName = "Orbit camera"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    m_cube = CreateSanityCube()
    m_texture = New Decal(MakeTexture())
    Dim middle = (Grid - 1) * Spacing * 0.5F
    m_orbit.Target = New Vf3d(middle + 0.5F, 0.5F, middle + 0.5F)
    m_orbit.Position = New Vf3d(middle - 6.0F, 6.0F, -8.0F)
    m_orbit.Distance = 14.0F
    m_fps.Position = New Vf3d(middle, EyeHeight, -6.0F)
    For Each cam In {DirectCast(m_orbit, Camera3D), m_fps}
      cam.ScreenSize = New Vi2d(ScreenWidth, ScreenHeight)
      cam.SetClippingPlanes(0.1F, 200.0F)
    Next
    Return True
  End Function

  ' The cross: top over the south face, then west, south, east, north in a row, the bottom below the south face
  Private Shared Function MakeTexture() As Sprite
    Dim sprite As New Sprite(256, 192)
    Dim colors = {New Pixel(40, 40, 60), New Pixel(220, 80, 80), New Pixel(80, 200, 100), New Pixel(80, 120, 230), New Pixel(230, 200, 70), New Pixel(200, 90, 220), New Pixel(80, 210, 210)}
    For y = 0 To 191
      For x = 0 To 255
        Dim cx = x \ 64, cy = y \ 64
        Dim color = colors(0)
        Select Case cy * 4 + cx
          Case 4 : color = colors(1)    ' west
          Case 5 : color = colors(2)    ' south
          Case 6 : color = colors(3)    ' east
          Case 7 : color = colors(4)    ' north
          Case 1 : color = colors(5)    ' top
          Case 9 : color = colors(6)    ' bottom
        End Select
        Dim lx = x Mod 64, ly = y Mod 64
        If color.R <> 40 AndAlso (lx < 3 OrElse ly < 3 OrElse lx > 60 OrElse ly > 60 OrElse (lx \ 8 + ly \ 8) Mod 2 = 0 AndAlso lx > 24 AndAlso lx < 40 AndAlso ly > 24 AndAlso ly < 40) Then color = New Pixel(CByte(color.R \ 2), CByte(color.G \ 2), CByte(color.B \ 2))
        sprite.SetPixel(x, y, color)
      Next
    Next
    Return sprite
  End Function

  Private ReadOnly Property Camera As Camera3D
    Get
      Return If(m_useOrbit, DirectCast(m_orbit, Camera3D), m_fps)
    End Get
  End Property

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False
    If GetKey(Key.TAB).Pressed Then
      If m_useOrbit Then
        ' Stand on the ground where the orbit camera is above, facing the way it faces; the first person camera never tilts
        m_fps.Position = New Vf3d(m_orbit.Position.X, EyeHeight, m_orbit.Position.Z)
        Dim f = m_orbit.ViewForward
        m_fps.Heading = CSng(Math.Atan2(f.Z, f.X))
      Else
        ' Back to orbiting: from above and behind where you stood, looking at what was ahead
        m_orbit.Target = m_fps.Position + m_fps.ViewForward * 8.0F - New Vf3d(0, m_fps.Position.Y - 0.5F, 0)
        m_orbit.Position = m_fps.Position - m_fps.ViewForward * 4.0F + New Vf3d(0, 4.0F, 0)
        m_orbit.Distance = (m_orbit.Position - m_orbit.Target).Mag
      End If
      m_useOrbit = Not m_useOrbit
    End If
    If GetKey(Key.C).Pressed Then m_cull = If(m_cull = CullMode.None, CullMode.CCW, If(m_cull = CullMode.CCW, CullMode.CW, CullMode.None))

    Dim mouse = New Vi2d(GetMouseX, GetMouseY)
    Dim moved = New Vf2d(mouse.x - m_lastMouse.x, mouse.y - m_lastMouse.y)
    m_lastMouse = mouse
    If m_useOrbit Then
      If GetMouse(0).Held Then m_orbit.Spin(moved)
      If GetMouse(1).Held Then m_orbit.Pan(moved)
      If GetMouseWheel > 0 Then m_orbit.Zoom(0.9F)
      If GetMouseWheel < 0 Then m_orbit.Zoom(1.1F)
    Else
      Dim step_ = 6.0F * elapsedTime
      If GetKey(Key.W).Held Then m_fps.Forwards(step_)
      If GetKey(Key.S).Held Then m_fps.Backwards(step_)
      If GetKey(Key.A).Held Then m_fps.StrafeLeft(step_)
      If GetKey(Key.D).Held Then m_fps.StrafeRight(step_)
      If GetKey(Key.Q).Held OrElse GetKey(Key.LEFT).Held Then m_fps.TurnLeft(1.6F * elapsedTime)
      If GetKey(Key.E).Held OrElse GetKey(Key.RIGHT).Held Then m_fps.TurnRight(1.6F * elapsedTime)
    End If
    Camera.Update()

    ' What is under the mouse: a ray through it, tried against every cube, and against the floor
    Dim cam = Camera
    Dim dir = cam.ScreenRay(New Vf2d(mouse.x, mouse.y))
    m_hover = -1
    Dim nearest = Single.MaxValue
    For i = 0 To Grid * Grid - 1
      Dim hits = RayVsMesh(cam.Position - CubePos(i), dir, m_cube)
      If hits.Count > 0 AndAlso hits(0).T < nearest Then
        nearest = hits(0).T
        m_hover = i
      End If
    Next
    Dim floorHit = RayVsPlane(cam.Position, dir, New Vf3d(0, 0, 0), New Vf3d(0, 1, 0))
    m_haveFloor = floorHit.HasValue AndAlso (m_hover < 0 OrElse floorHit.Value.T < nearest)
    If floorHit.HasValue Then m_floorPoint = floorHit.Value.Point

    Clear(New Pixel(24, 28, 44))
    SetProjection3D(cam.Projection.ToArray())
    DepthTest3D = True
    CullMode3D = m_cull
    For i = 0 To Grid * Grid - 1
      Dim modelView = (cam.View * Mat4.Translation(CubePos(i))).ToArray()
      DrawMesh3D(modelView, m_texture, m_cube.Layout, m_cube.Pos, m_cube.UV, m_cube.Col, If(i = m_hover, New Pixel(255, 255, 140), Presets.White))
    Next

    ' The floor, and a marker where the mouse touches it
    CullMode3D = CullMode.None
    Dim viewOnly = cam.View.ToArray()
    Dim half = Grid * Spacing + 4.0F
    For i = -4 To Grid * 2 + 4 Step 2
      DrawLine3D(viewOnly, New Single() {i, 0, -4}, New Single() {i, 0, half}, New Pixel(60, 70, 100))
      DrawLine3D(viewOnly, New Single() {-4, 0, i}, New Single() {half, 0, i}, New Pixel(60, 70, 100))
    Next
    If m_haveFloor Then DrawBox3D(viewOnly, New Single() {m_floorPoint.X - 0.15F, 0, m_floorPoint.Z - 0.15F}, New Single() {0.3F, 0.3F, 0.3F}, Presets.Yellow)

    ' The canvas is 480 pixels wide, 60 letters: each line is kept short enough to show whole
    DrawString(4, 4, If(m_useOrbit, "Orbit: drag turns, right drag slides, wheel zooms", "First person: WASD walk, Q E turn"), Presets.White)
    DrawString(4, 14, "Tab: switch camera   C: culling " & CullName(m_cull), Presets.White)
    DrawString(4, 24, If(m_hover >= 0, "Cube " & m_hover.ToString() & " under the mouse", "No cube under the mouse") & If(m_haveFloor, "   floor " & m_floorPoint.X.ToString("0.0") & ", " & m_floorPoint.Z.ToString("0.0"), ""), Presets.Grey)
    Return True
  End Function

  Private Shared Function CubePos(i As Integer) As Vf3d
    Return New Vf3d((i Mod Grid) * Spacing, 0, (i \ Grid) * Spacing)
  End Function

  Private Shared Function CullName(mode As CullMode) As String
    Select Case mode
      Case CullMode.CW : Return "clockwise"
      Case CullMode.CCW : Return "counterclockwise"
      Case Else : Return "none"
    End Select
  End Function

End Class
