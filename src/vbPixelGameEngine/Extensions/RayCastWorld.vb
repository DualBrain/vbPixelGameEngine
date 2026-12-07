' Port of olcPGEX_RayCastWorld v1.02: a "Wolfenstein" style ray casting renderer with textured floors, ceilings and walls, objects drawn as billboards,
' and a simple physics step that keeps circular objects out of the walls and out of each other.
'
' You describe the world; the extension draws it. Derive from Engine and implement:
'   SelectSceneryPixel   the color of a point on a wall, floor or ceiling
'   IsLocationSolid      whether a map cell is a wall
'   GetObjectWidth / GetObjectHeight   the size of an object (by its generic id) in cells
'   SelectObjectPixel    the color of a point of an object's picture (an alpha below 255 is see-through)
' then call SetCamera, Update(elapsedTime) to move the objects and Render() to draw, each frame. The screen is not cleared by Render.
'
' Differences from the original, all for .NET: the types are WorldObject (the original's Object) and Engine in the Rcw namespace, the fields are
' named in .NET style, and the object list is a Dictionary(Of UInteger, WorldObject). Positions that would be a float to int conversion of
' infinity or NaN in C++ (the row of the horizon, where a floor or ceiling is infinitely far) become 0 or the nearest integer instead.

Namespace Rcw

  ''' <summary>Something in the world: a position, a velocity, a size for collisions and flags for how it takes part. Hold them in <see cref="Engine.Objects"/>.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Class WorldObject

    ''' <summary>Links this object to your own description of it (what picture and size it has); passed to the size and pixel methods.</summary>
    Public GenericId As UInteger
    ''' <summary>Position in tile/world space.</summary>
    Public Pos As Vf2d
    ''' <summary>Velocity in tile/world space (set by <see cref="Walk"/> and <see cref="Strafe"/>).</summary>
    Public Vel As Vf2d
    ''' <summary>Speed of the object.</summary>
    Public Speed As Single
    ''' <summary>Direction the object faces, in radians.</summary>
    Public Heading As Single
    ''' <summary>Collision radius.</summary>
    Public Radius As Single = 0.5F
    ''' <summary>Is it drawn?</summary>
    Public Visible As Boolean = True
    ''' <summary>A flag for your program: the object is to be removed from the world. The engine does not act on it.</summary>
    Public Remove As Boolean
    ''' <summary>Does it collide with walls?</summary>
    Public CollideWithScenery As Boolean = True
    ''' <summary>Tell <see cref="Engine.HandleObjectVsScenery"/> about wall collisions?</summary>
    Public NotifySceneryCollision As Boolean
    ''' <summary>Does it collide with other objects (that also collide with objects)?</summary>
    Public CollideWithObjects As Boolean
    ''' <summary>Tell <see cref="Engine.HandleObjectVsObject"/> about object collisions?</summary>
    Public NotifyObjectCollision As Boolean
    ''' <summary>Can another object push this one?</summary>
    Public CanBeMoved As Boolean = True
    ''' <summary>Does physics and collision apply?</summary>
    Public IsActive As Boolean = True

    ''' <summary>Move along the heading at this speed.</summary>
    Public Sub Walk(walkSpeed As Single)
      Speed = walkSpeed
      Vel = New Vf2d(CSng(Math.Cos(Heading)), CSng(Math.Sin(Heading))) * Speed
    End Sub

    ''' <summary>Move sideways to the heading at this speed.</summary>
    Public Sub Strafe(strafeSpeed As Single)
      Speed = strafeSpeed
      Vel = New Vf2d(CSng(Math.Cos(Heading)), CSng(Math.Sin(Heading))).Perp() * Speed
    End Sub

    ''' <summary>Change the heading by this many radians (kept between -pi and pi).</summary>
    Public Sub Turn(turnSpeed As Single)
      Heading += turnSpeed
      If Heading < -3.14159F Then Heading += 2.0F * 3.14159F
      If Heading > 3.14159F Then Heading -= 2.0F * 3.14159F
    End Sub

    ''' <summary>Stand still.</summary>
    Public Sub [Stop]()
      Speed = 0.0F
      Vel = New Vf2d(0.0F, 0.0F)
    End Sub

  End Class

  ''' <summary>The renderer and physics of a ray cast world. Inherit from it and implement the MustOverride methods.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public MustInherit Class Engine
    Inherits PgeExtension

    ''' <summary>Which side of a cell a point is on.</summary>
    Public Enum CellSide
      North
      East
      South
      West
      Top
      Bottom
    End Enum

    ''' <summary>All the objects in the world, by any id you like (not the same as <see cref="WorldObject.GenericId"/>).</summary>
    Public ReadOnly Objects As New Dictionary(Of UInteger, WorldObject)

    ' Everything known about where a ray hit a tile
    Private Structure TileHit
      Public TilePos As Vi2d
      Public HitPos As Vf2d
      Public Length As Single
      Public SampleX As Single
      Public Side As CellSide
    End Structure

    Private ReadOnly m_screenSize As Vi2d
    Private ReadOnly m_floatScreenSize As Vf2d
    Private ReadOnly m_fieldOfView As Single
    Private ReadOnly m_depthBuffer() As Single
    Private m_cameraPos As New Vf2d(5.0F, 5.0F)
    Private m_cameraHeading As Single

    ''' <param name="screenWidth">The width in pixels of the area drawn; normally the engine's ScreenWidth.</param>
    ''' <param name="screenHeight">The height in pixels of the area drawn.</param>
    ''' <param name="fov">The field of view, in radians.</param>
    Public Sub New(screenWidth As Integer, screenHeight As Integer, fov As Single)
      MyBase.New()
      m_screenSize = New Vi2d(screenWidth, screenHeight)
      m_floatScreenSize = New Vf2d(CSng(screenWidth), CSng(screenHeight))
      m_fieldOfView = fov
      ReDim m_depthBuffer(screenWidth * screenHeight - 1)
    End Sub

    ''' <summary>The color of a point of the scenery: a wall (north, east, south or west side of the tile) or the floor (Bottom) or ceiling (Top). The sample is 0 to 1 across the surface.</summary>
    ''' <remarks>For the row of the horizon, where the floor and ceiling are infinitely far, the tile is arbitrary: make sure this cannot fail on a tile outside your map.</remarks>
    Protected MustOverride Function SelectSceneryPixel(tileX As Integer, tileY As Integer, side As CellSide, sampleX As Single, sampleY As Single, distance As Single) As Pixel

    ''' <summary>True if the cell holding this point is solid (a wall). Called for cells outside the map too.</summary>
    Protected MustOverride Function IsLocationSolid(tileX As Single, tileY As Single) As Boolean

    ''' <summary>The width of this kind of object in cells.</summary>
    Protected MustOverride Function GetObjectWidth(id As UInteger) As Single

    ''' <summary>The height of this kind of object in cells.</summary>
    Protected MustOverride Function GetObjectHeight(id As UInteger) As Single

    ''' <summary>The color of a point of an object's picture (0 to 1 across and down), seen from this angle (radians, from the object's front). An alpha below 255 leaves the pixel out.</summary>
    Protected MustOverride Function SelectObjectPixel(id As UInteger, sampleX As Single, sampleY As Single, distance As Single, angle As Single) As Pixel

    ''' <summary>Optional: called when an object that has <see cref="WorldObject.NotifySceneryCollision"/> is pushed out of a wall. The offsets say where on the cell the contact is.</summary>
    Protected Overridable Sub HandleObjectVsScenery(obj As WorldObject, tileX As Integer, tileY As Integer, side As CellSide, offsetX As Single, offsetY As Single)
    End Sub

    ''' <summary>Optional: called when an object that has <see cref="WorldObject.NotifyObjectCollision"/> overlaps another.</summary>
    Protected Overridable Sub HandleObjectVsObject(object1 As WorldObject, object2 As WorldObject)
    End Sub

    ''' <summary>Where the camera is (in cells) and which way it faces (radians). Usually the player's position and heading.</summary>
    Public Sub SetCamera(pos As Vf2d, heading As Single)
      m_cameraPos = pos
      m_cameraHeading = heading
    End Sub

    ' A float to int conversion that does not throw for infinity or NaN
    Private Shared Function ToInt(value As Single) As Integer
      If Single.IsNaN(value) Then Return 0
      If value >= 2147483000.0F Then Return 2147483000
      If value <= -2147483000.0F Then Return -2147483000
      Return CInt(Math.Truncate(value))
    End Function

    ''' <summary>Moves the objects by their velocity and keeps them out of walls (and out of each other, where they collide with objects).</summary>
    Public Overridable Sub Update(elapsedTime As Single)
      ' A snapshot, so the handlers can add or remove objects
      For Each obj In Objects.Values.ToArray()
        If Not obj.IsActive Then Continue For

        Dim steps = 1
        Dim delta = elapsedTime
        Dim totalTravel = (obj.Vel * elapsedTime).Mag2()
        Dim totalRadius = obj.Radius * obj.Radius

        ' A fast object is moved in steps no longer than its radius, so it cannot jump through a wall
        If totalTravel >= totalRadius Then
          Dim stepCount = CSng(Math.Ceiling(totalTravel / totalRadius))
          steps = ToInt(stepCount)
          delta = elapsedTime / stepCount
        End If

        For [step] = 0 To steps - 1
          ' Where the object is trying to be
          Dim potential = obj.Pos + obj.Vel * delta

          If obj.CollideWithObjects Then
            For Each target In Objects.Values.ToArray()
              If Not target.CollideWithObjects Then Continue For
              If target Is obj Then Continue For

              If (target.Pos - obj.Pos).Mag2() <= (target.Radius + obj.Radius) * (target.Radius + obj.Radius) Then
                ' They overlap: the object gives way to the target
                Dim distance = (target.Pos - obj.Pos).Mag()
                Dim overlap = 1.0F * (distance - obj.Radius - target.Radius)

                potential -= (obj.Pos - target.Pos) / distance * overlap

                If target.CanBeMoved Then target.Pos += (obj.Pos - target.Pos) / distance * overlap

                If obj.NotifyObjectCollision Then HandleObjectVsObject(obj, target)
              End If
            Next
          End If

          If obj.CollideWithScenery Then
            ' The cells to test: a region around where it is and where it is going, for diagonal and corner collisions
            Dim currentCell As New Vi2d(ToInt(obj.Pos.x), ToInt(obj.Pos.y))
            Dim targetCell As New Vi2d(ToInt(potential.x), ToInt(potential.y))
            Dim areaTLx = Math.Min(currentCell.x, targetCell.x) - 1
            Dim areaTLy = Math.Min(currentCell.y, targetCell.y) - 1
            Dim areaBRx = Math.Max(currentCell.x, targetCell.x) + 1
            Dim areaBRy = Math.Max(currentCell.y, targetCell.y) + 1

            For cy = areaTLy To areaBRy
              For cx = areaTLx To areaBRx
                If IsLocationSolid(cx + 0.5F, cy + 0.5F) Then
                  ' The nearest point of the cell's rectangle to the future position; the distance to it says whether they touch
                  Dim nearest As New Vf2d(Math.Max(CSng(cx), Math.Min(potential.x, CSng(cx + 1))), Math.Max(CSng(cy), Math.Min(potential.y, CSng(cy + 1))))

                  Dim rayToNearest = nearest - potential
                  Dim overlap = obj.Radius - rayToNearest.Mag()
                  If Single.IsNaN(overlap) Then overlap = 0.0F

                  ' A positive overlap is a collision: move back by it, then test the other cells with the new position
                  If overlap > 0.0F Then
                    potential = potential - rayToNearest.Norm() * overlap

                    If obj.NotifySceneryCollision Then
                      Dim side = CellSide.Bottom
                      If nearest.x = CSng(cx) Then side = CellSide.West
                      If nearest.x = CSng(cx + 1) Then side = CellSide.East
                      If nearest.y = CSng(cy) Then side = CellSide.North
                      If nearest.y = CSng(cy + 1) Then side = CellSide.South

                      HandleObjectVsScenery(obj, cx, cy, side, nearest.x - CSng(cx), nearest.y - CSng(cy))
                    End If
                  End If
                End If
              Next
            Next
          End If

          obj.Pos = potential
        Next
      Next
    End Sub

    ''' <summary>Draws the world as seen from the camera, and the objects in it. The screen is not cleared first.</summary>
    Public Sub Render()
      Dim width = m_screenSize.x
      Dim height = m_screenSize.y
      Dim fh = m_floatScreenSize.y

      For i = 0 To m_depthBuffer.Length - 1
        m_depthBuffer(i) = Single.PositiveInfinity
      Next

      ' For each column on screen, a ray from the camera into the world
      For x = 0 To width - 1
        Dim rayAngle = (m_cameraHeading - m_fieldOfView / 2.0F) + (CSng(x) / m_floatScreenSize.x) * m_fieldOfView
        Dim rayDirection As New Vf2d(CSng(Math.Cos(rayAngle)), CSng(Math.Sin(rayAngle)))

        Dim hit = New TileHit
        ' Hitting nothing draws to the middle of the screen (far, far away)
        Dim rayLength = Single.PositiveInfinity

        If CastRayDda(m_cameraPos, rayDirection, hit) Then
          Dim ray = hit.HitPos - m_cameraPos
          ' The length is the pseudo-depth; the cosine takes out the fisheye
          rayLength = ray.Mag() * CSng(Math.Cos(rayAngle - m_cameraHeading))
        End If

        ' Where the column changes from ceiling to wall to floor
        Dim ceiling = (fh / 2.0F) - (fh / rayLength)
        Dim floor = fh - ceiling
        Dim wallHeight = floor - ceiling
        Dim ceilingRow = ToInt(ceiling)
        Dim floorRow = ToInt(floor)
        Dim cosCorrection = CSng(Math.Cos(rayAngle - m_cameraHeading))

        For y = 0 To height - 1
          If y <= ceilingRow OrElse y > floorRow Then
            ' Floors and ceilings are not ray cast: a plane is projected (as in Mode 7)
            Dim planeZ As Single
            If y <= ceilingRow Then
              planeZ = (fh / 2.0F) / ((fh / 2.0F) - CSng(y))
            Else
              planeZ = (fh / 2.0F) / (CSng(y) - (fh / 2.0F))
            End If

            ' The point of the plane at that depth, again with the cosine to remove the fisheye
            Dim planePoint = m_cameraPos + rayDirection * planeZ * 2.0F / cosCorrection

            Dim tileX = ToInt(planePoint.x)
            Dim tileY = ToInt(planePoint.y)
            Dim sampleX = planePoint.x - tileX
            Dim sampleY = planePoint.y - tileY

            Dim pixel = SelectSceneryPixel(tileX, tileY, If(y <= ceilingRow, CellSide.Top, CellSide.Bottom), sampleX, sampleY, planeZ)
            Pge.Draw(x, y, pixel)
          Else
            ' A wall: the horizontal sample comes from the hit, the vertical one from the wall's height on screen
            Dim sampleY = (CSng(y) - ceiling) / wallHeight
            Dim pixel = SelectSceneryPixel(hit.TilePos.x, hit.TilePos.y, hit.Side, hit.SampleX, sampleY, rayLength)
            DepthDraw(x, y, rayLength, pixel)
          End If
        Next
      Next

      ' The scenery is drawn and the depth buffer filled: now the objects. With only see-through or solid pixels they need no sorting.
      For Each obj In Objects.Values.ToArray()
        ' Not drawn: useful for effects, and for not drawing the player at the camera
        If Not obj.Visible Then Continue For

        Dim toObject = obj.Pos - m_cameraPos
        Dim distanceToObject = toObject.Mag()

        ' Is the object's center in the field of view?
        Dim objectAngle = CSng(Math.Atan2(toObject.y, toObject.x)) - m_cameraHeading
        If objectAngle < -3.14159F Then objectAngle += 2.0F * 3.14159F
        If objectAngle > 3.14159F Then objectAngle -= 2.0F * 3.14159F

        ' ...with a bias for distance, so centers can be off screen
        Dim inFov = Math.Abs(objectAngle) < (m_fieldOfView + (1.0F / distanceToObject)) / 2.0F

        ' In view, and not too close to the camera
        If inFov AndAlso toObject.Mag() >= 0.5F Then
          ' Its place on the floor: across from its angle to the heading, down from its distance
          Dim floorPoint As New Vf2d(
            (0.5F * (objectAngle / (m_fieldOfView * 0.5F)) + 0.5F) * m_floatScreenSize.x,
            (fh / 2.0F) + (fh / distanceToObject) / CSng(Math.Cos(objectAngle / 2.0F)))

          ' Its size in cells, scaled to world space keeping its proportions, then projected
          Dim objectSize As New Vf2d(GetObjectWidth(obj.GenericId), GetObjectHeight(obj.GenericId))
          objectSize *= 2.0F * fh
          objectSize /= distanceToObject

          ' The middle of the object's base is its place in the world
          Dim topLeft As New Vf2d(floorPoint.x - objectSize.x / 2.0F, floorPoint.y - objectSize.y)

          Dim niceAngle = m_cameraHeading - obj.Heading + 3.14159F / 4.0F
          If niceAngle < 0.0F Then niceAngle += 2.0F * 3.14159F
          If niceAngle > 2.0F * 3.14159F Then niceAngle -= 2.0F * 3.14159F

          Dim oy = 0.0F
          While oy < objectSize.y
            Dim ox = 0.0F
            While ox < objectSize.x
              Dim p = SelectObjectPixel(obj.GenericId, ox / objectSize.x, oy / objectSize.y, distanceToObject, niceAngle)

              Dim ax = ToInt(topLeft.x + ox)
              Dim ay = ToInt(topLeft.y + oy)

              ' On screen (not outside the depth buffer) and not see-through
              If ax >= 0 AndAlso ax < width AndAlso ay >= 0 AndAlso ay < height AndAlso p.A = 255 Then
                DepthDraw(ax, ay, distanceToObject, p)
              End If
              ox += 1.0F
            End While
            oy += 1.0F
          End While
        End If
      Next
    End Sub

    ' Draws a pixel if it is nearer than what is there
    Private Sub DepthDraw(x As Integer, y As Integer, z As Single, p As Pixel)
      Dim index = y * m_screenSize.x + x
      If z <= m_depthBuffer(index) Then
        Pge.Draw(x, y, p)
        m_depthBuffer(index) = z
      End If
    End Sub

    ' Casts a ray through the tile map and says what it hits first
    Private Function CastRayDda(origin As Vf2d, direction As Vf2d, ByRef hit As TileHit) As Boolean
      Dim rayDelta As New Vf2d(
        CSng(Math.Sqrt(1 + (direction.y / direction.x) * (direction.y / direction.x))),
        CSng(Math.Sqrt(1 + (direction.x / direction.y) * (direction.x / direction.y))))

      Dim mapX = ToInt(origin.x)
      Dim mapY = ToInt(origin.y)
      Dim sideDistance As Vf2d
      Dim stepX As Integer
      Dim stepY As Integer

      If direction.x < 0 Then
        stepX = -1
        sideDistance.x = (origin.x - CSng(mapX)) * rayDelta.x
      Else
        stepX = 1
        sideDistance.x = (CSng(mapX) + 1.0F - origin.x) * rayDelta.x
      End If

      If direction.y < 0 Then
        stepY = -1
        sideDistance.y = (origin.y - CSng(mapY)) * rayDelta.y
      Else
        stepY = 1
        sideDistance.y = (CSng(mapY) + 1.0F - origin.y) * rayDelta.y
      End If

      Dim intersection As Vf2d
      Dim maxDistance = 100.0F
      Dim distance = 0.0F
      Dim found = False
      While Not found AndAlso distance < maxDistance
        If sideDistance.x < sideDistance.y Then
          sideDistance.x += rayDelta.x
          mapX += stepX
        Else
          sideDistance.y += rayDelta.y
          mapY += stepY
        End If

        Dim rayDist As New Vf2d(CSng(mapX) - origin.x, CSng(mapY) - origin.y)
        distance = rayDist.Mag()

        If IsLocationSolid(CSng(mapX), CSng(mapY)) Then
          found = True
          hit.TilePos = New Vi2d(mapX, mapY)

          ' Where exactly it hit, and which side
          Dim m = direction.y / direction.x

          If origin.y <= mapY Then
            ' From above
            If origin.x <= mapX Then
              hit.Side = CellSide.West
              intersection.y = m * (mapX - origin.x) + origin.y
              intersection.x = CSng(mapX)
              hit.SampleX = intersection.y - CSng(Math.Floor(intersection.y))
            ElseIf origin.x >= (mapX + 1) Then
              hit.Side = CellSide.East
              intersection.y = m * ((mapX + 1) - origin.x) + origin.y
              intersection.x = CSng(mapX + 1)
              hit.SampleX = intersection.y - CSng(Math.Floor(intersection.y))
            Else
              hit.Side = CellSide.North
              intersection.y = CSng(mapY)
              intersection.x = (mapY - origin.y) / m + origin.x
              hit.SampleX = intersection.x - CSng(Math.Floor(intersection.x))
            End If

            If intersection.y < mapY Then
              hit.Side = CellSide.North
              intersection.y = CSng(mapY)
              intersection.x = (mapY - origin.y) / m + origin.x
              hit.SampleX = intersection.x - CSng(Math.Floor(intersection.x))
            End If
          ElseIf origin.y >= mapY + 1 Then
            ' From below
            If origin.x <= mapX Then
              hit.Side = CellSide.West
              intersection.y = m * (mapX - origin.x) + origin.y
              intersection.x = CSng(mapX)
              hit.SampleX = intersection.y - CSng(Math.Floor(intersection.y))
            ElseIf origin.x >= (mapX + 1) Then
              hit.Side = CellSide.East
              intersection.y = m * ((mapX + 1) - origin.x) + origin.y
              intersection.x = CSng(mapX + 1)
              hit.SampleX = intersection.y - CSng(Math.Floor(intersection.y))
            Else
              hit.Side = CellSide.South
              intersection.y = CSng(mapY + 1)
              intersection.x = ((mapY + 1) - origin.y) / m + origin.x
              hit.SampleX = intersection.x - CSng(Math.Floor(intersection.x))
            End If

            If intersection.y > (mapY + 1) Then
              hit.Side = CellSide.South
              intersection.y = CSng(mapY + 1)
              intersection.x = ((mapY + 1) - origin.y) / m + origin.x
              hit.SampleX = intersection.x - CSng(Math.Floor(intersection.x))
            End If
          Else
            ' Level with the tile
            If origin.x <= mapX Then
              hit.Side = CellSide.West
              intersection.y = m * (mapX - origin.x) + origin.y
              intersection.x = CSng(mapX)
              hit.SampleX = intersection.y - CSng(Math.Floor(intersection.y))
            ElseIf origin.x >= (mapX + 1) Then
              hit.Side = CellSide.East
              intersection.y = m * ((mapX + 1) - origin.x) + origin.y
              intersection.x = CSng(mapX + 1)
              hit.SampleX = intersection.y - CSng(Math.Floor(intersection.y))
            End If
          End If

          hit.HitPos = intersection
        End If
      End While

      Return found
    End Function

  End Class

End Namespace
