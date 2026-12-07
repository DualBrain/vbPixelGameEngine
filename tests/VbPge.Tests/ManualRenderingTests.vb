Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Manual rendering (ManualRendering, SetRenderViewport, DrawLayer, FlushLayerDecals, FlushLayerGPUTasks). The windowless backend cannot do
' it, so what is checked here is that a program that asks for it still gets its frame; GpuDecalTests runs the real thing on each GPU renderer.
Friend Module ManualRenderingTests

  ' The 3D scene of Hardware3DTests, drawn by the program: it clears, draws the layer and then flushes what was queued
  Friend Sub DrawManually(g As ScriptGame, decal As Decal)
    g.ManualRendering = True
    Hardware3DTests.DrawScene(g, decal)
    g.SetRenderViewport(New Vi2d(0, 0), New Vi2d(g.ScreenWidth, g.ScreenHeight), True)
    g.DrawLayer(CByte(0))
    g.FlushLayerGPUTasks(CByte(0))
    g.FlushLayerDecals(CByte(0))
  End Sub

  ' A red canvas squeezed into the left half of the window, and a green decal over the top right quarter, laid out in that quarter's own coordinates
  Friend Sub DrawRegions(g As ScriptGame)
    g.Clear(Presets.Red)
    g.ManualRendering = True
    Dim w = g.ScreenWidth, h = g.ScreenHeight
    g.SetRenderViewport(New Vi2d(0, 0), New Vi2d(w \ 2, h), True)
    g.DrawLayer(CByte(0))
    g.SetRenderViewport(New Vi2d(w \ 2, 0), New Vi2d(w \ 2, h \ 2), False, True)
    g.FillRectDecal(New Vf2d(0, 0), New Vf2d(w \ 2, h \ 2), Presets.Green)
    g.FlushLayerDecals(CByte(0))
  End Sub

  Private Function Hex(p As Pixel) As String
    Return p.R & "," & p.G & "," & p.B
  End Function

  Friend Sub CheckRegions(name As String, w As Integer, h As Integer, pixelAt As Func(Of Integer, Integer, Pixel))
    Dim red As Pixel = Presets.Red, green As Pixel = Presets.Green
    Console.WriteLine("     {0}x{1}: left {2} top left {3} top right {4} bottom right {5}", w, h, Hex(pixelAt(w \ 4, h \ 2)), Hex(pixelAt(3, 3)), Hex(pixelAt(3 * w \ 4, h \ 4)), Hex(pixelAt(3 * w \ 4, 3 * h \ 4)))
    Check("the canvas fills the left half of the window (" & name & ")", Near(pixelAt(w \ 4, h \ 2), red.R, red.G, red.B, 255, 2) AndAlso Near(pixelAt(3, 3), red.R, red.G, red.B, 255, 2) AndAlso Near(pixelAt(w \ 2 - 4, h - 4), red.R, red.G, red.B, 255, 2))
    Check("a decal in region coordinates fills the top right quarter (" & name & ")", Near(pixelAt(3 * w \ 4, h \ 4), green.R, green.G, green.B, 255, 2) AndAlso Near(pixelAt(w \ 2 + 4, 4), green.R, green.G, green.B, 255, 2) AndAlso Near(pixelAt(w - 4, h \ 2 - 4), green.R, green.G, green.B, 255, 2))
    Check("the bottom right quarter was cleared and left empty (" & name & ")", Near(pixelAt(3 * w \ 4, 3 * h \ 4), 0, 0, 0, 255, 2))
  End Sub

  Public Sub Run()
    Dim supported = True, enabled = True
    Dim shown = RunHeadless(64, 48, Sub(g, n)
                                      g.Clear(Presets.Red)
                                      g.ManualRendering = True
                                      supported = g.IsManualRenderingSupported
                                      enabled = g.ManualRendering
                                      g.SetRenderViewport(New Vi2d(0, 0), New Vi2d(32, 24), True)
                                      g.DrawLayer(CByte(0))
                                      g.FlushLayerDecals(CByte(0))
                                      g.FlushLayerGPUTasks(CByte(0))
                                    End Sub)
    Check("the windowless backend cannot be rendered by hand", Not supported AndAlso Not enabled)
    Check("a program that asks for manual rendering still gets its frame", Near(shown.GetPixel(60, 44), 255, 0, 0, 255))
  End Sub

End Module
