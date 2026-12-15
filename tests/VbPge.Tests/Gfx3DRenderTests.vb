Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Gfx3D's PipeLine: triangles, lines and circles drawn on the windowless backend, and the pixels looked at.
' The camera is at the origin looking down +z, with a 90 degree view on a 64 x 48 screen (aspect 0.75), so a point at (x, y, z) lands on the
' screen at ((0.75 * x / z + 1) * 32, (y / z + 1) * 24). A triangle with corners (-2,-2), (2,-2) and (0,2) at z = 5 covers x 22 to 41 and y 14 to 33,
' with the middle of the screen (32, 24) well inside it. The screen's y runs downward, so the two corners at y = -2 are the top ones and the point at y = 2 is at the bottom.
Friend Module Gfx3DRenderTests

  Private ReadOnly Back As New Pixel(0, 0, 60)

  ' Draws one scene on the dark blue background and returns what was shown
  Private Function Shot(scene As Action(Of Gfx3D.PipeLine)) As Sprite
    Return RunHeadless(64, 48, Sub(g, n)
                                 g.Clear(Back)
                                 Gfx3D.ConfigureDisplay()
                                 Gfx3D.ClearDepth()
                                 Dim pipe As New Gfx3D.PipeLine
                                 pipe.SetProjection(90.0F, 0.75F, 0.1F, 1000.0F, 0.0F, 0.0F, 64.0F, 48.0F)
                                 scene(pipe)
                               End Sub)
  End Function

  ' A triangle whose corners are all one color. Facing one way or the other depends on the order of the corners.
  Private Function Solid(z As Single, col As Pixel, Optional scale As Single = 1.0F, Optional reverse As Boolean = False) As Gfx3D.Triangle
    Dim a = {-2.0F * scale, -2.0F * scale, z}, b = {2.0F * scale, -2.0F * scale, z}, c = {0.0F, 2.0F * scale, z}
    If reverse Then Dim swap = b : b = c : c = swap
    Dim result As New Gfx3D.Triangle({a(0), a(1), a(2), 1.0F, b(0), b(1), b(2), 1.0F, c(0), c(1), c(2), 1.0F, 0, 0, 1, 0, 0, 1, 0, 0, 1})
    result.Col(0) = col : result.Col(1) = col : result.Col(2) = col
    Return result
  End Function

  Private Function One(t As Gfx3D.Triangle) As List(Of Gfx3D.Triangle)
    Return New List(Of Gfx3D.Triangle) From {t}
  End Function

  Private Function Is3(p As Pixel, r As Integer, g As Integer, b As Integer) As Boolean
    Return Near(p, r, g, b, 255, 3)
  End Function

  Private Function Background(p As Pixel) As Boolean
    Return Is3(p, Back.R, Back.G, Back.B)
  End Function

  Private Function Drawn(p As Pixel) As Boolean
    Return Not Background(p)
  End Function

  Private ReadOnly Red As New Pixel(255, 0, 0)
  Private ReadOnly Green As New Pixel(0, 255, 0)

  Public Sub Run()
    Dim count As Integer
    Const flat = Gfx3D.RenderFlags.RenderFlat

    ' Flat
    Dim s = Shot(Sub(p) count = p.Render(One(Solid(5, Red)), flat))
    Check("gfx3d render: a flat triangle fills its middle in its color", Is3(s.GetPixel(32, 24), 255, 0, 0) AndAlso count = 1)
    Check("gfx3d render: ... and nothing outside it", Background(s.GetPixel(5, 5)) AndAlso Background(s.GetPixel(60, 40)) AndAlso Background(s.GetPixel(32, 8)) AndAlso Background(s.GetPixel(20, 24)))
    Check("gfx3d render: ... with its two top corners and its bottom point where the projection puts them", Drawn(s.GetPixel(32, 20)) AndAlso Drawn(s.GetPixel(26, 16)) AndAlso Drawn(s.GetPixel(38, 16)) AndAlso Background(s.GetPixel(22, 33)) AndAlso Background(s.GetPixel(42, 33)))

    Dim far = Shot(Sub(p) p.Render(One(Solid(10, Red)), flat))
    Dim farCount = 0
    For y = 0 To 47
      For x = 0 To 63
        If Drawn(far.GetPixel(x, y)) Then farCount += 1
      Next
    Next
    Dim nearCount = 0
    For y = 0 To 47
      For x = 0 To 63
        If Drawn(s.GetPixel(x, y)) Then nearCount += 1
      Next
    Next
    Check("gfx3d render: the same triangle twice as far away covers about a quarter of the area", farCount > 0 AndAlso Math.Abs(farCount * 4 - nearCount) < nearCount * 0.25)

    ' Wire
    Dim wire = Shot(Sub(p) p.Render(One(Solid(5, Green)), Gfx3D.RenderFlags.RenderWire))
    Check("gfx3d render: wire draws the edges in red and leaves the inside alone", Is3(wire.GetPixel(32, 14), 255, 0, 0) AndAlso Background(wire.GetPixel(32, 24)))

    ' Which way a triangle faces
    Dim cw1 = 0, ccw1 = 0, cw2 = 0, ccw2 = 0
    Shot(Sub(p)
           cw1 = p.Render(One(Solid(5, Red)), flat Or Gfx3D.RenderFlags.RenderCullCw)
           ccw1 = p.Render(One(Solid(5, Red)), flat Or Gfx3D.RenderFlags.RenderCullCcw)
           cw2 = p.Render(One(Solid(5, Red, 1.0F, True)), flat Or Gfx3D.RenderFlags.RenderCullCw)
           ccw2 = p.Render(One(Solid(5, Red, 1.0F, True)), flat Or Gfx3D.RenderFlags.RenderCullCcw)
         End Sub)
    Check("gfx3d render: culling drops a triangle on one side and keeps it on the other", cw1 + ccw1 = 1 AndAlso cw2 + ccw2 = 1)
    Check("gfx3d render: ... and the reversed triangle is the opposite way round", cw1 = ccw2 AndAlso ccw1 = cw2)
    Dim noCull = 0
    Shot(Sub(p) noCull = p.Render(One(Solid(5, Red, 1.0F, True)), flat))
    Check("gfx3d render: with no culling flag both are kept", noCull = 1)

    ' Depth
    Dim nearFirst = Shot(Sub(p)
                           Dim both = One(Solid(4, Red))
                           both.Add(Solid(8, Green, 3.0F))
                           p.Render(both, flat Or Gfx3D.RenderFlags.RenderDepth)
                         End Sub)
    Dim farFirst = Shot(Sub(p)
                          Dim both = One(Solid(8, Green, 3.0F))
                          both.Add(Solid(4, Red))
                          p.Render(both, flat Or Gfx3D.RenderFlags.RenderDepth)
                        End Sub)
    Check("gfx3d render: with depth the nearer triangle wins whichever is drawn first", Is3(nearFirst.GetPixel(32, 24), 255, 0, 0) AndAlso Is3(farFirst.GetPixel(32, 24), 255, 0, 0))
    Dim noDepth = Shot(Sub(p)
                         Dim both = One(Solid(4, Red))
                         both.Add(Solid(8, Green, 3.0F))
                         p.Render(both, flat)
                       End Sub)
    Check("gfx3d render: without depth the one drawn last wins", Is3(noDepth.GetPixel(32, 24), 0, 255, 0))
    Check("gfx3d render: the farther triangle still shows where the nearer one is not", Is3(farFirst.GetPixel(32, 37), 0, 255, 0) AndAlso Is3(nearFirst.GetPixel(32, 37), 0, 255, 0))

    ' Textured: the left half of the picture is red and the right half is blue, so the left of the triangle comes out red and the right blue
    Dim tex As New Sprite(8, 8)
    For y = 0 To 7
      For x = 0 To 7
        tex.SetPixel(x, y, If(x < 4, Red, New Pixel(0, 0, 255)))
      Next
    Next
    Dim textured = Shot(Sub(p)
                          Dim t As New Gfx3D.Triangle({-2, -2, 5, 1, 2, -2, 5, 1, 0, 2, 5, 1, 0, 0, 1, 1, 0, 1, 0.5F, 1, 1})
                          t.Col(0) = Presets.White : t.Col(1) = Presets.White : t.Col(2) = Presets.White
                          p.SetTexture(tex)
                          p.Render(One(t), Gfx3D.RenderFlags.RenderTextured)
                        End Sub)
    Check("gfx3d render: a textured triangle shows the left of the picture on the left", Is3(textured.GetPixel(29, 24), 255, 0, 0))
    Check("gfx3d render: ... and the right of the picture on the right", Is3(textured.GetPixel(35, 24), 0, 0, 255))
    Dim plain = Shot(Sub(p)
                       Dim t As New Gfx3D.Triangle({-2, -2, 5, 1, 2, -2, 5, 1, 0, 2, 5, 1, 0, 0, 1, 1, 0, 1, 0.5F, 1, 1})
                       t.Col(0) = Green : t.Col(1) = Green : t.Col(2) = Green
                       p.SetTexture(tex)
                       p.Render(One(t), flat)
                     End Sub)
    Check("gfx3d render: without the textured flag the picture is not used", Is3(plain.GetPixel(29, 24), 0, 255, 0) AndAlso Is3(plain.GetPixel(35, 24), 0, 255, 0))

    ' Lights
    Dim white As New Pixel(255, 255, 255)
    Dim noLight = Shot(Sub(p) p.Render(One(Solid(5, white)), flat Or Gfx3D.RenderFlags.RenderLights))
    Check("gfx3d render: with the lights flag and no light the triangle is black (as in the original)", Is3(noLight.GetPixel(32, 24), 0, 0, 0))
    Dim ambient = Shot(Sub(p)
                         p.SetLightSource(0, Gfx3D.Light.Ambient, New Pixel(100, 50, 25), New Gfx3D.Vec3d(0, 0, 0))
                         p.Render(One(Solid(5, white)), flat Or Gfx3D.RenderFlags.RenderLights)
                       End Sub)
    Check("gfx3d render: an ambient light sets the least light a triangle gets", Near(ambient.GetPixel(32, 24), 100, 50, 25, 255, 2))
    Dim towards = Shot(Sub(p)
                         p.SetLightSource(0, Gfx3D.Light.Directional, white, New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(0, 0, 1))
                         p.Render(One(Solid(5, white)), flat Or Gfx3D.RenderFlags.RenderLights)
                       End Sub)
    Dim away = Shot(Sub(p)
                      p.SetLightSource(0, Gfx3D.Light.Directional, white, New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(0, 0, -1))
                      p.Render(One(Solid(5, white)), flat Or Gfx3D.RenderFlags.RenderLights)
                    End Sub)
    Check("gfx3d render: a directional light along the normal lights the triangle fully and the opposite one not at all", (Is3(towards.GetPixel(32, 24), 255, 255, 255) AndAlso Is3(away.GetPixel(32, 24), 0, 0, 0)) OrElse (Is3(away.GetPixel(32, 24), 255, 255, 255) AndAlso Is3(towards.GetPixel(32, 24), 0, 0, 0)))
    Dim half = Shot(Sub(p)
                      p.SetLightSource(0, Gfx3D.Light.Directional, New Pixel(100, 100, 100), New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(0, 0, 1))
                      p.SetLightSource(1, Gfx3D.Light.Directional, New Pixel(100, 100, 100), New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(0, 0, -1))
                      p.Render(One(Solid(5, white)), flat Or Gfx3D.RenderFlags.RenderLights)
                    End Sub)
    Check("gfx3d render: the light from several sources is added, one side at a time", Near(half.GetPixel(32, 24), 100, 100, 100, 255, 2))
    Dim disabled = Shot(Sub(p)
                          p.SetLightSource(0, Gfx3D.Light.Ambient, white, New Gfx3D.Vec3d(0, 0, 0))
                          p.SetLightSource(0, Gfx3D.Light.Disabled, white, New Gfx3D.Vec3d(0, 0, 0))
                          p.Render(One(Solid(5, white)), flat Or Gfx3D.RenderFlags.RenderLights)
                        End Sub)
    Check("gfx3d render: a light that is disabled again gives no light", Is3(disabled.GetPixel(32, 24), 0, 0, 0))

    ' Near plane: a triangle that starts behind the camera is cut, a triangle wholly behind it is dropped
    Dim behind = 0, across = 0
    Dim cut = Shot(Sub(p)
                     Dim t As New Gfx3D.Triangle({-2, -2, -3, 1, 2, -2, -3, 1, 0, 0, 8, 1, 0, 0, 1, 1, 0, 1, 0.5F, 1, 1})
                     t.Col(0) = Red : t.Col(1) = Red : t.Col(2) = Red
                     across = p.Render(One(t), flat)
                     behind = p.Render(One(Solid(-5, Red)), flat)
                   End Sub)
    Check("gfx3d render: a triangle that reaches behind the camera is cut at the near plane and still drawn", across >= 1)
    Check("gfx3d render: a triangle wholly behind the camera draws nothing", behind = 0)

    ' The camera, the transform and the viewport
    Dim fromBack = Shot(Sub(p)
                          p.SetCamera(New Gfx3D.Vec3d(0, 0, -5), New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(0, 1, 0))
                          p.Render(One(Solid(0, Red)), flat)
                        End Sub)
    Check("gfx3d render: a camera 5 back from a triangle at z = 0 sees what a camera at the origin sees at z = 5", Is3(fromBack.GetPixel(32, 24), 255, 0, 0) AndAlso Background(fromBack.GetPixel(5, 5)))
    Dim moved = Shot(Sub(p)
                       p.SetTransform(Gfx3D.Math.Mat_MakeTranslation(4, 0, 0))
                       p.Render(One(Solid(5, Red)), flat)
                     End Sub)
    Check("gfx3d render: the world transform moves the triangle", Is3(moved.GetPixel(51, 24), 255, 0, 0) AndAlso Background(moved.GetPixel(32, 24)))
    Dim inView = Shot(Sub(p)
                        p.SetProjection(90.0F, 1.0F, 0.1F, 1000.0F, 32.0F, 0.0F, 32.0F, 48.0F)
                        p.Render(One(Solid(5, Red)), flat)
                      End Sub)
    Dim leftEmpty = True
    For y = 0 To 47
      For x = 0 To 31
        If Drawn(inView.GetPixel(x, y)) Then leftEmpty = False
      Next
    Next
    Check("gfx3d render: a viewport on the right half of the screen draws only there", leftEmpty AndAlso Is3(inView.GetPixel(48, 24), 255, 0, 0))

    ' Lines and circles
    Dim line = Shot(Sub(p) p.RenderLine(New Gfx3D.Vec3d(-2, 0, 5), New Gfx3D.Vec3d(2, 0, 5), Green))
    Check("gfx3d render: a line is drawn between the projected ends", Is3(line.GetPixel(32, 24), 0, 255, 0) AndAlso Is3(line.GetPixel(27, 24), 0, 255, 0) AndAlso Background(line.GetPixel(32, 20)) AndAlso Background(line.GetPixel(20, 24)))
    Dim lineBehind = Shot(Sub(p) p.RenderLine(New Gfx3D.Vec3d(-2, 0, -5), New Gfx3D.Vec3d(2, 0, -5), Green))
    Check("gfx3d render: a line behind the camera draws nothing", Background(lineBehind.GetPixel(32, 24)))
    Dim circle = Shot(Sub(p) p.RenderCircleXZ(New Gfx3D.Vec3d(0, 0, 5), 1.0F, Green))
    Check("gfx3d render: a circle is a disc of the projected radius", Is3(circle.GetPixel(32, 24), 0, 255, 0) AndAlso Is3(circle.GetPixel(35, 24), 0, 255, 0) AndAlso Background(circle.GetPixel(40, 24)))
  End Sub

End Module
