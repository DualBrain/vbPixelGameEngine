Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' The draw metrics: counts of what the engine hands the renderer.
Friend Module DrawMetricsTests

  ' Runs frames on the windowless backend. At the start of each frame after the first, what the metrics hold (the frame before) is
  ' recorded and they are reset; draw does the drawing of frame n.
  Private Function Measure(frames As Integer, draw As Action(Of ScriptGame, Integer)) As List(Of DrawMetrics)
    Dim seen As New List(Of DrawMetrics)
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = frames}
    game.Frame = Sub(g, n)
                   If n > 1 Then
                     seen.Add(g.GetDrawMetrics())
                     g.ResetDrawMetrics()
                   End If
                   draw(g, n)
                 End Sub
    game.Construct(32, 16, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() renderer)
    game.Start()
    Return seen
  End Function

  Public Sub Run()
    Dim fresh = New ScriptGame().GetDrawMetrics()
    Check("draw metrics: all zero to begin with", fresh.Frames = 0 AndAlso fresh.DrawCalls = 0 AndAlso fresh.DecalTasks = 0 AndAlso fresh.Vertices = 0 AndAlso fresh.TextureChanges = 0 AndAlso fresh.StateChanges = 0)

    ' A frame with nothing but pixels: the canvas is drawn and sent, nothing else
    Dim plain = Measure(2, Sub(g, n) g.Clear(Presets.Black))(0)
    Check("draw metrics: a frame of only pixels is one frame, one layer, one upload and no pieces", plain.Frames = 1 AndAlso plain.LayersDrawn = 1 AndAlso plain.LayerUploads = 1 AndAlso plain.DecalTasks = 0 AndAlso plain.DrawCalls = 1)
    Check("draw metrics: a frame of only pixels is not put together in software", plain.SoftwareFrames = 0)

    ' Three decals of the same picture: one bind, no state change
    Dim a As New Decal(New Sprite(4, 4))
    Dim b As New Decal(New Sprite(4, 4))
    Dim same = Measure(2, Sub(g, n)
                            g.DrawDecal(New Vf2d(0, 0), a)
                            g.DrawDecal(New Vf2d(5, 0), a)
                            g.DrawDecal(New Vf2d(10, 0), a)
                          End Sub)(0)
    Check("draw metrics: three decals are three pieces and twelve vertices", same.DecalTasks = 3 AndAlso same.Vertices = 12)
    Check("draw metrics: three decals of one picture bind it once", same.TextureChanges = 1)
    Check("draw metrics: three normal decals change no state", same.StateChanges = 0)
    Check("draw metrics: draw calls are the layers and the pieces", same.DrawCalls = 4)
    Check("draw metrics: a frame with decals on a renderer that cannot draw them is counted as software", same.SoftwareFrames = 1)

    ' A, B, A is three binds
    Dim alternate = Measure(2, Sub(g, n)
                                 g.DrawDecal(New Vf2d(0, 0), a)
                                 g.DrawDecal(New Vf2d(5, 0), b)
                                 g.DrawDecal(New Vf2d(10, 0), a)
                               End Sub)(0)
    Check("draw metrics: changing the picture from piece to piece counts each change", alternate.TextureChanges = 3)

    ' A blend mode for the middle one: in, then back out
    Dim modes = Measure(2, Sub(g, n)
                             g.DrawDecal(New Vf2d(0, 0), a)
                             g.SetDecalMode(DecalMode.Additive)
                             g.DrawDecal(New Vf2d(5, 0), a)
                             g.SetDecalMode(DecalMode.Normal)
                             g.DrawDecal(New Vf2d(10, 0), a)
                           End Sub)(0)
    Check("draw metrics: a blend mode change in and out counts twice", modes.StateChanges = 2)

    ' The metrics are for what happened since the reset, and a reset empties them
    Dim every = Measure(4, Sub(g, n) g.DrawDecal(New Vf2d(0, 0), a))
    Check("draw metrics: each frame's numbers are its own when reset every frame", every.Count = 3 AndAlso every.All(Function(m) m.Frames = 1 AndAlso m.DecalTasks = 1))

    Dim total As DrawMetrics
    Dim totalGame As New ScriptGame With {.Frames = 4}
    totalGame.Frame = Sub(g, n)
                        g.DrawDecal(New Vf2d(0, 0), a)
                        total = g.GetDrawMetrics()
                      End Sub
    totalGame.Construct(32, 16, 1, 1)
    totalGame.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() New HeadlessRenderer)
    totalGame.Start()
    Check("draw metrics: without a reset they add up over the frames", total.Frames = 3 AndAlso total.DecalTasks = 3)

    ' A second layer that is shown is drawn and sent when it changes
    Dim layers = Measure(3, Sub(g, n)
                              If n = 1 Then
                                Dim l = CByte(g.CreateLayer())
                                g.EnableLayer(l, True)
                                g.SetDrawTarget(l, True)
                                g.Clear(Presets.Red)
                                g.SetDrawTarget(CByte(0), False)
                              End If
                            End Sub)
    Check("draw metrics: a shown layer is drawn, and the software frame is sent as one picture", layers(0).LayersDrawn = 2 AndAlso layers(1).LayersDrawn = 2 AndAlso layers(0).SoftwareFrames = 1 AndAlso layers(0).LayerUploads = 1 AndAlso layers(1).LayerUploads = 1)

    ' Making a decal, or updating one, is counted
    Dim baseline = Measure(3, Sub(g, n) Return)(0).DecalUpdates ' what the engine itself makes on starting
    Dim updates = Measure(3, Sub(g, n)
                               If n = 1 Then
                                 Dim d As New Decal(New Sprite(2, 2))
                                 d.Update()
                               End If
                             End Sub)
    Check("draw metrics: making a decal and updating it are both counted", updates(0).DecalUpdates = baseline + 2 AndAlso updates(1).DecalUpdates = 0)
  End Sub

  ' On the GPU the engine does not put the frame together: the canvas is sent every frame, other layers only when they changed
  Public Sub RunOnGpu()
    Dim a As New Decal(New Sprite(4, 4))
    Dim seen As New List(Of DrawMetrics)
    Dim ran = RunGpu(32, 16, 1, 4, Sub(g, n)
                                             If n > 1 Then
                                               seen.Add(g.GetDrawMetrics())
                                               g.ResetDrawMetrics()
                                             End If
                                             If n = 1 Then
                                               Dim l = CByte(g.CreateLayer())
                                               g.EnableLayer(l, True)
                                               g.SetDrawTarget(l, True)
                                               g.Clear(Presets.Red)
                                               g.SetDrawTarget(CByte(0), False)
                                             End If
                                             g.DrawDecal(New Vf2d(0, 0), a)
                                           End Sub)
    If Not ran OrElse seen.Count < 3 Then
      Skip("draw metrics on the GPU", "no OpenGL 3.3 window here")
      Return
    End If
    Check("draw metrics (GPU): not counted as software frames", seen.All(Function(m) m.SoftwareFrames = 0))
    Check("draw metrics (GPU): a changed layer is sent with the canvas, then only the canvas", seen(0).LayerUploads = 2 AndAlso seen(1).LayerUploads = 1 AndAlso seen(2).LayerUploads = 1)
    Check("draw metrics (GPU): the layers and the decal are the draw calls", seen(1).LayersDrawn = 2 AndAlso seen(1).DecalTasks = 1 AndAlso seen(1).DrawCalls = 3)
  End Sub

End Module
