Imports VbPixelGameEngine

' Geometry2D: a circle follows the mouse over four shapes (a rectangle, a circle, a triangle and a line). Each shape is
' drawn green while the circle overlaps it, cyan while it holds the circle whole; the red dots are where the circle's outline
' crosses theirs, and the yellow dots are the nearest point of each shape to the mouse. The orange ray is fired from a point
' of your choosing toward the mouse and bounces off the shapes (Collision and Reflect), as far as it can.
'
'   Mouse           moves the circle and aims the ray
'   Wheel           the circle's size
'   Left button     moves the ray's starting point
'   Escape          quit

Friend Module Program

  Sub Main()
    Dim game As New GeometryDemo
    If game.Construct(320, 200, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend NotInheritable Class GeometryDemo
  Inherits PixelGameEngine

  Private m_box As Geometry2D.Rect
  Private m_disc As Geometry2D.Circle
  Private m_triangle As Geometry2D.Triangle
  Private m_wall As Geometry2D.Line
  Private m_radius As Single = 14.0F
  Private m_rayStart As New Vf2d(30.0F, 170.0F)

  Public Sub New()
    AppName = "Geometry2D"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    m_box = New Geometry2D.Rect(New Vf2d(30.0F, 30.0F), New Vf2d(80.0F, 50.0F))
    m_disc = New Geometry2D.Circle(New Vf2d(220.0F, 70.0F), 32.0F)
    m_triangle = New Geometry2D.Triangle(New Vf2d(140.0F, 110.0F), New Vf2d(210.0F, 175.0F), New Vf2d(110.0F, 160.0F))
    m_wall = New Geometry2D.Line(New Vf2d(250.0F, 130.0F), New Vf2d(305.0F, 185.0F))
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False

    Dim mouse As New Vf2d(GetMouseX(), GetMouseY())
    If GetMouse(0).Pressed Then m_rayStart = mouse
    m_radius = Math.Min(Math.Max(m_radius + GetMouseWheel() / 120.0F * 2.0F, 3.0F), 60.0F)
    Dim probe As New Geometry2D.Circle(mouse, m_radius)

    Clear(New Pixel(20, 24, 44))

    ' The shapes: how the probe stands to each of them
    Dim grey As Pixel = Presets.Grey
    Dim green As Pixel = Presets.Green
    Dim cyan As Pixel = Presets.Cyan

    Dim boxColor = If(Geometry2D.Contains(m_box, probe), cyan, If(Geometry2D.Overlaps(probe, m_box), green, grey))
    DrawRect(CInt(m_box.Pos.x), CInt(m_box.Pos.y), CInt(m_box.Size.x), CInt(m_box.Size.y), boxColor)

    Dim discColor = If(Geometry2D.Contains(m_disc, probe), cyan, If(Geometry2D.Overlaps(probe, m_disc), green, grey))
    DrawCircle(CInt(m_disc.Pos.x), CInt(m_disc.Pos.y), CInt(m_disc.Radius), discColor)

    Dim triangleColor = If(Geometry2D.Contains(m_triangle, probe), cyan, If(Geometry2D.Overlaps(probe, m_triangle), green, grey))
    DrawTriangle(CInt(m_triangle.A.x), CInt(m_triangle.A.y), CInt(m_triangle.B.x), CInt(m_triangle.B.y), CInt(m_triangle.C.x), CInt(m_triangle.C.y), triangleColor)

    Dim wallColor = If(Geometry2D.Overlaps(probe, m_wall), green, grey)
    DrawLine(CInt(m_wall.Start.x), CInt(m_wall.Start.y), CInt(m_wall.Finish.x), CInt(m_wall.Finish.y), wallColor)

    ' The probe
    DrawCircle(CInt(probe.Pos.x), CInt(probe.Pos.y), CInt(probe.Radius), Presets.White)

    ' Where its outline crosses theirs
    Dim crossings As New List(Of Vf2d)
    crossings.AddRange(Geometry2D.Intersects(probe, m_box))
    crossings.AddRange(Geometry2D.Intersects(probe, m_disc))
    crossings.AddRange(Geometry2D.Intersects(probe, m_triangle))
    crossings.AddRange(Geometry2D.Intersects(probe, m_wall))
    For Each p In crossings
      FillCircle(CInt(p.x), CInt(p.y), 2, Presets.Red)
    Next

    ' The nearest point of each shape to the mouse
    Dim nearest = {Geometry2D.Closest(m_box, mouse), Geometry2D.Closest(m_disc, mouse), Geometry2D.Closest(m_triangle, mouse), Geometry2D.Closest(m_wall, mouse)}
    For Each p In nearest
      FillCircle(CInt(p.x), CInt(p.y), 1, Presets.Yellow)
    Next

    DrawRay(mouse)

    DrawString(4, 4, "Circle " & CInt(m_radius).ToString() & "   crossings " & crossings.Count.ToString(), Presets.White)
    DrawString(4, 14, "Wheel: size   Click: ray start", Presets.White)
    Return True
  End Function

  ' Fires the ray from its start toward the mouse and follows it off the shapes
  Private Sub DrawRay(aim As Vf2d)
    Dim direction = (aim - m_rayStart).Norm()
    If direction.Mag2() < 0.5F Then Return

    Dim orange As Pixel = Presets.Orange
    Dim ray As New Geometry2D.Ray(m_rayStart, direction)
    FillCircle(CInt(m_rayStart.x), CInt(m_rayStart.y), 2, orange)

    For bounce = 0 To 7
      Dim best As Geometry2D.Ray? = Nothing
      Dim bestDistance = Single.MaxValue

      Consider(ray, Geometry2D.Reflect(ray, m_box), best, bestDistance)
      Consider(ray, Geometry2D.Reflect(ray, m_disc), best, bestDistance)
      Consider(ray, Geometry2D.Reflect(ray, m_triangle), best, bestDistance)
      Consider(ray, Geometry2D.Reflect(ray, m_wall), best, bestDistance)

      If Not best.HasValue Then
        ' Off into the distance
        Dim far = ray.Origin + ray.Direction * 600.0F
        DrawLine(CInt(ray.Origin.x), CInt(ray.Origin.y), CInt(far.x), CInt(far.y), orange)
        Return
      End If

      DrawLine(CInt(ray.Origin.x), CInt(ray.Origin.y), CInt(best.Value.Origin.x), CInt(best.Value.Origin.y), orange)
      ' Start again a hair along the new direction, so the surface just hit is not hit again
      ray = New Geometry2D.Ray(best.Value.Origin + best.Value.Direction * 0.05F, best.Value.Direction)
    Next
  End Sub

  Private Shared Sub Consider(ray As Geometry2D.Ray, bounce As Geometry2D.Ray?, ByRef best As Geometry2D.Ray?, ByRef bestDistance As Single)
    If Not bounce.HasValue Then Return
    Dim distance = (bounce.Value.Origin - ray.Origin).Mag2()
    If distance < bestDistance Then
      bestDistance = distance
      best = bounce
    End If
  End Sub

End Class
