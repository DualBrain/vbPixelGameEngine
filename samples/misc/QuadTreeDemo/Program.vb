Imports VbPixelGameEngine

' QuadTree: a few thousand small squares drift about, and the question "which of them are inside this rectangle?" is asked of a tree
' and, for comparison, of a plain loop over all of them. The square around the mouse is the search area; what it finds is lit up.
'
'   Mouse wheel   size of the search area      T        show the tree's answer or the loop's
'   Up / Down     1000 more / fewer squares   Escape   quit

Friend Module Program

  Sub Main()
    Dim game As New QuadTreeDemo
    If game.Construct(480, 270, 2, 2) Then
      game.Start()
    End If
  End Sub

End Module

Friend NotInheritable Class QuadTreeDemo
  Inherits PixelGameEngine

  Private NotInheritable Class Mover
    Public Pos As Vf2d
    Public Vel As Vf2d
    Public Size As Single
    Public Entry As QuadTree(Of Mover).Entry
  End Class

  Private ReadOnly m_movers As New List(Of Mover)
  Private ReadOnly m_rng As New Random(7)
  Private m_tree As QuadTree(Of Mover)
  Private m_probe As Single = 40.0F
  Private m_useTree As Boolean = True
  Private m_treeMs As Double
  Private m_loopMs As Double

  Public Sub New()
    AppName = "QuadTree"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    m_tree = New QuadTree(Of Mover)(Area(0, 0, ScreenWidth, ScreenHeight))
    AddMovers(2000)
    Return True
  End Function

  Private Shared Function Area(x As Single, y As Single, w As Single, h As Single) As Geometry2D.Rect
    Return New Geometry2D.Rect(New Vf2d(x, y), New Vf2d(w, h))
  End Function

  Private Sub AddMovers(count As Integer)
    For i = 1 To count
      Dim m As New Mover With {
        .Pos = New Vf2d(CSng(m_rng.NextDouble() * ScreenWidth), CSng(m_rng.NextDouble() * ScreenHeight)),
        .Vel = New Vf2d(CSng(m_rng.NextDouble() * 40 - 20), CSng(m_rng.NextDouble() * 40 - 20)),
        .Size = CSng(1 + m_rng.NextDouble() * 3)}
      m.Entry = m_tree.Insert(m, Area(m.Pos.x, m.Pos.y, m.Size, m.Size))
      m_movers.Add(m)
    Next
  End Sub

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False
    If GetKey(Key.T).Pressed Then m_useTree = Not m_useTree
    If GetKey(Key.UP).Pressed Then AddMovers(1000)
    If GetKey(Key.DOWN).Pressed AndAlso m_movers.Count >= 1000 Then
      For i = 1 To 1000
        Dim last = m_movers(m_movers.Count - 1)
        m_tree.Remove(last.Entry)
        m_movers.RemoveAt(m_movers.Count - 1)
      Next
    End If
    m_probe = Math.Max(8.0F, Math.Min(240.0F, m_probe + GetMouseWheel / 120.0F * 8.0F))

    ' Move everything, bouncing off the edges, and tell the tree
    For Each m In m_movers
      m.Pos = m.Pos + m.Vel * elapsedTime
      If m.Pos.x < 0 OrElse m.Pos.x + m.Size > ScreenWidth Then m.Vel = New Vf2d(-m.Vel.x, m.Vel.y) : m.Pos = New Vf2d(Math.Max(0, Math.Min(ScreenWidth - m.Size, m.Pos.x)), m.Pos.y)
      If m.Pos.y < 0 OrElse m.Pos.y + m.Size > ScreenHeight Then m.Vel = New Vf2d(m.Vel.x, -m.Vel.y) : m.Pos = New Vf2d(m.Pos.x, Math.Max(0, Math.Min(ScreenHeight - m.Size, m.Pos.y)))
      m_tree.Relocate(m.Entry, Area(m.Pos.x, m.Pos.y, m.Size, m.Size))
    Next

    Dim probe = Area(GetMouseX() - m_probe / 2, GetMouseY() - m_probe / 2, m_probe, m_probe)
    Dim hit As New HashSet(Of Mover)

    ' Time both ways over a number of repeats so the difference shows
    Dim sw = Stopwatch.StartNew()
    Dim found As New List(Of QuadTree(Of Mover).Entry)
    For r = 1 To 20
      found.Clear()
      m_tree.Search(probe, found)
    Next
    m_treeMs = sw.Elapsed.TotalMilliseconds / 20.0
    sw.Restart()
    Dim count = 0
    For r = 1 To 20
      count = 0
      For Each m In m_movers
        If Geometry2D.Overlaps(probe, Area(m.Pos.x, m.Pos.y, m.Size, m.Size)) Then count += 1
      Next
    Next
    m_loopMs = sw.Elapsed.TotalMilliseconds / 20.0

    If m_useTree Then
      For Each e In found
        hit.Add(e.Item)
      Next
    Else
      For Each m In m_movers
        If Geometry2D.Overlaps(probe, Area(m.Pos.x, m.Pos.y, m.Size, m.Size)) Then hit.Add(m)
      Next
    End If

    Clear(New Pixel(16, 18, 34))
    For Each m In m_movers
      FillRect(New Vi2d(CInt(m.Pos.x), CInt(m.Pos.y)), New Vi2d(CInt(Math.Ceiling(m.Size)), CInt(Math.Ceiling(m.Size))), If(hit.Contains(m), Presets.Yellow, New Pixel(90, 110, 160)))
    Next
    DrawRect(New Vi2d(CInt(probe.Pos.x), CInt(probe.Pos.y)), New Vi2d(CInt(probe.Size.x), CInt(probe.Size.y)), Presets.White)

    DrawString(New Vi2d(4, 4), m_movers.Count.ToString() & " squares, " & hit.Count.ToString() & " in the area (" & count.ToString() & " by the loop)", Presets.White)
    DrawString(New Vi2d(4, 14), "tree " & m_treeMs.ToString("0.000") & " ms   loop " & m_loopMs.ToString("0.000") & " ms   (T: show " & If(m_useTree, "tree", "loop") & " result)", Presets.White)
    Return True
  End Function

End Class
