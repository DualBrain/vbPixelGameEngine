' Port of olcUTIL_Camera2D v1.01: a 2D world camera with several ways to follow a target.



''' <summary>
''' A 2D camera for a world bigger than the screen (a port of olcUTIL_Camera2D). It follows a target in one of several ways and works
''' out the top left corner of the part of the world that is visible, which is what you subtract from world positions to draw them.
''' </summary>
''' <example>
''' <code>
''' Dim camera As New Camera2D(New Vf2d(ScreenWidth, ScreenHeight))
''' camera.SetMode(Camera2D.Mode.LazyFollow)
''' camera.SetWorldBoundary(New Vf2d(0, 0), New Vf2d(1000, 800))
''' camera.EnableWorldBoundary(True)
''' ' every frame:
''' camera.SetTarget(player.Position)
''' camera.Update(elapsedTime)
''' Dim screenPos = worldPos - camera.GetViewPosition()
''' </code>
''' </example>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public Class Camera2D

  ''' <summary>How the camera moves to keep up with its target.</summary>
  Public Enum Mode As Byte
    ''' <summary>No motion of its own: it is simply where the target is.</summary>
    Simple
    ''' <summary>Moves when the target gets farther than the edge trigger distance from the middle of the view.</summary>
    EdgeMove
    ''' <summary>Drifts toward the target, at the lazy follow rate.</summary>
    LazyFollow
    ''' <summary>Jumps between whole screens (see <see cref="ScreenSize"/>) as the target moves from one to the next.</summary>
    FixedScreens
    ''' <summary>As <see cref="FixedScreens"/>, but slides quickly to the next screen instead of jumping.</summary>
    SlideScreens
    ''' <summary>No motion and no target: the camera stays where the program (or <see cref="HandlePanAndZoom(Vf2d, Boolean, Boolean, Integer, Single)"/>) puts it. For a map or an editor view.</summary>
    Free
  End Enum

  Private m_target As Vf2d
  Private m_targetSource As Func(Of Vf2d)
  Private m_position As Vf2d
  Private m_viewSize As Vf2d
  Private m_viewPos As Vf2d
  Private m_mode As Mode = Mode.Simple
  Private m_worldBoundary As Boolean
  Private m_worldBoundaryPos As New Vf2d(0.0F, 0.0F)
  Private m_worldBoundarySize As New Vf2d(256.0F, 240.0F)
  Private m_edgeTriggerDistance As New Vf2d(1.0F, 1.0F)
  Private m_lazyFollowRate As Single = 4.0F
  Private m_screenSize As New Vi2d(16, 15)
  Private m_viewScale As Single = 1.0F
  Private m_minScale As Single
  Private m_maxScale As Single
  Private m_panning As Boolean
  Private m_lastPan As Vf2d

  Public Sub New()
  End Sub

  ''' <summary>Makes a camera that sees an area of a size, with the top left corner of its view at a position (the origin if you leave it out).</summary>
  Public Sub New(viewSize As Vf2d)
    Me.New(viewSize, New Vf2d(0.0F, 0.0F))
  End Sub

  Public Sub New(viewSize As Vf2d, viewPos As Vf2d)
    m_viewSize = viewSize
    m_viewPos = viewPos
  End Sub

  ''' <summary>As above, with a view scale: how many screen pixels one world unit is (2 shows half as much of the world, twice as big). 1 if you leave it out.</summary>
  Public Sub New(viewSize As Vf2d, viewPos As Vf2d, viewScale As Single)
    Me.New(viewSize, viewPos)
    Me.ViewScale = viewScale
  End Sub

  ''' <summary>Screen pixels per world unit. Zooming changes it; it is kept inside <see cref="SetScaleLimits"/> if you set limits, and always above zero.</summary>
  Public Property ViewScale As Single
    Get
      Return m_viewScale
    End Get
    Set(value As Single)
      If Not (value > 0.0F) Then Throw New ArgumentOutOfRangeException(NameOf(value), "The view scale must be above zero.")
      If m_minScale > 0.0F Then value = Math.Max(value, m_minScale)
      If m_maxScale > 0.0F Then value = Math.Min(value, m_maxScale)
      m_viewScale = value
    End Set
  End Property

  ''' <summary>The smallest and largest view scale zooming can reach; 0 for no limit on that side.</summary>
  Public Sub SetScaleLimits(minScale As Single, maxScale As Single)
    m_minScale = minScale
    m_maxScale = maxScale
    ViewScale = m_viewScale
  End Sub

  ''' <summary>How the camera moves.</summary>
  Public Sub SetMode(value As Mode)
    m_mode = value
  End Sub

  Public Function GetMode() As Mode
    Return m_mode
  End Function

  ''' <summary>Where the camera looks at, the point it follows. Set it again each frame, or give <see cref="SetTarget(Func(Of Vf2d))"/> something to ask.</summary>
  Public Sub SetTarget(target As Vf2d)
    m_targetSource = Nothing
    m_target = target
  End Sub

  ''' <summary>Follows a position the program keeps up to date: the camera asks for it whenever it needs it, which is the same as calling <see cref="SetTarget(Vf2d)"/> every frame.</summary>
  Public Sub SetTarget(source As Func(Of Vf2d))
    m_targetSource = source
  End Sub

  ''' <summary>The point the camera is following.</summary>
  Public Function GetTarget() As Vf2d
    If m_targetSource IsNot Nothing Then Return m_targetSource()
    Return m_target
  End Function

  ''' <summary>The camera's own point in the world, which is the middle of its view.</summary>
  Public Function GetPosition() As Vf2d
    Return m_position
  End Function

  ''' <summary>The top left corner of the visible area, in world coordinates.</summary>
  Public Function GetViewPosition() As Vf2d
    Return m_viewPos
  End Function

  ''' <summary>The size of the visible area, in world units: the screen size divided by the view scale.</summary>
  Public Function GetViewSize() As Vf2d
    Return ScaledViewSize()
  End Function

  ''' <summary>The size of the view on the screen, in pixels, as given when the camera was made.</summary>
  Public Function GetScreenSize() As Vf2d
    Return m_viewSize
  End Function

  ''' <summary>The part of the world that is visible, as a rectangle in world units.</summary>
  Public Function GetVisibleArea() As Geometry2D.Rect
    Return New Geometry2D.Rect(m_viewPos, ScaledViewSize())
  End Function

  ''' <summary>The transform from world to screen: move the visible area's corner to the origin, then scale. Use <c>Forward</c> to turn a world position into a screen one and <c>Backward</c> for the other way.</summary>
  Public Function GetWorldTransform() As Gfx2D.Transform2D
    Dim t As New Gfx2D.Transform2D
    t.Translate(-m_viewPos.x, -m_viewPos.y)
    t.Scale(m_viewScale, m_viewScale)
    t.Invert()
    Return t
  End Function

  ''' <summary>The screen position (in pixels) of a world position.</summary>
  Public Function WorldToScreen(world As Vf2d) As Vf2d
    Return (world - m_viewPos) * m_viewScale
  End Function

  ''' <summary>The world position under a screen position (in pixels).</summary>
  Public Function ScreenToWorld(screen As Vf2d) As Vf2d
    Return m_viewPos + (screen / m_viewScale)
  End Function

  ''' <summary>Puts the camera's own point (the middle of the view) somewhere, and moves the view to match.</summary>
  Public Sub SetPosition(position As Vf2d)
    m_position = position
    UpdateView()
  End Sub

  ' The size of the visible area in world units
  Private Function ScaledViewSize() As Vf2d
    Return m_viewSize / m_viewScale
  End Function

  ' The top left of the view follows the camera's point, held inside the world boundary if there is one
  Private Sub UpdateView()
    Dim size = ScaledViewSize()
    m_viewPos = m_position - (size * 0.5F)
    If m_worldBoundary Then
      m_viewPos = m_viewPos.Max(m_worldBoundaryPos).Min(m_worldBoundaryPos + m_worldBoundarySize - size)
    End If
  End Sub

  ''' <summary>Mouse driven pan and zoom for a free camera: dragging with a mouse button (the middle one by default) moves the world with the cursor, and the wheel zooms about the cursor so the point under it stays put. Call it every frame, with the camera in <see cref="Mode.Free"/> (any other mode moves the camera back on the next <see cref="Update"/>).</summary>
  Public Sub HandlePanAndZoom(pge As PixelGameEngine, Optional mouseButton As Integer = 2, Optional zoomRate As Single = 0.1F)
    Dim b = pge.GetMouse(mouseButton)
    Dim mousePos = pge.GetMousePos()
    HandlePanAndZoom(New Vf2d(mousePos.x, mousePos.y), b.Pressed, b.Held, pge.GetMouseWheel(), zoomRate)
  End Sub

  ''' <summary>The same from the mouse state itself (see the overload above): where the cursor is on the screen, whether the pan button was just pressed and is held, and the wheel movement this frame (above zero zooms in).</summary>
  Public Sub HandlePanAndZoom(mousePos As Vf2d, buttonPressed As Boolean, buttonHeld As Boolean, wheel As Integer, Optional zoomRate As Single = 0.1F)
    If buttonPressed Then
      m_panning = True
      m_lastPan = mousePos
    End If
    If m_panning AndAlso buttonHeld Then
      m_position -= (mousePos - m_lastPan) / m_viewScale
      m_lastPan = mousePos
      UpdateView()
    ElseIf Not buttonHeld Then
      m_panning = False
    End If

    If wheel <> 0 Then
      Dim under = ScreenToWorld(mousePos)
      ViewScale = m_viewScale * If(wheel > 0, 1.0F + zoomRate, 1.0F - zoomRate)
      ' Slide the view so the same world point is under the cursor again
      m_position = under - (mousePos / m_viewScale) + (ScaledViewSize() * 0.5F)
      UpdateView()
    End If
  End Sub

  ''' <summary>The rectangle of the world that cannot be left, when <see cref="EnableWorldBoundary"/> is on.</summary>
  Public Sub SetWorldBoundary(pos As Vf2d, size As Vf2d)
    m_worldBoundaryPos = pos
    m_worldBoundarySize = size
  End Sub

  ''' <summary>True to keep the visible area inside the world boundary.</summary>
  Public Sub EnableWorldBoundary(enable As Boolean)
    m_worldBoundary = enable
  End Sub

  Public Function IsWorldBoundaryEnabled() As Boolean
    Return m_worldBoundary
  End Function

  Public Function GetWorldBoundaryPosition() As Vf2d
    Return m_worldBoundaryPos
  End Function

  Public Function GetWorldBoundarySize() As Vf2d
    Return m_worldBoundarySize
  End Function

  ''' <summary>How fast <see cref="Mode.LazyFollow"/> (and, doubled, <see cref="Mode.SlideScreens"/>) catches up with the target, in the fraction of the distance covered each second. 4 by default.</summary>
  Public Sub SetLazyFollowRate(rate As Single)
    m_lazyFollowRate = rate
  End Sub

  Public Function GetLazyFollowRate() As Single
    Return m_lazyFollowRate
  End Function

  ''' <summary>For <see cref="Mode.EdgeMove"/>: how far the target can get from the middle of the view, on each axis, before the camera moves. 1 by default.</summary>
  Public Sub SetEdgeTriggerDistance(edge As Vf2d)
    m_edgeTriggerDistance = edge
  End Sub

  Public Function GetEdgeTriggerDistance() As Vf2d
    Return m_edgeTriggerDistance
  End Function

  ''' <summary>For <see cref="Mode.FixedScreens"/> and <see cref="Mode.SlideScreens"/>: the size of one screen in world units, 16 by 15 by default. (The original fixes it at that.)</summary>
  Public Property ScreenSize As Vi2d
    Get
      Return m_screenSize
    End Get
    Set(value As Vi2d)
      m_screenSize = value
    End Set
  End Property

  ''' <summary>Moves the camera for the time that has passed, as its mode says, and keeps it inside the world boundary if there is one. True if the target is in view.</summary>
  Public Overridable Function Update(elapsedTime As Single) As Boolean
    Dim target = GetTarget()

    Select Case m_mode
      Case Mode.Simple
        m_position = target

      Case Mode.EdgeMove
        Dim overlap = target - m_position
        If overlap.x > m_edgeTriggerDistance.x Then m_position.x += overlap.x - m_edgeTriggerDistance.x
        If overlap.x < -m_edgeTriggerDistance.x Then m_position.x += overlap.x + m_edgeTriggerDistance.x
        If overlap.y > m_edgeTriggerDistance.y Then m_position.y += overlap.y - m_edgeTriggerDistance.y
        If overlap.y < -m_edgeTriggerDistance.y Then m_position.y += overlap.y + m_edgeTriggerDistance.y

      Case Mode.LazyFollow
        m_position += (target - m_position) * Math.Min(1.0F, m_lazyFollowRate * elapsedTime)

      Case Mode.FixedScreens
        m_position = ScreenCenter(target)

      Case Mode.SlideScreens
        m_position += (ScreenCenter(target) - m_position) * Math.Min(1.0F, m_lazyFollowRate * 2.0F * elapsedTime)

      Case Mode.Free
        ' Stays where it is
    End Select

    ' The target is the middle of the view
    UpdateView()

    Dim size = ScaledViewSize()
    Return target.x >= m_viewPos.x AndAlso target.x < m_viewPos.x + size.x AndAlso
           target.y >= m_viewPos.y AndAlso target.y < m_viewPos.y + size.y
  End Function

  ' The middle of the view that shows the screen the target is in (the screens are laid out from the world's origin)
  Private Function ScreenCenter(target As Vf2d) As Vf2d
    Dim screenX = CInt(Fix(target.x / m_screenSize.x))
    Dim screenY = CInt(Fix(target.y / m_screenSize.y))
    Return New Vf2d(screenX * m_screenSize.x, screenY * m_screenSize.y) + (ScaledViewSize() * 0.5F)
  End Function

End Class
