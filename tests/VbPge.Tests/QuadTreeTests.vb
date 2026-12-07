Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' QuadTree: every answer is compared with looking at all of the items one by one.
Friend Module QuadTreeTests

  Private Function Box(x As Single, y As Single, w As Single, h As Single) As Geometry2D.Rect
    Return New Geometry2D.Rect(New Vf2d(x, y), New Vf2d(w, h))
  End Function

  ' A rectangle of any size anywhere, in and around an area of 0, 0 to 1000, 1000: some tiny, some huge, some off the edge
  Private Function RandomBox(rng As Random) As Geometry2D.Rect
    Dim size = If(rng.Next(10) = 0, rng.NextDouble() * 600.0, rng.NextDouble() * 40.0)
    Return Box(CSng(rng.NextDouble() * 1200.0 - 100.0), CSng(rng.NextDouble() * 1200.0 - 100.0), CSng(size), CSng(rng.NextDouble() * size))
  End Function

  Private Function Ids(found As List(Of QuadTree(Of Integer).Entry)) As List(Of Integer)
    Dim list As New List(Of Integer)
    For Each e In found
      list.Add(e.Item)
    Next
    list.Sort()
    Return list
  End Function

  ' Do 300 searches of every size give what looking at each item gives?
  Private Function MatchesBruteForce(tree As QuadTree(Of Integer), items As Dictionary(Of Integer, Geometry2D.Rect), rng As Random) As Boolean
    For q = 1 To 300
      Dim area = RandomBox(rng)
      Dim expected As New List(Of Integer)
      For Each pair In items
        If Geometry2D.Overlaps(area, pair.Value) Then expected.Add(pair.Key)
      Next
      expected.Sort()
      If Not Ids(tree.Search(area)).SequenceEqual(expected) Then Return False
    Next
    Return True
  End Function

  Public Sub Run()
    Dim rng As New Random(1234)
    Dim tree As New QuadTree(Of Integer)(Box(0, 0, 1000, 1000))
    Dim items As New Dictionary(Of Integer, Geometry2D.Rect)
    Dim entries As New Dictionary(Of Integer, QuadTree(Of Integer).Entry)

    For i = 0 To 799
      Dim area = RandomBox(rng)
      items(i) = area
      entries(i) = tree.Insert(i, area)
    Next
    Check("quadtree: count", tree.Count = 800 AndAlso tree.Entries.Count() = 800)
    Check("quadtree: entries come back in the order they went in", tree.Entries.Select(Function(e) e.Item).SequenceEqual(Enumerable.Range(0, 800)))
    Check("quadtree: an entry holds its item and rectangle", entries(5).Item = 5 AndAlso entries(5).Area.Pos.x = items(5).Pos.x AndAlso Not entries(5).IsRemoved)
    Check("quadtree: searches give what looking at every item gives", MatchesBruteForce(tree, items, rng))
    Check("quadtree: searching the whole area, and more, finds everything", tree.Search(Box(-1000, -1000, 4000, 4000)).Count = 800)
    Check("quadtree: searching nowhere finds nothing", tree.Search(Box(5000, 5000, 10, 10)).Count = 0)

    ' Items off the edge of the tree's area are still found
    Dim outside = tree.Insert(-1, Box(-3000, -3000, 10, 10))
    Dim foundOutside = tree.Search(Box(-3010, -3010, 30, 30))
    Check("quadtree: an item outside the area is found", foundOutside.Count = 1 AndAlso ReferenceEquals(foundOutside(0), outside))
    tree.Remove(outside)

    ' Touching counts as overlapping
    Dim small As New QuadTree(Of String)(Box(0, 0, 100, 100))
    small.Insert("corner", Box(10, 10, 5, 5))
    Check("quadtree: touching corners overlap", small.Search(Box(15, 15, 5, 5)).Count = 1 AndAlso small.Search(Box(15.5F, 15.5F, 5, 5)).Count = 0)
    Check("quadtree: any type can be kept", small.Search(Box(0, 0, 100, 100))(0).Item = "corner")

    Dim otherTree As New QuadTree(Of Integer)(Box(0, 0, 100, 100))
    Dim otherEntry = otherTree.Insert(7, Box(1, 1, 2, 2))

    ' Remove half of them
    For i = 0 To 799 Step 2
      Dim removed = tree.Remove(entries(i))
      If Not removed Then Check("quadtree: remove " & i.ToString(), False)
      items.Remove(i)
    Next
    Check("quadtree: count after removing", tree.Count = 400 AndAlso entries(0).IsRemoved AndAlso Not entries(1).IsRemoved)
    Check("quadtree: searches after removing", MatchesBruteForce(tree, items, rng))
    Check("quadtree: removing again, or removing another tree's entry, says no", Not tree.Remove(entries(0)) AndAlso Not tree.Remove(otherEntry) AndAlso Not tree.Remove(Nothing))

    ' Move a third of what is left
    For i = 1 To 799 Step 6
      Dim area = RandomBox(rng)
      tree.Relocate(entries(i), area)
      items(i) = area
    Next
    Check("quadtree: searches after moving", MatchesBruteForce(tree, items, rng))
    Check("quadtree: count after moving is the same", tree.Count = 400 AndAlso entries(1).Area.Pos.x = items(1).Pos.x)

    ' Moving the same item many times, as something that moves every frame does
    Dim walker = tree.Insert(9999, Box(10, 10, 4, 4))
    items(9999) = Box(10, 10, 4, 4)
    For step_ = 1 To 200
      Dim area = Box(10 + step_ * 4.5F, 10 + step_ * 3.0F, 4, 4)
      tree.Relocate(walker, area)
      items(9999) = area
    Next
    Check("quadtree: an item moved over and over is found where it is", MatchesBruteForce(tree, items, rng) AndAlso tree.Search(items(9999)).Any(Function(e) e.Item = 9999))

    Dim threw = False
    Try
      tree.Relocate(entries(0), Box(0, 0, 1, 1))
    Catch ex As ArgumentException
      threw = True
    End Try
    Check("quadtree: relocating an entry that is out of the tree is an error", threw)

    ' Resize keeps the items
    tree.Resize(Box(-200, -200, 1600, 1600))
    Check("quadtree: resize keeps the items", tree.Count = 401 AndAlso Math.Abs(tree.Area.Size.x - 1600.0F) < 0.01F)
    Check("quadtree: searches after resize", MatchesBruteForce(tree, items, rng))
    tree.Resize(Box(0, 0, 10, 10))
    Check("quadtree: searches after shrinking the area a long way", MatchesBruteForce(tree, items, rng))

    ' Into a list you give
    Dim reused As New List(Of QuadTree(Of Integer).Entry)
    tree.Search(Box(-1000, -1000, 4000, 4000), reused)
    tree.Search(Box(-1000, -1000, 4000, 4000), reused)
    Check("quadtree: a search into a list adds to it", reused.Count = 802)

    ' Depth limits
    For Each depth In {1, 2, 3, 12}
      Dim shallow As New QuadTree(Of Integer)(Box(0, 0, 1000, 1000), depth)
      Dim shallowItems As New Dictionary(Of Integer, Geometry2D.Rect)
      Dim shallowRng As New Random(depth)
      For i = 0 To 299
        Dim area = RandomBox(shallowRng)
        shallowItems(i) = area
        shallow.Insert(i, area)
      Next
      Check("quadtree: correct at a depth of " & depth.ToString(), MatchesBruteForce(shallow, shallowItems, shallowRng))
    Next

    ' Clear
    Dim before = tree.Entries.First()
    tree.Clear()
    Check("quadtree: clear", tree.Count = 0 AndAlso before.IsRemoved AndAlso tree.Search(Box(-1000, -1000, 4000, 4000)).Count = 0 AndAlso Not tree.Entries.Any())
    Dim again = tree.Insert(1, Box(1, 1, 2, 2))
    Check("quadtree: a tree can be used again after clear", tree.Count = 1 AndAlso tree.Search(Box(0, 0, 10, 10)).Count = 1 AndAlso Not again.IsRemoved)

    Dim defaultTree As New QuadTree(Of Integer)
    Check("quadtree: the default area", defaultTree.Area.Size.x = 100 AndAlso defaultTree.Area.Size.y = 100 AndAlso defaultTree.Area.Pos.x = 0)
  End Sub

End Module
