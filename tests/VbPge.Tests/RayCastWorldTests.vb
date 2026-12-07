Imports VbPixelGameEngine
Imports VbPixelGameEngine.Rcw
Imports VbPge.Tests.Harness

' RayCastWorld: the renderer's walls, floors, ceilings and objects, and the physics of Update.
Friend Module RayCastWorldTests

  ' An 8 x 8 room: walls around the edge, empty inside. Each wall side, the floor and the ceiling have a color of their own.
  Private NotInheritable Class RoomWorld
    Inherits Engine

    Public SceneryCollisions As New List(Of String)
    Public ObjectCollisions As Integer
    Public ObjectPixel As Pixel = New Pixel(0, 255, 0)

    Public Sub New()
      MyBase.New(64, 48, CSng(Math.PI / 2.0))
    End Sub

    Protected Overrides Function IsLocationSolid(tileX As Single, tileY As Single) As Boolean
      Dim x = CInt(Math.Floor(tileX))
      Dim y = CInt(Math.Floor(tileY))
      Return x <= 0 OrElse y <= 0 OrElse x >= 7 OrElse y >= 7
    End Function

    Protected Overrides Function SelectSceneryPixel(tileX As Integer, tileY As Integer, side As CellSide, sampleX As Single, sampleY As Single, distance As Single) As Pixel
      Select Case side
        Case CellSide.North : Return New Pixel(255, 0, 0)
        Case CellSide.East : Return New Pixel(0, 0, 255)
        Case CellSide.South : Return New Pixel(255, 255, 0)
        Case CellSide.West : Return New Pixel(255, 0, 255)
        Case CellSide.Top : Return New Pixel(0, 255, 255)
        Case Else : Return New Pixel(100, 100, 100)
      End Select
    End Function

    Protected Overrides Function GetObjectWidth(id As UInteger) As Single
      Return 0.5F
    End Function

    Protected Overrides Function GetObjectHeight(id As UInteger) As Single
      Return 0.5F
    End Function

    ' The right half of an object is see-through
    Protected Overrides Function SelectObjectPixel(id As UInteger, sampleX As Single, sampleY As Single, distance As Single, angle As Single) As Pixel
      If sampleX > 0.5F Then Return New Pixel(0, 0, 0, 0)
      Return ObjectPixel
    End Function

    Protected Overrides Sub HandleObjectVsScenery(obj As WorldObject, tileX As Integer, tileY As Integer, side As CellSide, offsetX As Single, offsetY As Single)
      SceneryCollisions.Add($"{tileX},{tileY},{side}")
    End Sub

    Protected Overrides Sub HandleObjectVsObject(object1 As WorldObject, object2 As WorldObject)
      ObjectCollisions += 1
    End Sub
  End Class

  Private Function Draw(world As RoomWorld, pos As Vf2d, heading As Single) As Sprite
    world.SetCamera(pos, heading)
    Return RunHeadless(64, 48, Sub(g, n)
                                 g.Clear(Presets.Black)
                                 world.Render()
                               End Sub)
  End Function

  Private Function Same(p As Pixel, r As Integer, g As Integer, b As Integer) As Boolean
    Return p.R = r AndAlso p.G = g AndAlso p.B = b
  End Function

  Public Sub Run()
    Dim world As New RoomWorld
    Dim pos As New Vf2d(3.5F, 4.5F)

    ' Facing east, the wall ahead is seen from its west side, with the ceiling above it and the floor below
    Dim east = Draw(world, pos, 0.0F)
    Check("the wall ahead, its ceiling and its floor are drawn", Same(east.GetPixel(32, 24), 255, 0, 255) AndAlso Same(east.GetPixel(32, 0), 0, 255, 255) AndAlso Same(east.GetPixel(32, 47), 100, 100, 100))

    ' Each way round the room shows the side of the wall that faces the camera
    Check("facing west the wall's east side is seen", Same(Draw(world, pos, CSng(Math.PI)).GetPixel(32, 24), 0, 0, 255))
    Check("facing south (increasing y) the wall's north side is seen", Same(Draw(world, pos, CSng(Math.PI / 2.0)).GetPixel(32, 24), 255, 0, 0))
    Check("facing north (decreasing y) the wall's south side is seen", Same(Draw(world, pos, CSng(-Math.PI / 2.0)).GetPixel(32, 24), 255,255, 0))

    ' A farther wall looks shorter: its top is lower on the screen
    Dim near = Draw(world, New Vf2d(5.5F, 4.5F), 0.0F)
    Dim far = Draw(world, New Vf2d(1.5F, 4.5F), 0.0F)
    Dim FirstWall = Function(s As Sprite) As Integer
                      For y = 0 To 47
                        If Same(s.GetPixel(32, y), 255, 0, 255) Then Return y
                      Next
                      Return -1
                    End Function
    Check("a nearer wall is taller than a farther one", FirstWall(near) < FirstWall(far) AndAlso FirstWall(near) >= 0)

    ' An object ahead is drawn in front of the wall; its transparent half is not drawn
    world.Objects.Add(1UI, New WorldObject With {.Pos = New Vf2d(5.5F, 4.5F)})
    Dim withObject = Draw(world, pos, 0.0F)
    Dim greenLeft = 0, greenRight = 0
    For y = 0 To 47
      For x = 0 To 63
        If Same(withObject.GetPixel(x, y), 0, 255, 0) Then
          If x < 32 Then greenLeft += 1 Else greenRight += 1
        End If
      Next
    Next
    Console.WriteLine("     object pixels: left of the middle {0}, right {1}", greenLeft, greenRight)
    Check("an object is drawn, and only where its picture is not see-through", greenLeft > 50 AndAlso greenRight < greenLeft / 8)

    ' An invisible one is not
    world.Objects(1UI).Visible = False
    Dim hidden = Draw(world, pos, 0.0F)
    Dim anyGreen = False
    For y = 0 To 47
      For x = 0 To 63
        If Same(hidden.GetPixel(x, y), 0, 255, 0) Then anyGreen = True
      Next
    Next
    Check("an invisible object is not drawn", Not anyGreen)
    world.Objects.Clear()

    ' Update keeps an object out of the wall, even when it moves farther than its radius in one go (here, 20 cells in one step)
    Dim runner As New WorldObject With {.Pos = New Vf2d(3.5F, 4.5F), .Radius = 0.3F, .NotifySceneryCollision = True}
    world.Objects.Add(2UI, runner)
    runner.Vel = New Vf2d(20.0F, 0.0F)
    world.Update(1.0F)
    Console.WriteLine("     runner at {0}", runner.Pos.Str())
    Check("a fast object does not pass through a wall", runner.Pos.x <= 7.0F - 0.3F + 0.01F AndAlso runner.Pos.x > 6.0F)
    Check("and the wall collision is reported", world.SceneryCollisions.Count > 0 AndAlso world.SceneryCollisions.Any(Function(s) s.EndsWith("West")))

    ' Walking is along the heading, strafing is across it, and turning wraps
    Dim walker As New WorldObject With {.Heading = CSng(Math.PI / 2.0)}
    walker.Walk(2.0F)
    Check("Walk moves along the heading", Math.Abs(walker.Vel.x) < 0.001F AndAlso Math.Abs(walker.Vel.y - 2.0F) < 0.001F)
    walker.Strafe(2.0F)
    Check("Strafe moves across it", Math.Abs(walker.Vel.x + 2.0F) < 0.001F AndAlso Math.Abs(walker.Vel.y) < 0.001F)
    walker.Heading = 3.0F
    walker.Turn(0.5F)
    Check("Turn wraps the heading into -pi..pi", walker.Heading < 0.0F AndAlso walker.Heading > -3.15F)
    walker.Stop()
    Check("Stop stops", walker.Vel.Mag() = 0.0F AndAlso walker.Speed = 0.0F)

    ' Objects that collide are pushed apart: the mover gives way and the target is moved if it can be
    world.Objects.Clear()
    Dim a As New WorldObject With {.Pos = New Vf2d(3.0F, 3.0F), .Radius = 0.4F, .CollideWithObjects = True, .NotifyObjectCollision = True}
    Dim b As New WorldObject With {.Pos = New Vf2d(3.5F, 3.0F), .Radius = 0.4F, .CollideWithObjects = True}
    world.Objects.Add(3UI, a)
    world.Objects.Add(4UI, b)
    world.Update(0.01F)
    Check("overlapping objects are pushed apart", (a.Pos - b.Pos).Mag() >= 0.79F)
    Check("and the collision is reported", world.ObjectCollisions > 0)

    ' A camera inside the map looking at nothing (the horizon row) does not fail
    Dim open As New OpenWorld
    open.SetCamera(New Vf2d(0.5F, 0.5F), 0.0F)
    Dim ok = True
    Try
      RunHeadless(64, 48, Sub(g, n) open.Render())
    Catch ex As Exception
      Console.WriteLine("     {0}", ex.Message)
      ok = False
    End Try
    Check("a world with no walls at all can be drawn (the horizon is infinitely far)", ok)
  End Sub

  ' Nothing is solid
  Private NotInheritable Class OpenWorld
    Inherits Engine

    Public Sub New()
      MyBase.New(64, 48, CSng(Math.PI / 2.0))
    End Sub

    Protected Overrides Function IsLocationSolid(tileX As Single, tileY As Single) As Boolean
      Return False
    End Function

    Protected Overrides Function SelectSceneryPixel(tileX As Integer, tileY As Integer, side As CellSide, sampleX As Single, sampleY As Single, distance As Single) As Pixel
      Return Presets.Grey
    End Function

    Protected Overrides Function GetObjectWidth(id As UInteger) As Single
      Return 1.0F
    End Function

    Protected Overrides Function GetObjectHeight(id As UInteger) As Single
      Return 1.0F
    End Function

    Protected Overrides Function SelectObjectPixel(id As UInteger, sampleX As Single, sampleY As Single, distance As Single, angle As Single) As Pixel
      Return Presets.White
    End Function
  End Class

End Module
