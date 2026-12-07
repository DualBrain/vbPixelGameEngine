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

  ''' <summary>The size of the visible area.</summary>
  Public Function GetViewSize() As Vf2d
    Return m_viewSize
  End Function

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
    End Select

    ' The target is the middle of the view
    m_viewPos = m_position - (m_viewSize * 0.5F)

    If m_worldBoundary Then
      m_viewPos = m_viewPos.Max(m_worldBoundaryPos).Min(m_worldBoundaryPos + m_worldBoundarySize - m_viewSize)
    End If

    Return target.x >= m_viewPos.x AndAlso target.x < m_viewPos.x + m_viewSize.x AndAlso
           target.y >= m_viewPos.y AndAlso target.y < m_viewPos.y + m_viewSize.y
  End Function

  ' The middle of the view that shows the screen the target is in (the screens are laid out from the world's origin)
  Private Function ScreenCenter(target As Vf2d) As Vf2d
    Dim screenX = CInt(Fix(target.x / m_screenSize.x))
    Dim screenY = CInt(Fix(target.y / m_screenSize.y))
    Return New Vf2d(screenX * m_screenSize.x, screenY * m_screenSize.y) + (m_viewSize * 0.5F)
  End Function

End Class
