Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Gfx2D: the affine transform (Rotate, Translate, Scale, Shear, Perspective, Forward, Backward, Invert) and DrawSprite.
' Expected values are worked out by hand from the original's matrices: each new operation is applied after the ones before it.
Friend Module Gfx2DTests

  Private Function Near(a As Single, b As Single) As Boolean
    Return Math.Abs(a - b) < 0.001F
  End Function

  Private Function Maps(t As Gfx2D.Transform2D, x As Single, y As Single, ex As Single, ey As Single) As Boolean
    Dim ox, oy As Single
    t.Forward(x, y, ox, oy)
    Return Near(ox, ex) AndAlso Near(oy, ey)
  End Function

  Public Sub Run()
    Dim t As New Gfx2D.Transform2D
    Check("gfx2d: a new transform leaves points where they are", Maps(t, 3, 4, 3, 4))

    t.Translate(5, 7)
    Check("gfx2d: Translate moves a point", Maps(t, 1, 1, 6, 8))
    t.Reset()
    Check("gfx2d: Reset gives the identity again", Maps(t, 1, 1, 1, 1))

    t.Scale(2, 3) : t.Translate(5, 7)
    Check("gfx2d: operations apply in the order they were added (scale, then translate)", Maps(t, 1, 1, 7, 10))
    t.Reset() : t.Translate(5, 7) : t.Scale(2, 3)
    Check("gfx2d: ... and translate then scale is different", Maps(t, 1, 1, 12, 24))

    t.Reset() : t.Shear(0.5F, 0)
    Check("gfx2d: Shear(sx, 0) slides x by sx times y", Maps(t, 0, 10, 5, 10) AndAlso Maps(t, 10, 0, 10, 0))
    t.Reset() : t.Shear(0, 0.5F)
    Check("gfx2d: Shear(0, sy) slides y by sy times x", Maps(t, 10, 0, 10, 5) AndAlso Maps(t, 0, 10, 0, 10))

    t.Reset() : t.Rotate(MathF.PI / 2) : t.Translate(10, 0)
    Check("gfx2d: Rotate then Translate", Maps(t, 1, 0, 10, -1) AndAlso Maps(t, 0, 1, 11, 0))

    t.Reset() : t.Perspective(0.01F, 0)
    Check("gfx2d: Perspective divides by 1 + ox*x + oy*y", Maps(t, 100, 0, 50, 0) AndAlso Maps(t, 0, 50, 0, 50))

    t.Reset() : t.Translate(-8, -8) : t.Rotate(0.7F) : t.Scale(1.5F, 0.5F) : t.Shear(0.3F, -0.2F) : t.Translate(40, 30)
    Dim roundTrip = True
    For Each p In {(0.0F, 0.0F), (10.0F, 3.0F), (-4.0F, 9.0F), (25.0F, 25.0F)}
      Dim fx, fy, bx, by As Single
      t.Forward(p.Item1, p.Item2, fx, fy)
      t.Invert()
      t.Backward(fx, fy, bx, by)
      If Not (Near(bx, p.Item1) AndAlso Near(by, p.Item2)) Then roundTrip = False
    Next
    Check("gfx2d: Backward undoes Forward after Invert, for a mix of operations", roundTrip)

    t.Reset() : t.Translate(5, 5)
    Dim ax, ay As Single
    t.Backward(10, 10, ax, ay)
    Check("gfx2d: Backward works without a call to Invert first (the original reads an unmade inverse)", Near(ax, 5) AndAlso Near(ay, 5))
    t.Translate(1, 0)
    t.Backward(10, 10, ax, ay)
    Check("gfx2d: ... and follows a change made after it", Near(ax, 4) AndAlso Near(ay, 5))

    ' DrawSprite: a 4x4 sprite whose pixels say where they came from
    Dim sprite As New Sprite(4, 4)
    For y = 0 To 3
      For x = 0 To 3
        sprite.SetPixel(x, y, New Pixel(CByte(40 + x * 50), CByte(40 + y * 50), 200, 255))
      Next
    Next
    Dim same = True
    Dim shown = RunHeadless(32, 24, Sub(g, n)
                                      g.Clear(Presets.Black)
                                      Dim id As New Gfx2D.Transform2D
                                      Gfx2D.DrawSprite(sprite, id)
                                    End Sub)
    For y = 0 To 3
      For x = 0 To 3
        If Not shown.GetPixel(x, y).Equals(sprite.GetPixel(x, y)) Then same = False
      Next
    Next
    Check("gfx2d: DrawSprite with the identity copies the sprite to the top left", same AndAlso shown.GetPixel(4, 0).R = 0 AndAlso shown.GetPixel(0, 4).R = 0)

    Dim moved = RunHeadless(32, 24, Sub(g, n)
                                      g.Clear(Presets.Black)
                                      Dim tr As New Gfx2D.Transform2D
                                      tr.Translate(10, 5)
                                      Gfx2D.DrawSprite(sprite, tr)
                                    End Sub)
    Check("gfx2d: DrawSprite follows a translation", moved.GetPixel(10, 5).Equals(sprite.GetPixel(0, 0)) AndAlso moved.GetPixel(13, 8).Equals(sprite.GetPixel(3, 3)) AndAlso moved.GetPixel(9, 5).R = 0)

    Dim doubled = RunHeadless(32, 24, Sub(g, n)
                                        g.Clear(Presets.Black)
                                        Dim sc As New Gfx2D.Transform2D
                                        sc.Scale(2, 2)
                                        Gfx2D.DrawSprite(sprite, sc)
                                      End Sub)
    ' The original samples at (x + 0.5) of a position that is already a pixel's corner, so an enlarged sprite is half a pixel off
    ' (pixel 1 of the output shows source pixel 1, not 0); the even output pixels land on the source pixels exactly.
    Check("gfx2d: DrawSprite follows a scale (even output pixels show every source pixel, 8 pixels wide)",
          doubled.GetPixel(0, 0).Equals(sprite.GetPixel(0, 0)) AndAlso doubled.GetPixel(2, 2).Equals(sprite.GetPixel(1, 1)) AndAlso
          doubled.GetPixel(4, 4).Equals(sprite.GetPixel(2, 2)) AndAlso doubled.GetPixel(6, 6).Equals(sprite.GetPixel(3, 3)) AndAlso doubled.GetPixel(8, 8).R = 0)

    Dim noThrow = True
    Try
      RunHeadless(8, 8, Sub(g, n) Gfx2D.DrawSprite(Nothing, New Gfx2D.Transform2D))
    Catch ex As Exception
      noThrow = False
    End Try
    Check("gfx2d: DrawSprite with no sprite does nothing", noThrow)
  End Sub

End Module
