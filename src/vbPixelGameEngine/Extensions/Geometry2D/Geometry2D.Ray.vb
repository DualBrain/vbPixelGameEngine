' Rays: where they cross shapes, where they collide and bounce, and how far a circle can travel along one before it hits something (Project).
' A ray's direction is expected to be of length 1.

Partial Public NotInheritable Class Geometry2D

#Region "Intersects(ray, shape)"

  ''' <summary>Where two rays cross: one point (when they are along one another, the first ray's origin), or none (parallel, or the crossing is behind one of them).</summary>
  Public Shared Function Intersects(q1 As Ray, q2 As Ray) As List(Of Vf2d)
    Dim originDiff = q2.Origin - q1.Origin
    Dim cp1 = q1.Direction.Cross(q2.Direction)
    Dim cp2 = originDiff.Cross(q2.Direction)

    If cp1 = 0 Then
      If cp2 = 0 Then Return OnePoint(q1.Origin) ' Along one another
      Return NoPoints() ' Parallel
    End If

    Dim cp3 = originDiff.Cross(q1.Direction)
    Dim t1 = cp2 / cp1 ' Distance along the first ray
    Dim t2 = cp3 / cp1 ' Distance along the second

    If t1 >= 0 AndAlso t2 >= 0 Then Return OnePoint(q1.Origin + q1.Direction * t1)
    Return NoPoints() ' They cross, but behind a ray's origin, which is not a crossing in context
  End Function

  ''' <summary>The point, when it is on the ray. (The original takes any point on the endless line through the ray, including behind its origin; this one means the ray.)</summary>
  Public Shared Function Intersects(q As Ray, p As Vf2d) As List(Of Vf2d)
    If Contains(q, p) Then Return OnePoint(p)
    Return NoPoints()
  End Function

  ''' <summary>Where a ray crosses a line segment: one point (when they are along one another, the ray's origin), or none.</summary>
  Public Shared Function Intersects(q As Ray, l As Line) As List(Of Vf2d)
    Dim lineDirection = l.Vector()
    Dim originDiff = l.Start - q.Origin
    Dim cp1 = q.Direction.Cross(lineDirection)
    Dim cp2 = originDiff.Cross(lineDirection)

    If cp1 = 0 Then
      If cp2 = 0 Then Return OnePoint(q.Origin) ' Along one another
      Return NoPoints() ' Parallel
    End If

    Dim cp3 = originDiff.Cross(q.Direction)
    Dim t1 = cp2 / cp1 ' Distance along the ray
    Dim t2 = cp3 / cp1 ' Distance along the line segment

    If t1 >= 0 AndAlso t2 >= 0 AndAlso t2 <= 1 Then Return OnePoint(q.Origin + q.Direction * t1)
    Return NoPoints() ' Behind the ray's origin, or off the end of the segment
  End Function

  ''' <summary>Where a ray crosses a circle's outline: the nearer point first; one point when the ray starts inside it.</summary>
  Public Shared Function Intersects(q As Ray, c As Circle) As List(Of Vf2d)
    Dim hits = RayCircleDistances(q.Origin, q.Direction, c.Pos, c.Radius)
    If hits Is Nothing Then Return NoPoints()
    Dim s1 = hits.Value.First
    Dim s2 = hits.Value.Second

    If s1 < 0 AndAlso s2 < 0 Then Return NoPoints()
    If s1 < 0 Then Return OnePoint(q.Origin + q.Direction * CSng(s2))
    If s2 < 0 Then Return OnePoint(q.Origin + q.Direction * CSng(s1))

    Dim nearer = Math.Min(s1, s2)
    Dim farther = Math.Max(s1, s2)
    Return New List(Of Vf2d) From {q.Origin + q.Direction * CSng(nearer), q.Origin + q.Direction * CSng(farther)}
  End Function

  Public Shared Function Intersects(q As Ray, r As Rect) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To r.SideCount() - 1
      found.AddRange(Intersects(q, r.Side(i)))
    Next
    Return FilterDuplicatePoints(found)
  End Function

  Public Shared Function Intersects(q As Ray, t As Triangle) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To t.SideCount() - 1
      found.AddRange(Intersects(q, t.Side(i)))
    Next
    Return FilterDuplicatePoints(found)
  End Function

  ' The two distances along a ray (as multiples of its direction) at which it meets a circle: Nothing when it misses
  Private Shared Function RayCircleDistances(origin As Vf2d, direction As Vf2d, center As Vf2d, radius As Double) As (First As Double, Second As Double)?
    Dim a As Double = direction.Mag2()
    Dim b As Double = 2.0 * (CDbl(origin.Dot(direction)) - center.Dot(direction))
    Dim c As Double = CDbl(center.Mag2()) + origin.Mag2() - (2.0 * center.x * origin.x) - (2.0 * center.y * origin.y) - (radius * radius)
    Dim d As Double = b * b - 4.0 * a * c
    If d < 0.0 Then Return Nothing
    Dim sd = Math.Sqrt(d)
    Return ((-b + sd) / (2.0 * a), (-b - sd) / (2.0 * a))
  End Function

