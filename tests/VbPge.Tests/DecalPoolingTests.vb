Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Decals queue a piece of drawing each; those pieces are reused from frame to frame instead of being made again.
Friend Module DecalPoolingTests

  Private Const PerFrame As Integer = 1000

  ' Runs frames that draw PerFrame decals each and returns the bytes the drawing calls allocated in a frame that is not the first few
  Private Function BytesDrawing(draw As Action(Of ScriptGame, Decal, Integer), ByRef frameBytes As Long) As Long
    Dim sheet As New Decal(New Sprite(8, 8))
    Dim drawing As Long
    Dim whole As Long
    Dim startedAt As Long
    Dim game As New ScriptGame With {.Frames = 14}
    game.Frame = Sub(g, n)
                   Dim now = GC.GetAllocatedBytesForCurrentThread()
                   If n = 13 Then whole = now - startedAt
                   startedAt = now
                   Dim before = GC.GetAllocatedBytesForCurrentThread()
                   For i = 0 To PerFrame - 1
                     draw(g, sheet, i)
                   Next
                   If n = 12 Then drawing = GC.GetAllocatedBytesForCurrentThread() - before
                 End Sub
    game.Construct(320, 180, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() New HeadlessRenderer)
    game.Start()
    frameBytes = whole
    Return drawing
  End Function

  ' The last frame of a game whose frame 1 and 2 draw heavily (blended, tinted, in another layout) and whose frame 3 draws one plain decal
  Private Function LastFrame(heavy As Boolean) As Pixel()
    Dim sheet As New Decal(New Sprite(8, 8))
    Dim data = sheet.Sprite.GetData()
    For i = 0 To data.Length - 1
      data(i) = New Pixel(CByte(40 + i * 3), CByte(255 - i * 3), 90, 200)
    Next
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = 3}
    game.Frame = Sub(g, n)
                   g.Clear(Presets.Black)
                   If n < 3 AndAlso heavy Then
                     g.SetDecalMode(DecalMode.Additive)
                     g.SetDecalStructure(DecalStructure.Strip)
                     For i = 0 To 99
                       g.DrawDecal(New Vf2d(i, i), sheet, New Vf2d(2, 2), New Pixel(255, 100, 50))
                       g.DrawRotatedDecal(New Vf2d(20 + i, 30), sheet, 0.3F)
                     Next
                     g.SetDecalMode(DecalMode.Normal)
                     g.SetDecalStructure(DecalStructure.Fan)
                   ElseIf n = 3 Then
                     g.DrawDecal(New Vf2d(4, 4), sheet)
                   End If
                 End Sub
    game.Construct(64, 48, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() renderer)
    game.Start()
    Return CType(renderer.LastFrame.GetData().Clone(), Pixel())
  End Function

  Public Sub Run()
    Dim whole As Long
    Dim whole2 As Long
    Dim whole3 As Long
    Dim plain = BytesDrawing(Sub(g, d, i) g.DrawDecal(New Vf2d(i Mod 300, i Mod 170), d), whole)
    Dim partPiece = BytesDrawing(Sub(g, d, i) g.DrawPartialDecal(New Vf2d(i Mod 300, i Mod 170), d, New Vf2d(0, 0), New Vf2d(4, 4)), whole2)
    Dim rotated = BytesDrawing(Sub(g, d, i) g.DrawRotatedDecal(New Vf2d(i Mod 300, i Mod 170), d, 0.5F), whole3)
    ' Before pieces were reused these were 384, 232 and 440 bytes each
    Check("decal pieces: drawing a decal allocates nothing once the pieces are in stock", plain \ PerFrame <= 8)
    Check("decal pieces: drawing a part of a decal allocates nothing once the pieces are in stock", partPiece \ PerFrame <= 8)
    Check("decal pieces: drawing a rotated decal allocates nothing once the pieces are in stock", rotated \ PerFrame <= 8)
    ' A whole frame costs the renderer's copy of the picture (4 bytes a pixel) and little else
    Check("decal pieces: a whole frame of 1000 decals allocates no more than the picture copy and a little over", whole <= 320L * 180 * 4 + 16384)

    ' Reused pieces carry nothing over: the same last frame whether or not heavier frames came before
    Dim fresh = LastFrame(False)
    Dim reused = LastFrame(True)
    Dim same = fresh.Length = reused.Length
    If same Then
      For i = 0 To fresh.Length - 1
        If fresh(i).N <> reused(i).N Then same = False : Exit For
      Next
    End If
    Check("decal pieces: a frame drawn with reused pieces looks the same as one drawn with new ones", same)

    ' A piece a program put in a layer itself is not taken back
    Dim own As New GPUTask
    own.Vertices.Add(New GPUVertex(0, 0, 0, 1, 0, 0, Presets.White))
    own.Vertices.Add(New GPUVertex(1, 0, 0, 1, 0, 0, Presets.White))
    own.Vertices.Add(New GPUVertex(1, 1, 0, 1, 0, 0, Presets.White))
    own.Mode = DecalMode.Additive
    Dim ownGame As New ScriptGame With {.Frames = 3}
    ownGame.Frame = Sub(g, n)
                      If n = 1 Then g.GetLayers()(0).Tasks.Add(own)
                    End Sub
    ownGame.Construct(32, 16, 1, 1)
    ownGame.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() New HeadlessRenderer)
    ownGame.Start()
    Check("decal pieces: a piece a program made and put in a layer is left as it was", own.Vertices.Count = 3 AndAlso own.Mode = DecalMode.Additive)
  End Sub

End Module
