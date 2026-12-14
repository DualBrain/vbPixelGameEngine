Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' The utilities ported from olc's utilities folder: Palette, Camera2D and Animate2D. None of them needs a running engine.
Friend Module UtilityTests

  Private Enum Pose
    Idle
    Walk
    Jump
  End Enum

  Public Sub Run()
    PaletteChecks()
    CameraChecks()
    AnimationChecks()
    Gfx3DChecks()
    CameraLongFrameChecks()
    VectorRoundAbsChecks()
  End Sub

  ' olcPixelGameEngine 3 adds Round and Abs to its vectors
  Private Sub VectorRoundAbsChecks()
    Dim f = New Vf2d(2.5F, -2.5F).Round()
    Check("vector: Round sends a half away from zero", f.x = 3.0F AndAlso f.y = -3.0F)
    Dim g = New Vf2d(1.4F, -1.6F).Round()
    Check("vector: Round goes to the nearest whole number", g.x = 1.0F AndAlso g.y = -2.0F)
    Dim a = New Vf2d(-3.5F, 4.0F).Abs()
    Check("vector: Abs makes each part positive", a.x = 3.5F AndAlso a.y = 4.0F)
    Dim d = New Vd2d(0.5, -0.5).Round()
    Dim da = New Vd2d(-2.25, 7.0).Abs()
    Check("vector: Round and Abs on doubles", d.x = 1.0 AndAlso d.y = -1.0 AndAlso da.x = 2.25 AndAlso da.y = 7.0)
    Dim i = New Vi2d(-4, 5)
    Check("vector: Round on whole numbers is the same vector and Abs makes them positive", i.Round().x = -4 AndAlso i.Round().y = 5 AndAlso i.Abs().x = 4 AndAlso i.Abs().y = 5)
  End Sub

  Private Sub PaletteChecks()
    Dim grey As New Palette(Palette.Stock.Greyscale)
    Check("palette: greyscale ends", Near(grey.Sample(0.0), 0, 0, 0, 255) AndAlso Near(grey.Sample(1.0), 255, 255, 255, 255))
    Check("palette: greyscale middle", Near(grey.Sample(0.5), 128, 128, 128, 255, 2))
    Check("palette: outside 0 to 1 is held", Near(grey.Sample(-3.0), 0, 0, 0, 255) AndAlso Near(grey.Sample(9.0), 255, 255, 255, 255))
    Check("palette: index table", Near(grey.Index(0), 0, 0, 0, 255) AndAlso Near(grey.Index(255), 255, 255, 255, 255) AndAlso Near(grey.Index(128), 128, 128, 128, 255, 2))

    Dim spectrum As New Palette(Palette.Stock.Spectrum)
    Check("palette: spectrum milestones", Near(spectrum.Sample(0.0), 255, 0, 0, 255) AndAlso Near(spectrum.Sample(3.0 / 6.0), 0, 255, 255, 255) AndAlso Near(spectrum.Sample(1.0), 255, 0, 0, 255))

    Dim empty As New Palette
    Check("palette: empty is black", Near(empty.Sample(0.4), 0, 0, 0, 255) AndAlso Near(empty.Index(77), 0, 0, 0, 255) AndAlso empty.Count = 0)

    Dim custom As New Palette
    custom.SetColour(0.0, New Pixel(0, 0, 0))
    custom.SetColour(1.0, New Pixel(200, 100, 0))
    custom.SetColour(0.5, New Pixel(0, 100, 0))
    Check("palette: colors are kept in order", custom.Count = 3 AndAlso Near(custom.Sample(0.5), 0, 100, 0, 255) AndAlso Near(custom.Sample(0.75), 100, 100, 0, 255, 2))
    custom.SetColour(0.5, New Pixel(0, 0, 100))
    Check("palette: a color at an existing position is replaced", custom.Count = 3 AndAlso Near(custom.Sample(0.5), 0, 0, 100, 255))
    custom.Clear()
    Check("palette: clear", custom.Count = 0 AndAlso Near(custom.Sample(0.5), 0, 0, 0, 255) AndAlso Near(custom.Index(200), 0, 0, 0, 255))

    ' The original runs off the end of its list for a palette that stops short of 1
    Dim stopsShort As New Palette
    stopsShort.SetColour(0.0, New Pixel(0, 0, 0))
    stopsShort.SetColour(0.5, New Pixel(100, 0, 0))
    Check("palette: sampling past the last color holds it", Near(stopsShort.Sample(0.9), 100, 0, 0, 255) AndAlso Near(stopsShort.Index(250), 100, 0, 0, 255))
  End Sub

  Private Sub CameraChecks()
    Dim cam As New Camera2D(New Vf2d(100, 80))

    cam.SetTarget(New Vf2d(300, 200))
    Dim visible = cam.Update(0.1F)
    Check("camera: simple mode centers on the target", Near(cam.GetPosition(), 300, 200) AndAlso Near(cam.GetViewPosition(), 250, 160) AndAlso visible)

    cam.SetTarget(New Vf2d(10, 10))
    cam.SetMode(Camera2D.Mode.EdgeMove)
    cam.SetEdgeTriggerDistance(New Vf2d(20, 10))
    cam.Update(0.1F)
    ' The camera was at (300, 200): far away, so it moves until the target is at the trigger distance
    Check("camera: edge move stops at the trigger distance", Near(cam.GetPosition(), 30, 20))
    cam.SetTarget(New Vf2d(40, 25))
    cam.Update(0.1F)
    Check("camera: edge move holds while the target is inside the trigger distance", Near(cam.GetPosition(), 30, 20))
    cam.SetTarget(New Vf2d(60, 25))
    cam.Update(0.1F)
    Check("camera: edge move follows past it", Near(cam.GetPosition(), 40, 20))

    Dim lazy As New Camera2D(New Vf2d(100, 80))
    lazy.SetMode(Camera2D.Mode.LazyFollow)
    lazy.SetLazyFollowRate(2.0F)
    lazy.SetTarget(New Vf2d(100, 0))
    lazy.Update(0.25F)
    Check("camera: lazy follow covers a fraction of the distance", Near(lazy.GetPosition(), 50, 0))
    lazy.Update(0.25F)
    Check("camera: lazy follow carries on", Near(lazy.GetPosition(), 75, 0))

    Dim bounded As New Camera2D(New Vf2d(100, 80))
    bounded.SetWorldBoundary(New Vf2d(0, 0), New Vf2d(400, 300))
    bounded.EnableWorldBoundary(True)
    bounded.SetTarget(New Vf2d(5, 5))
    Dim inView = bounded.Update(0.1F)
    Check("camera: world boundary holds the view in the corner", Near(bounded.GetViewPosition(), 0, 0) AndAlso inView AndAlso bounded.IsWorldBoundaryEnabled())
    bounded.SetTarget(New Vf2d(399, 299))
    bounded.Update(0.1F)
    Check("camera: world boundary holds the view at the far corner", Near(bounded.GetViewPosition(), 300, 220))
    bounded.EnableWorldBoundary(False)
    bounded.SetTarget(New Vf2d(-500, -500))
    bounded.Update(0.1F)
    Check("camera: without the boundary it goes anywhere", Near(bounded.GetViewPosition(), -550, -540))

    Dim outOfView As New Camera2D(New Vf2d(100, 80))
    outOfView.SetWorldBoundary(New Vf2d(0, 0), New Vf2d(1000, 1000))
    outOfView.EnableWorldBoundary(True)
    outOfView.SetTarget(New Vf2d(0, 0))
    outOfView.Update(0.1F)
    outOfView.SetMode(Camera2D.Mode.LazyFollow)
    outOfView.SetTarget(New Vf2d(900, 900))
    Check("camera: update says whether the target is in view", Not outOfView.Update(0.01F))

    Dim screens As New Camera2D(New Vf2d(16, 15))
    screens.SetMode(Camera2D.Mode.FixedScreens)
    screens.SetTarget(New Vf2d(20, 5))
    screens.Update(0.1F)
    Check("camera: fixed screens show the screen the target is on", Near(screens.GetViewPosition(), 16, 0))
    screens.SetTarget(New Vf2d(20, 16))
    screens.Update(0.1F)
    Check("camera: fixed screens move down a screen", Near(screens.GetViewPosition(), 16, 15))
    screens.ScreenSize = New Vi2d(32, 30)
    screens.SetTarget(New Vf2d(20, 16))
    screens.Update(0.1F)
    Check("camera: a screen size of your own", Near(screens.GetViewPosition(), 0, 0))

    ' A view bigger than the default screen: the screens must be as big as the view, or the view jumps by the screen size, not by a screen
    Dim wide As New Camera2D(New Vf2d(320, 200))
    wide.SetMode(Camera2D.Mode.FixedScreens)
    wide.ScreenSize = New Vi2d(320, 200)
    wide.SetTarget(New Vf2d(480, 320))
    Dim wideVisible = wide.Update(0.1F)
    Dim first = wide.GetViewPosition()
    wide.SetTarget(New Vf2d(470, 310))
    wide.Update(0.1F)
    Check("camera: fixed screens with a view of the screen's size", Near(first, 320, 200) AndAlso Near(wide.GetViewPosition(), 320, 200) AndAlso wideVisible)
    wide.SetTarget(New Vf2d(630, 399))
    wide.Update(0.1F)
    Check("camera: fixed screens stay put across a whole screen", Near(wide.GetViewPosition(), 320, 200))
    wide.SetTarget(New Vf2d(640, 400))
    wide.Update(0.1F)
    Check("camera: fixed screens jump when the target leaves it", Near(wide.GetViewPosition(), 640, 400))

    Dim sliding As New Camera2D(New Vf2d(16, 15))
    sliding.SetMode(Camera2D.Mode.SlideScreens)
    sliding.SetTarget(New Vf2d(20, 5))
    sliding.Update(0.05F)
    Dim part = sliding.GetViewPosition().x
    For i = 1 To 200
      sliding.Update(0.05F)
    Next
    Check("camera: slide screens move partway, then arrive", part > 0 AndAlso part < 16 AndAlso Near(sliding.GetViewPosition(), 16, 0))

    ' A target the program keeps up to date, asked for each time
    Dim live As New Vf2d(10, 10)
    Dim follower As New Camera2D(New Vf2d(100, 80))
    follower.SetTarget(Function() live)
    follower.Update(0.1F)
    live = New Vf2d(40, 70)
    follower.Update(0.1F)
    Check("camera: a target that is a function is followed", Near(follower.GetTarget(), 40, 70) AndAlso Near(follower.GetPosition(), 40, 70))

    CameraScaleChecks()
  End Sub

  Private Sub CameraScaleChecks()
    ' A view scale of 2: a 200 by 100 screen shows 100 by 50 world units
    Dim zoomed As New Camera2D(New Vf2d(200, 100), New Vf2d(0, 0), 2.0F)
    zoomed.SetTarget(New Vf2d(300, 200))
    zoomed.Update(0.1F)
    Dim area = zoomed.GetVisibleArea()
    Check("camera: a view scale shrinks the visible area", Near(zoomed.GetViewSize(), 100, 50) AndAlso Near(zoomed.GetScreenSize(), 200, 100) AndAlso Near(area.Pos, 250, 175) AndAlso Near(area.Size, 100, 50))
    Check("camera: world to screen and back", Near(zoomed.WorldToScreen(New Vf2d(260, 180)), 20, 10) AndAlso Near(zoomed.ScreenToWorld(New Vf2d(20, 10)), 260, 180))

    Dim transform = zoomed.GetWorldTransform()
    Dim tx, ty As Single
    transform.Forward(260, 180, tx, ty)
    Dim bx, by As Single
    transform.Backward(tx, ty, bx, by)
    Check("camera: the world transform agrees with the camera", Math.Abs(tx - 20) < 0.001F AndAlso Math.Abs(ty - 10) < 0.001F AndAlso Math.Abs(bx - 260) < 0.001F AndAlso Math.Abs(by - 180) < 0.001F)

    ' The old one-view-size constructor still means a scale of 1
    Check("camera: the default view scale is 1", New Camera2D(New Vf2d(10, 10)).ViewScale = 1.0F)

    ' The boundary and the screen modes use the scaled view size
    Dim bounded As New Camera2D(New Vf2d(200, 100), New Vf2d(0, 0), 2.0F)
    bounded.SetWorldBoundary(New Vf2d(0, 0), New Vf2d(400, 300))
    bounded.EnableWorldBoundary(True)
    bounded.SetTarget(New Vf2d(399, 299))
    bounded.Update(0.1F)
    Check("camera: the world boundary uses the scaled view size", Near(bounded.GetViewPosition(), 300, 250))

    Dim screens As New Camera2D(New Vf2d(200, 100), New Vf2d(0, 0), 2.0F)
    screens.SetMode(Camera2D.Mode.FixedScreens)
    screens.ScreenSize = New Vi2d(100, 50)
    screens.SetTarget(New Vf2d(130, 60))
    Dim shown = screens.Update(0.1F)
    Check("camera: fixed screens use the scaled view size", Near(screens.GetViewPosition(), 100, 50) AndAlso shown)

    Dim sliding As New Camera2D(New Vf2d(200, 100), New Vf2d(0, 0), 2.0F)
    sliding.SetMode(Camera2D.Mode.SlideScreens)
    sliding.ScreenSize = New Vi2d(100, 50)
    sliding.SetTarget(New Vf2d(130, 60))
    For i = 1 To 200
      sliding.Update(0.05F)
    Next
    Check("camera: slide screens use the scaled view size", Near(sliding.GetViewPosition(), 100, 50))

    ' Free mode and panning: dragging moves the world with the cursor
    Dim free As New Camera2D(New Vf2d(200, 100), New Vf2d(0, 0), 2.0F)
    free.SetMode(Camera2D.Mode.Free)
    free.SetPosition(New Vf2d(300, 200))
    free.Update(0.1F)
    Check("camera: free mode stays where it is put", Near(free.GetPosition(), 300, 200) AndAlso Near(free.GetViewPosition(), 250, 175))
    free.HandlePanAndZoom(New Vf2d(100, 50), True, True, 0)
    free.HandlePanAndZoom(New Vf2d(120, 60), False, True, 0)
    ' 20 and 10 pixels at a scale of 2 are 10 and 5 world units, and the world follows the cursor
    Check("camera: dragging pans the world with the cursor", Near(free.GetViewPosition(), 240, 170))
    free.HandlePanAndZoom(New Vf2d(300, 300), False, False, 0)
    free.HandlePanAndZoom(New Vf2d(0, 0), False, True, 0)
    Check("camera: moving the mouse without the button does not pan", Near(free.GetViewPosition(), 240, 170))

    ' Zooming keeps the world point under the cursor where it is on the screen
    Dim z As New Camera2D(New Vf2d(200, 100))
    z.SetMode(Camera2D.Mode.Free)
    z.SetPosition(New Vf2d(100, 50))
    Dim cursor As New Vf2d(150, 25)
    Dim before = z.ScreenToWorld(cursor)
    z.HandlePanAndZoom(cursor, False, False, 1, 0.5F)
    Dim after = z.ScreenToWorld(cursor)
    Check("camera: wheel up zooms in about the cursor", Math.Abs(z.ViewScale - 1.5F) < 0.0001F AndAlso Near(before, after.x, after.y))
    z.HandlePanAndZoom(cursor, False, False, -1, 0.5F)
    Check("camera: wheel down zooms out about the cursor", Math.Abs(z.ViewScale - 0.75F) < 0.0001F AndAlso Near(before, z.ScreenToWorld(cursor).x, z.ScreenToWorld(cursor).y))

    z.SetScaleLimits(0.5F, 2.0F)
    z.ViewScale = 10.0F
    Dim high = z.ViewScale
    z.ViewScale = 0.01F
    Check("camera: scale limits hold", high = 2.0F AndAlso z.ViewScale = 0.5F)
    Dim rejected = False
    Try
      z.ViewScale = 0.0F
    Catch ex As ArgumentOutOfRangeException
      rejected = True
    End Try
    Check("camera: a view scale of zero is refused", rejected)
  End Sub

  Private Function MakeSequence(style As Animate2D.Style, frames As Integer) As Animate2D.FrameSequence
    Dim sequence As New Animate2D.FrameSequence(0.5F, style)
    For i = 0 To frames - 1
      sequence.AddFrame(New Animate2D.Frame(Nothing, New Vi2d(i * 10, 0), New Vi2d(10, 10)))
    Next
    Return sequence
  End Function

  ' The x of the frame shown at each of the times, in tens (frame 3 is 3)
  Private Function Shown(sequence As Animate2D.FrameSequence, ParamArray times As Single()) As String
    Dim shownFrames As New List(Of String)
    For Each t In times
      shownFrames.Add((sequence.GetFrame(t).SourcePosition.x \ 10).ToString())
    Next
    Return String.Join(" ", shownFrames)
  End Function

  Private Sub AnimationChecks()
    Dim image As New Renderable()
    image.Create(32, 24)
    Dim whole As New Animate2D.Frame(image)
    Check("animate: a frame of the whole picture", whole.SourceSize.x = 32 AndAlso whole.SourceSize.y = 24 AndAlso whole.SourcePosition.x = 0 AndAlso ReferenceEquals(whole.SourceImage, image))
    Dim part As New Animate2D.Frame(image, New Vi2d(8, 4), New Vi2d(16, 12))
    Check("animate: a frame of a rectangle", part.SourcePosition.x = 8 AndAlso part.SourceSize.x = 16 AndAlso part.SourceSize.y = 12)
    Dim sourceless As New Animate2D.Frame(Nothing, New Vi2d(1, 2), New Vi2d(0, 0))
    Check("animate: a frame without a picture", sourceless.SourceImage Is Nothing AndAlso sourceless.SourceSize.x = 0 AndAlso sourceless.SourcePosition.y = 2)

    ' Each frame lasts half a second, four frames
    Check("animate: repeat", Shown(MakeSequence(Animate2D.Style.Repeat, 4), 0.0F, 0.6F, 1.1F, 1.6F, 2.1F, 2.6F) = "0 1 2 3 0 1")
    Check("animate: one shot stays on the last frame", Shown(MakeSequence(Animate2D.Style.OneShot, 4), 0.0F, 1.6F, 2.1F, 50.0F) = "0 3 3 3")
    Check("animate: ping pong goes forward then back (the last frame shows twice, as in the original)", Shown(MakeSequence(Animate2D.Style.PingPong, 4), 0.0F, 0.6F, 1.1F, 1.6F, 2.1F, 2.6F, 3.1F, 3.6F) = "0 1 2 3 3 2 1 0")
    Check("animate: reverse", Shown(MakeSequence(Animate2D.Style.Reverse, 4), 0.0F, 0.6F, 1.1F, 1.6F, 2.1F) = "3 2 1 0 3")
    Check("animate: a time before the start is the first frame", Shown(MakeSequence(Animate2D.Style.Repeat, 4), -1.0F) = "0")
    Check("animate: a one frame ping pong", Shown(MakeSequence(Animate2D.Style.PingPong, 1), 0.0F, 0.6F, 5.0F) = "0 0 0")

    Dim threwEmpty = False
    Try
      MakeSequence(Animate2D.Style.Repeat, 0).GetFrame(0.0F)
    Catch ex As InvalidOperationException
      threwEmpty = True
    End Try
    Check("animate: an empty sequence says so", threwEmpty)

    Dim sequence = MakeSequence(Animate2D.Style.OneShot, 4)
    Check("animate: complete near the end of the sequence", sequence.Complete(2.0F) AndAlso Not sequence.Complete(1.0F) AndAlso Not sequence.Complete(3.0F))

    Dim hero As New Animate2D.Animation(Of Pose)
    hero.AddState(Pose.Idle, MakeSequence(Animate2D.Style.Repeat, 2))
    hero.AddState(Pose.Walk, MakeSequence(Animate2D.Style.Repeat, 4))
    hero.AddState(Pose.Jump, MakeSequence(Animate2D.Style.OneShot, 3))

    Dim state As New Animate2D.AnimationState
    Check("animate: a new token is in the first state", hero.GetFrame(state).SourcePosition.x = 0)
    Check("animate: changing state says it changed", hero.ChangeState(state, Pose.Walk))
    Check("animate: changing to the same state does not", Not hero.ChangeState(state, Pose.Walk))
    hero.UpdateState(state, 0.6F)
    Check("animate: updating moves the token on", hero.GetFrame(state).SourcePosition.x = 10)
    hero.UpdateState(state, 0.6F)
    Check("animate: updating again", hero.GetFrame(state).SourcePosition.x = 20)
    hero.ChangeState(state, Pose.Idle)
    Check("animate: a new state starts from its first frame", hero.GetFrame(state).SourcePosition.x = 0)

    hero.ChangeState(state, Pose.Jump)
    hero.UpdateState(state, 1.0F)
    Check("animate: the token is not complete part way through", Not state.Complete)
    hero.UpdateState(state, 0.5F)
    Check("animate: the token is complete at the end of a one shot", state.Complete AndAlso hero.GetFrame(state).SourcePosition.x = 20)
    hero.ChangeState(state, Pose.Walk)
    Check("animate: changing state clears complete", Not state.Complete)

    Dim threwState = False
    Try
      Dim unknown As New Animate2D.Animation(Of Pose)
      Dim token As New Animate2D.AnimationState
      unknown.ChangeState(token, Pose.Walk)
    Catch ex As KeyNotFoundException
      threwState = True
    End Try
    Check("animate: a state that was never added is an error", threwState)

    ' Two things animated from the same animation do not affect each other
    Dim a As New Animate2D.AnimationState
    Dim b As New Animate2D.AnimationState
    hero.ChangeState(a, Pose.Walk)
    hero.ChangeState(b, Pose.Walk)
    hero.UpdateState(a, 1.1F)
    hero.UpdateState(b, 0.1F)
    Check("animate: tokens are independent", hero.GetFrame(a).SourcePosition.x = 20 AndAlso hero.GetFrame(b).SourcePosition.x = 0)
  End Sub

  ' A triangle wholly on the inside of the plane must come back in the caller's triangle (it once came back empty, so nothing was drawn)
  Private Sub Gfx3DChecks()
    Dim tri As New Gfx3D.Triangle({0.0F, 0.0F, 5.0F, 1.0F, 1.0F, 0.0F, 5.0F, 1.0F, 0.0F, 1.0F, 5.0F, 1.0F, 0.0F, 0.0F, 1.0F, 1.0F, 0.0F, 1.0F, 0.0F, 1.0F, 1.0F})
    Dim a As New Gfx3D.Triangle, b As New Gfx3D.Triangle
    Dim n = Gfx3D.Math.Triangle_ClipAgainstPlane(New Gfx3D.Vec3d(0.0F, 0.0F, 0.1F), New Gfx3D.Vec3d(0.0F, 0.0F, 1.0F), tri, a, b)
    Check("gfx3d: a triangle inside the plane is returned whole", n = 1 AndAlso a.P(1).X = 1.0F AndAlso a.P(2).Y = 1.0F AndAlso a.P(0).Z = 5.0F AndAlso a.T(1).X = 1.0F)
    Dim outside As New Gfx3D.Triangle({0.0F, 0.0F, -5.0F, 1.0F, 1.0F, 0.0F, -5.0F, 1.0F, 0.0F, 1.0F, -5.0F, 1.0F, 0.0F, 0.0F, 1.0F, 1.0F, 0.0F, 1.0F, 0.0F, 1.0F, 1.0F})
    Check("gfx3d: a triangle behind the plane is dropped", Gfx3D.Math.Triangle_ClipAgainstPlane(New Gfx3D.Vec3d(0.0F, 0.0F, 0.1F), New Gfx3D.Vec3d(0.0F, 0.0F, 1.0F), outside, a, b) = 0)
  End Sub

  ' A frame so long that rate * time is above 1 must land on the target, not overshoot it
  Private Sub CameraLongFrameChecks()
    Dim lazy As New Camera2D(New Vf2d(100, 80))
    lazy.SetMode(Camera2D.Mode.LazyFollow)
    lazy.SetTarget(New Vf2d(300, 200))
    lazy.Update(1.0F)
    Check("camera: a very long frame does not overshoot in lazy follow", Near(lazy.GetPosition(), 300, 200))
    Dim slide As New Camera2D(New Vf2d(100, 80))
    slide.SetMode(Camera2D.Mode.SlideScreens)
    slide.ScreenSize = New Vi2d(100, 80)
    slide.SetTarget(New Vf2d(250, 100))
    slide.Update(1.0F)
    Dim first = slide.GetPosition()
    slide.Update(1.0F)
    Check("camera: a very long frame does not overshoot when sliding", Near(first, 250, 120) AndAlso Near(slide.GetPosition(), 250, 120))
  End Sub

End Module