#End Region

#Region "Collision and Reflect"

  ''' <summary>Where a ray first hits a line segment and the normal of the segment on the side the ray came from; Nothing when it misses.</summary>
  Public Shared Function Collision(q As Ray, l As Line) As (Point As Vf2d, Normal As Vf2d)?
    Dim hits = Intersects(q, l)
    If hits.Count > 0 Then Return (hits(0), l.Vector().Perp().Norm() * l.Side(q.Origin))
    Return Nothing
  End Function

  ''' <summary>Where a ray first hits a rectangle's outline and that side's normal; Nothing when it misses.</summary>
  Public Shared Function Collision(q As Ray, r As Rect) As (Point As Vf2d, Normal As Vf2d)?
    Dim closestHit As Vf2d = Nothing
    Dim normal As Vf2d = Nothing
    Dim closestDistance2 = Double.MaxValue
    Dim collided = False

    For i = 0 To r.SideCount() - 1
      Dim hits = Intersects(q, r.Side(i))
      If hits.Count > 0 Then
        collided = True
        Dim d As Double = (hits(0) - q.Origin).Mag2()
        If d < closestDistance2 Then
          closestDistance2 = d
          closestHit = hits(0)
          normal = r.Side(i).Vector().Perp().Norm()
        End If
      End If
    Next

    If collided Then Return (closestHit, normal)
    Return Nothing
  End Function

  ''' <summary>Where a ray first hits a circle and the normal there (pointing out from the middle); Nothing when it misses.</summary>
  Public Shared Function Collision(q As Ray, c As Circle) As (Point As Vf2d, Normal As Vf2d)?
    Dim hits = Intersects(q, c)
    If hits.Count > 0 Then Return (hits(0), (hits(0) - c.Pos).Norm())
    Return Nothing
  End Function

  ''' <summary>Where a ray first hits a triangle's outline and that side's normal; Nothing when it misses.</summary>
  Public Shared Function Collision(q As Ray, t As Triangle) As (Point As Vf2d, Normal As Vf2d)?
    Dim closestHit As Vf2d = Nothing
    Dim normal As Vf2d = Nothing
    Dim closestDistance2 = Double.MaxValue
    Dim collided = False

    For i = 0 To t.SideCount() - 1
      Dim hits = Intersects(q, t.Side(i))
      If hits.Count > 0 Then
        collided = True
        Dim d As Double = (hits(0) - q.Origin).Mag2()
        If d < closestDistance2 Then
          closestDistance2 = d
          closestHit = hits(0)
          normal = t.Side(i).Vector().Perp().Norm()
        End If
      End If
    Next

    If collided Then Return (closestHit, normal)
    Return Nothing
  End Function

  ' The direction bounced off a surface with a normal: d - 2 (d . n) n
  Private Shared Function Bounce(direction As Vf2d, normal As Vf2d) As Vf2d
    Return direction - normal * (2.0F * direction.Dot(normal))
  End Function

  ''' <summary>The ray that bounces off a line segment, starting at the point it hit; Nothing when it misses.</summary>
  Public Shared Function Reflect(q As Ray, l As Line) As Ray?
    Dim hit = Collision(q, l)
    If hit.HasValue Then Return New Ray(hit.Value.Point, Bounce(q.Direction, hit.Value.Normal))
    Return Nothing
  End Function

  Public Shared Function Reflect(q As Ray, r As Rect) As Ray?
    Dim hit = Collision(q, r)
    If hit.HasValue Then Return New Ray(hit.Value.Point, Bounce(q.Direction, hit.Value.Normal))
    Return Nothing
  End Function

  Public Shared Function Reflect(q As Ray, c As Circle) As Ray?
    Dim hit = Collision(q, c)
    If hit.HasValue Then Return New Ray(hit.Value.Point, Bounce(q.Direction, hit.Value.Normal))
    Return Nothing
  End Function

  ''' <summary>The ray that bounces off a triangle. (The original lists this one as one that always fails; here it works, since it needs only the collision.)</summary>
  Public Shared Function Reflect(q As Ray, t As Triangle) As Ray?
    Dim hit = Collision(q, t)
    If hit.HasValue Then Return New Ray(hit.Value.Point, Bounce(q.Direction, hit.Value.Normal))
    Return Nothing
  End Function

