Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' The Shade extension, on a real OpenGL 3.3 context. Every result is read back from the target decal.
Friend Module ShaderTests

  Private Function Pic(w As Integer, h As Integer, ParamArray c() As Pixel) As Decal
    Dim s As New Sprite(w, h)
    For y = 0 To h - 1
      For x = 0 To w - 1
        s.SetPixel(x, y, c(y * w + x))
      Next
    Next
    Return New Decal(s)
  End Function

  Private Function Solid(w As Integer, h As Integer, c As Pixel) As Decal
    Dim s As New Sprite(w, h)
    For i = 0 To w * h - 1
      s.GetData(i) = c
    Next
    Return New Decal(s)
  End Function

  ' One complete pass: source in slot 0 through the effect into the target, with the target read back
  Private Sub Pass(shade As Shade, effect As Effect, source As Decal, target As Decal)
    shade.SetSourceDecal(source)
    shade.SetTargetDecal(target)
    shade.Start(effect)
    shade.DrawQuad(New Vf2d(-1, -1), New Vf2d(2, 2))
    shade.End()
    shade.ReadBack(target)
  End Sub

  Private carried As Effect
  Private sharedShade As Shade

  Public Sub Run()
    Dim ran = RunGpu(64, 48, 2, 3,
      Sub(g, n)
        If n <> 1 Then Return
        Dim shade As New Shade
        Check("the OpenGL 3.3 backend can run shaders", Shade.IsSupported)

        Dim src = Pic(2, 2, Presets.Red, Presets.Green, Presets.Blue, Presets.White)
        Dim dst = Solid(2, 2, Presets.Black)

        ' Greyscale: the picture keeps its orientation, and the weights are the standard ones
        Dim grey = shade.MakeEffect(Fx.Greyscale)
        Check("Greyscale compiles " & grey.GetStatus(), grey.IsOK())
        Check("a pass starts", shade.SetSourceDecal(src) = 0 AndAlso shade.SetTargetDecal(dst) = 0 AndAlso shade.Start(grey) = 0)
        shade.Clear()
        shade.DrawQuad(New Vf2d(-1, -1), New Vf2d(2, 2))
        shade.End()
        shade.ReadBack(dst)
        Dim p = dst.Sprite
        Check("Greyscale: red (top left)", Near(p.GetPixel(0, 0), 54, 54, 54, 255))
        Check("Greyscale: green (top right)", Near(p.GetPixel(1, 0), 182, 182, 182, 255))
        Check("Greyscale: blue (bottom left)", Near(p.GetPixel(0, 1), 18, 18, 18, 255))
        Check("Greyscale: white", Near(p.GetPixel(1, 1), 255, 255, 255, 255))
        Check("the source decal is left alone", src.Sprite.GetPixel(0, 0).R = 255 AndAlso src.Sprite.GetPixel(0, 0).G = 0)

        ' Settings
        Dim th = shade.MakeEffect(Fx.Threshold)
        Check("Threshold compiles " & th.GetStatus(), th.IsOK())
        th.SetUniform("threshold", 0.1F)
        Pass(shade, th, src, dst)
        Check("Threshold 0.1 lets red through", Near(dst.Sprite.GetPixel(0, 0), 255, 255, 255, 255) AndAlso Near(dst.Sprite.GetPixel(0, 1), 0, 0, 0, 255))
        th.SetUniform("threshold", 0.5F)
        Pass(shade, th, src, dst)
        Check("Threshold 0.5 does not", Near(dst.Sprite.GetPixel(0, 0), 0, 0, 0, 255) AndAlso Near(dst.Sprite.GetPixel(1, 0), 255, 255, 255, 255))

        ' Box blur: a flat picture stays flat, and an edge is softened
        Dim blur = shade.MakeEffect(Fx.BoxBlur)
        Check("BoxBlur compiles " & blur.GetStatus(), blur.IsOK())
        blur.SetUniform("box_width", 2)
        Dim flat = Solid(16, 16, New Pixel(100, 100, 100, 255))
        Dim flatOut = Solid(16, 16, Presets.Black)
        Pass(shade, blur, flat, flatOut)
        Check("BoxBlur leaves a flat picture flat", Near(flatOut.Sprite.GetPixel(8, 8), 100, 100, 100, 255, 2) AndAlso Near(flatOut.Sprite.GetPixel(1, 1), 100, 100, 100, 255, 2))
        Dim edge = Solid(16, 16, Presets.Black)
        For y = 0 To 15
          For x = 0 To 7
            edge.Sprite.SetPixel(x, y, Presets.White)
          Next
        Next
        edge.Update()
        Dim edgeOut = Solid(16, 16, Presets.Black)
        Pass(shade, blur, edge, edgeOut)
        Dim mid = edgeOut.Sprite.GetPixel(8, 8).R
        Check("BoxBlur softens an edge (white stays white far from it, the edge is in between)", edgeOut.Sprite.GetPixel(1, 8).R > 240 AndAlso edgeOut.Sprite.GetPixel(14, 8).R < 15 AndAlso mid > 20 AndAlso mid < 235)

        ' Sobel: flat is white, an edge is dark
        Dim sobel = shade.MakeEffect(Fx.Sobel)
        Check("Sobel compiles " & sobel.GetStatus(), sobel.IsOK())
        Pass(shade, sobel, flat, flatOut)
        Check("Sobel: a flat picture has no edges", Near(flatOut.Sprite.GetPixel(8, 8), 255, 255, 255, 255, 2))
        Pass(shade, sobel, edge, edgeOut)
        Check("Sobel: an edge is dark and the rest is white", edgeOut.Sprite.GetPixel(7, 8).R < 100 AndAlso edgeOut.Sprite.GetPixel(2, 8).R > 240 AndAlso edgeOut.Sprite.GetPixel(13, 8).R > 240)

        ' Scanlines: no intensity changes nothing, some intensity changes something
        Dim lines = shade.MakeEffect(Fx.Scanline)
        Check("Scanline compiles " & lines.GetStatus(), lines.IsOK())
        Dim mid1 = Solid(16, 16, New Pixel(120, 120, 120, 255))
        lines.SetUniform("intensity", 0.0F)
        Pass(shade, lines, mid1, flatOut)
        Check("Scanline with no intensity is the picture", Near(flatOut.Sprite.GetPixel(5, 5), 120, 120, 120, 255, 1))
        lines.SetUniform("intensity", 0.4F)
        lines.SetUniform("frequency", 50.0F)
        Pass(shade, lines, mid1, flatOut)
        Dim differs = False
        For y = 0 To 15
          If Math.Abs(CInt(flatOut.Sprite.GetPixel(5, y).R) - 120) > 10 Then differs = True
        Next
        Check("Scanline with intensity changes the rows", differs)

        Check("Normal compiles", shade.MakeEffect(Fx.Normal).IsOK())

        ' A bad effect says why, and will not start
        Dim bad = shade.MakeEffect(New EffectConfig("void main() { gl_Position = vec4(0); }", "void main() { this is not glsl }", 1, 1))
        Check("a bad effect is reported with the driver's message", Not bad.IsOK() AndAlso bad.GetStatus().Length > 0)
        Check("a bad effect will not start", shade.Start(bad) <> 0)

        ' The simplified calls work in pixels of the target
        Dim norm = shade.MakeEffect(Fx.Normal)
        Dim big = Solid(8, 6, New Pixel(0, 0, 0, 255))
        shade.SetTargetDecal(big)
        shade.Start(norm)
        shade.Clear(New Pixel(0, 0, 0, 255))
        shade.DrawDecal(New Vf2d(3, 2), src)
        shade.End()
        shade.ReadBack(big)
        Dim b = big.Sprite
        Check("DrawDecal puts the picture at a pixel of the target", Near(b.GetPixel(3, 2), 255, 0, 0, 255) AndAlso Near(b.GetPixel(4, 2), 0, 255, 0, 255) AndAlso Near(b.GetPixel(3, 3), 0, 0, 255, 255) AndAlso Near(b.GetPixel(4, 3), 255, 255, 255, 255))
        Check("and nothing around it", Near(b.GetPixel(2, 2), 0, 0, 0, 255) AndAlso Near(b.GetPixel(5, 2), 0, 0, 0, 255) AndAlso Near(b.GetPixel(3, 4), 0, 0, 0, 255) AndAlso Near(b.GetPixel(3, 1), 0, 0, 0, 255))

        shade.SetTargetDecal(big)
        shade.Start(norm)
        shade.Clear(New Pixel(0, 0, 0, 255))
        shade.DrawPartialDecal(New Vf2d(1, 1), src, New Vf2d(1, 0), New Vf2d(1, 1), New Vf2d(2, 2))
        shade.End()
        shade.ReadBack(big)
        Check("DrawPartialDecal draws the part chosen, scaled", Near(b.GetPixel(1, 1), 0, 255, 0, 255) AndAlso Near(b.GetPixel(2, 2), 0, 255, 0, 255) AndAlso Near(b.GetPixel(3, 1), 0, 0, 0, 255))

        ' A shape with colors: the picture times each corner's color
        Dim poly = Solid(2, 2, Presets.Black)
        shade.SetTargetDecal(poly)
        shade.SetSourceDecal(Solid(2, 2, Presets.White))
        shade.Start(norm)
        shade.DrawPolygonDecal(Solid(2, 2, Presets.White), {New Vf2d(-1, -1), New Vf2d(-1, 1), New Vf2d(1, 1), New Vf2d(1, -1)},
                               {New Vf2d(0, 0), New Vf2d(0, 1), New Vf2d(1, 1), New Vf2d(1, 0)}, New Pixel() {Presets.Red, Presets.Red, Presets.Red, Presets.Red})
        shade.End()
        shade.ReadBack(poly)
        Check("DrawPolygonDecal with vertex colors", Near(poly.Sprite.GetPixel(0, 0), 255, 0, 0, 255) AndAlso Near(poly.Sprite.GetPixel(1, 1), 255, 0, 0, 255))

        ' Two inputs, each on a texture unit of its own
        Dim vs2 = "void main() { float p = 1.0 / inPos.z; gl_Position = p * vec4(inPos.x, inPos.y, 0.0, 1.0); xUV1 = p * inUV1; xUV2 = p * inUV2; xCol = inCol; }"
        Dim add = shade.MakeEffect(New EffectConfig(vs2, "void main() { pix_out = vec4((texture(tex1, xUV1) + texture(tex2, xUV2)).rgb, 1.0); }", 2, 1))
        Check("a two input effect compiles " & add.GetStatus(), add.IsOK())
        Dim one = Solid(1, 1, Presets.Red)
        Dim two = Solid(1, 1, Presets.Green)
        Dim sum = Solid(1, 1, Presets.Black)
        shade.SetSourceDecal(one, 0) : shade.SetSourceDecal(two, 1) : shade.SetTargetDecal(sum)
        shade.Start(add) : shade.DrawQuad(New Vf2d(-1, -1), New Vf2d(2, 2)) : shade.End() : shade.ReadBack(sum)
        Check("two inputs: red + green is yellow", Near(sum.Sprite.GetPixel(0, 0), 255, 255, 0, 255))

        ' Two outputs
        Dim twin = shade.MakeEffect(New EffectConfig(vs2.Replace("xUV2 = p * inUV2; ", ""),
          "layout(location = 1) out vec4 second;" & vbLf & "void main() { pix_out = vec4(1, 0, 0, 1); second = vec4(0, 0, 1, 1); }", 1, 2))
        Check("a two output effect compiles " & twin.GetStatus(), twin.IsOK())
        Dim o1 = Solid(1, 1, Presets.Black)
        Dim o2 = Solid(1, 1, Presets.Black)
        shade.SetSourceDecal(one, 0) : shade.SetTargetDecal(o1, 0) : shade.SetTargetDecal(o2, 1)
        shade.Start(twin) : shade.DrawQuad(New Vf2d(-1, -1), New Vf2d(2, 2)) : shade.End() : shade.ReadBack(o1) : shade.ReadBack(o2)
        Check("two outputs: each target gets its own color", Near(o1.Sprite.GetPixel(0, 0), 255, 0, 0, 255) AndAlso Near(o2.Sprite.GetPixel(0, 0), 0, 0, 255, 255))

        ' TransformedView draws through a shader too: world (1, 1) at scale 2 is pixel (2, 2), and the 2x2 picture is 4x4 there
        Dim view As New TransformedView
        view.Initialise(New Vi2d(8, 6))
        view.SetWorldScale(New Vf2d(2, 2))
        shade.SetTargetDecal(big)
        shade.Start(norm)
        shade.Clear(New Pixel(0, 0, 0, 255))
        view.DrawDecal(shade, New Vf2d(1, 1), src)
        shade.End()
        shade.ReadBack(big)
        Check("TransformedView.DrawDecal through a Shade", Near(big.Sprite.GetPixel(2, 2), 255, 0, 0, 255) AndAlso Near(big.Sprite.GetPixel(5, 2), 0, 255, 0, 255) AndAlso Near(big.Sprite.GetPixel(2, 5), 0, 0, 255, 255) AndAlso Near(big.Sprite.GetPixel(1, 1), 0, 0, 0, 255))

        ' Using it from another thread is refused, not left to crash
        Dim refused = False
        Dim worker As New Threading.Thread(Sub()
                                             Try
                                               shade.MakeEffect(Fx.Normal)
                                             Catch ex As InvalidOperationException
                                               refused = True
                                             End Try
                                           End Sub)
        worker.Start()
        worker.Join()
        Check("another thread is refused", refused)

        ' An effect can be freed, and then will not start
        Dim spare = shade.MakeEffect(Fx.Greyscale)
        spare.Dispose()
        Check("a freed effect will not start", shade.Start(spare) <> 0)
        spare.Dispose() ' freeing twice is fine
        carried = shade.MakeEffect(Fx.Normal)
        sharedShade = shade

        ' And the engine goes on drawing afterwards: the decal drawn into is shown like any other
        g.Clear(Presets.Black)
        g.FillRect(0, 0, 10, 10, Presets.Red)
        g.DrawDecal(New Vf2d(20, 20), big, New Vf2d(2, 2))
      End Sub)

    ' A second run of the engine in the same process: what was made in the first is no use, and says so
    If ran Then
      Dim second = RunGpu(32, 24, 2, 2,
        Sub(g, n)
          If n <> 1 Then Return
          Dim dst = Solid(2, 2, Presets.Black)
          sharedShade.SetTargetDecal(dst)
          Check("an effect from an earlier run will not start", sharedShade.Start(carried) <> 0)
          Dim fresh = sharedShade.MakeEffect(Fx.Normal)
          Check("an effect made in this run does", fresh.IsOK() AndAlso sharedShade.Start(fresh) = 0)
          sharedShade.Clear(Presets.Red)
          sharedShade.End()
          sharedShade.ReadBack(dst)
          Check("and draws", Near(dst.Sprite.GetPixel(0, 0), 255, 0, 0, 255))
          fresh.Dispose()
          sharedShade.Dispose()
        End Sub)
      Check("the second run happened", second)
    End If

    If Not ran Then Skip("Shaders", "this system has no OpenGL 3.3 backend, or it would not start")
  End Sub

End Module
