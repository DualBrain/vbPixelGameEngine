Imports VbPixelGameEngine
Imports VbPixelGameEngine.Rcw

' RayCastWorld: a first person view of a tile map, drawn by ray casting. The program only describes the world (which cells are walls, what a wall,
' floor or object looks like at a point) and the extension draws it. Everything here is drawn by functions, no picture files.
'
'   W / S or Up / Down   walk            A / D       sidestep
'   Left / Right         turn            Escape      quit
' The barrels are objects that collide with the walls and with each other, and the player can push them around.

Friend Module Program

  Sub Main()
    Dim game As New RayCastDemo
    If game.Construct(320, 180, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

' The world and how to draw it
Friend NotInheritable Class DemoWorld
  Inherits Engine

  Public Const MapWidth As Integer = 16
  Public Const MapHeight As Integer = 16

  Private Shared ReadOnly Map As String =
    "################" &
    "#..............#" &
    "#..####....###.#" &
    "#..#.......#...#" &
    "#..#..........##" &
    "#..............#" &
    "#.....##.......#" &
    "#.....##...#...#" &
    "#..........#...#" &
    "#.###......#...#" &
    "#...#..........#" &
    "#...#...####...#" &
    "#..............#" &
    "#..##..........#" &
    "#..............#" &
    "################"

  Public Sub New(width As Integer, height As Integer)
    MyBase.New(width, height, CSng(Math.PI / 3.0))
  End Sub

  Protected Overrides Function IsLocationSolid(tileX As Single, tileY As Single) As Boolean
    Dim x = CInt(Math.Floor(tileX))
    Dim y = CInt(Math.Floor(tileY))
    ' Outside the map is solid too
    If x < 0 OrElse y < 0 OrElse x >= MapWidth OrElse y >= MapHeight Then Return True
    Return Map(y * MapWidth + x) = "#"c
  End Function

  Protected Overrides Function SelectSceneryPixel(tileX As Integer, tileY As Integer, side As CellSide, sampleX As Single, sampleY As Single, distance As Single) As Pixel
    Dim shade = CSng(Math.Max(0.15, Math.Min(1.0, 1.0 - distance / 14.0)))
    Select Case side
      Case CellSide.Top
        Dim c = If(((tileX + tileY) And 1) = 0, 60, 80)
        Return New Pixel(CByte(c * shade), CByte(c * shade), CByte((c + 40) * shade))
      Case CellSide.Bottom
        Dim checker = ((CInt(Math.Floor(sampleX * 2)) + CInt(Math.Floor(sampleY * 2)) + tileX + tileY) And 1) = 0
        Dim c = If(checker, 110, 80)
        Return New Pixel(CByte(c * shade), CByte(c * 0.8 * shade), CByte(c * 0.6 * shade))
      Case Else
        ' Brick: rows of bricks, each row shifted by half a brick; the east and west walls a little darker
        Dim row = CInt(Math.Floor(sampleY * 8))
        Dim col = CInt(Math.Floor((sampleX * 4) + If((row And 1) = 0, 0.0, 0.5)))
        Dim mortar = (sampleY * 8 - row) < 0.12 OrElse ((sampleX * 4 + If((row And 1) = 0, 0.0, 0.5)) Mod 1.0) < 0.06
        Dim baseShade = If(side = CellSide.East OrElse side = CellSide.West, 0.75, 1.0)
        If mortar Then Return New Pixel(CByte(150 * shade * baseShade), CByte(150 * shade * baseShade), CByte(140 * shade * baseShade))
        Dim variation = 0.85 + 0.15 * ((col * 7 + row * 13 + tileX * 3 + tileY * 5) Mod 5) / 4.0
        Return New Pixel(CByte(Math.Min(255, 190 * variation * shade * baseShade)), CByte(70 * variation * shade * baseShade), CByte(50 * variation * shade * baseShade))
    End Select
  End Function

  Protected Overrides Function GetObjectWidth(id As UInteger) As Single
    Return 0.5F
  End Function

  Protected Overrides Function GetObjectHeight(id As UInteger) As Single
    Return 0.7F
  End Function

  ' A barrel: a rounded body with two hoops; outside it, see-through
  Protected Overrides Function SelectObjectPixel(id As UInteger, sampleX As Single, sampleY As Single, distance As Single, angle As Single) As Pixel
    Dim dx = (sampleX - 0.5F) * 2.0F
    If sampleY < 0.05F OrElse sampleY > 0.97F Then Return New Pixel(0, 0, 0, 0)
    If Math.Abs(dx) > 0.92F Then Return New Pixel(0, 0, 0, 0)
    Dim shade = CSng(Math.Max(0.2, Math.Min(1.0, 1.0 - distance / 14.0))) * (1.0F - 0.4F * Math.Abs(dx))
    Dim hoop = (sampleY > 0.2F AndAlso sampleY < 0.27F) OrElse (sampleY > 0.72F AndAlso sampleY < 0.79F)
    If hoop Then Return New Pixel(CByte(170 * shade), CByte(170 * shade), CByte(180 * shade))
    Dim stave = (CInt(Math.Floor((dx + 1.0F) * 5.0F)) And 1) = 0
    Dim c = If(stave, 150, 125)
    Return New Pixel(CByte(c * shade), CByte(c * 0.6 * shade), CByte(c * 0.25 * shade))
  End Function

End Class

Friend Class RayCastDemo
  Inherits PixelGameEngine

  Private m_world As DemoWorld
  Private m_player As WorldObject

  Protected Overrides Function OnUserCreate() As Boolean
    AppName = "RayCastWorld Demo"
    m_world = New DemoWorld(ScreenWidth, ScreenHeight)

    ' The player: collides with scenery and with objects, and is not drawn
    m_player = New WorldObject With {.Pos = New Vf2d(2.5F, 2.0F), .Radius = 0.3F, .Visible = False, .CollideWithObjects = True, .CanBeMoved = False}
    m_world.Objects.Add(0UI, m_player)

    ' Barrels to push around
    Dim spots = {New Vf2d(5.5F, 3.5F), New Vf2d(8.0F, 5.0F), New Vf2d(4.0F, 7.5F), New Vf2d(12.5F, 4.5F), New Vf2d(7.0F, 11.0F), New Vf2d(13.0F, 12.0F), New Vf2d(10.0F, 8.0F)}
    For i = 0 To spots.Length - 1
      m_world.Objects.Add(CUInt(i + 1), New WorldObject With {.Pos = spots(i), .Radius = 0.25F, .CollideWithObjects = True})
    Next
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False

    If GetKey(Key.LEFT).Held Then m_player.Turn(-2.0F * elapsedTime)
    If GetKey(Key.RIGHT).Held Then m_player.Turn(2.0F * elapsedTime)

    m_player.Stop()
    If GetKey(Key.W).Held OrElse GetKey(Key.UP).Held Then m_player.Walk(3.0F)
    If GetKey(Key.S).Held OrElse GetKey(Key.DOWN).Held Then m_player.Walk(-3.0F)
    If GetKey(Key.A).Held Then m_player.Strafe(-3.0F)
    If GetKey(Key.D).Held Then m_player.Strafe(3.0F)

    m_world.Update(elapsedTime)
    m_world.SetCamera(m_player.Pos, m_player.Heading)

    Clear(Presets.Black)
    m_world.Render()
    DrawString(New Vi2d(4, 4), "WASD walk, arrows turn", Presets.White)
    Return True
  End Function

End Class