#End Region

#Region "Project"

  ' The nearest of some points to a ray's origin; Nothing when there are none
  Private Shared Function NearestTo(origin As Vf2d, points As List(Of Vf2d)) As Vf2d?
    If points.Count = 0 Then Return Nothing
    Dim nearest = points(0)
    Dim nearestDistance = Double.MaxValue
    For Each p In points
      Dim d As Double = (p - origin).Mag2()
      If d < nearestDistance Then
        nearestDistance = d
        nearest = p
      End If
    Next
    Return nearest
  End Function

  ''' <summary>Moves a circle along a ray until it touches a point: where the circle's middle is then, or Nothing if it never does.</summary>
  Public Shared Function Project(c As Circle, p As Vf2d, q As Ray) As Vf2d?
    Return Project(c, New Circle(p, 0.0F), q)
  End Function

  ''' <summary>Moves a circle along a ray until it touches another circle: where the first circle's middle is then, or Nothing if it never does.</summary>
  Public Shared Function Project(c1 As Circle, c2 As Circle, q As Ray) As Vf2d?
    Dim reach = CDbl(c1.Radius) + c2.Radius
    Dim hits = RayCircleDistances(q.Origin, q.Direction, c2.Pos, reach)
    If hits Is Nothing Then Return Nothing
    Dim s1 = hits.Value.First
    Dim s2 = hits.Value.Second

    If s1 < 0 AndAlso s2 < 0 Then Return Nothing
    If s1 < 0 Then Return q.Origin + q.Direction * CSng(s2)
    If s2 < 0 Then Return q.Origin + q.Direction * CSng(s1)
    Return q.Origin + q.Direction * CSng(Math.Min(s1, s2))
  End Function

  ''' <summary>Moves a circle along a ray until it touches a line segment (treated as a capsule as wide as the circle): where the circle's middle is then, or Nothing.</summary>
  Public Shared Function Project(c As Circle, l As Line, q As Ray) As Vf2d?
    Dim all As New List(Of Vf2d)

    ' The ends of the segment, as circles
    all.AddRange(Intersects(q, New Circle(l.Start, c.Radius)))
    all.AddRange(Intersects(q, New Circle(l.Finish, c.Radius)))

    ' The two sides of the capsule: the segment moved a radius to either side
    Dim displace = l.Vector().Norm().Perp() * c.Radius
    all.AddRange(Intersects(q, New Line(l.Start + displace, l.Finish + displace)))
    all.AddRange(Intersects(q, New Line(l.Start - displace, l.Finish - displace)))

    Return NearestTo(q.Origin, all)
  End Function

  Public Shared Function Project(c As Circle, r As Rect, q As Ray) As Vf2d?
    Dim all As New List(Of Vf2d)
    For i = 0 To r.SideCount() - 1
      Dim hit = Project(c, r.Side(i), q)
      If hit.HasValue Then all.Add(hit.Value)
    Next
    Return NearestTo(q.Origin, all)
  End Function

  Public Shared Function Project(c As Circle, t As Triangle, q As Ray) As Vf2d?
    Dim all As New List(Of Vf2d)
    For i = 0 To t.SideCount() - 1
      Dim hit = Project(c, t.Side(i), q)
      If hit.HasValue Then all.Add(hit.Value)
    Next
    Return NearestTo(q.Origin, all)
  End Function

#End Region

End Class
