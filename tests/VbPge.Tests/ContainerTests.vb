Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

Friend Module ContainerTests

  Private Function Text(l As Container.SingleSelection(Of String)) As String
    Return String.Join("", l)
  End Function

  Public Sub Run()
    Dim l As New Container.SingleSelection(Of String)({"a", "b", "c", "d"})
    Check("container: starts with 0 selected", l.Selection = 0 AndAlso l.Selected = "a" AndAlso l.Count = 4)
    l.Select(2)
    Check("container: select", l.Selection = 2 AndAlso l.Selected = "c")
    l.Select(99)
    Check("container: select past the end gives the last", l.Selection = 3)
    l.Select(-5)
    Check("container: select before the start gives the first", l.Selection = 0)

    l.Select(1)
    Check("container: move up, the selection follows", l.MoveUp() AndAlso Text(l) = "acbd" AndAlso l.Selection = 2 AndAlso l.Selected = "b")
    Check("container: move down, the selection follows", l.MoveDown() AndAlso l.MoveDown() AndAlso Text(l) = "bacd" AndAlso l.Selection = 0)
    Check("container: the first cannot move down", Not l.MoveDown() AndAlso l.Selection = 0)
    l.Select(3)
    Check("container: the last cannot move up", Not l.MoveUp() AndAlso l.Selection = 3 AndAlso Text(l) = "bacd")

    ' Indexed moves: the selection stays on its item, whether or not that is one that moved
    l.Select(1)
    Check("container: moving another item past the selected one keeps the selection on its item", l.MoveUp(2) AndAlso Text(l) = "badc" AndAlso l.Selected = "a")
    Check("container: moving the selected item by index", l.MoveDown(1) AndAlso Text(l) = "abdc" AndAlso l.Selected = "a")
    Check("container: moves out of range say no", Not l.MoveUp(3) AndAlso Not l.MoveDown(0) AndAlso Not l.MoveUp(-1) AndAlso Not l.MoveDown(9))

    ' Add, insert, remove keep the selection on the same item
    l.Select(2)
    Dim item = l.Selected
    l.Insert(0, "x")
    Check("container: inserting before keeps the item selected", l.Selected = item)
    l.InsertAfter(0, "y")
    Check("container: insert after", l(1) = "y" AndAlso l.Selected = item)
    l.Add("z")
    Check("container: adding to the end keeps the selection", l.Selected = item)
    l.RemoveAt(0)
    Check("container: removing before keeps the item selected", l.Selected = item)
    Dim idx = l.Selection
    l.RemoveAt(idx)
    Check("container: removing the selected item selects the one that took its place", l.Selection = idx OrElse l.Selection = l.Count - 1)
    l.Select(l.Count - 1)
    l.RemoveAt(l.Count - 1)
    Check("container: removing the last when selected keeps the selection in range", l.Selection = l.Count - 1)
    Check("container: remove by value", l.Remove("y") AndAlso Not l.Contains("y") AndAlso Not l.Remove("nothing"))

    Dim threw = False
    Try
      l.InsertAfter(99, "q")
    Catch ex As ArgumentOutOfRangeException
      threw = True
    End Try
    Check("container: insert after an index that is not there is an error", threw)

    ' Empty
    Dim e As New Container.SingleSelection(Of Integer)
    e.Select(5)
    Dim threwEmpty = False
    Try
      Dim v = e.Selected
    Catch ex As InvalidOperationException
      threwEmpty = True
    End Try
    Check("container: empty list, nothing selected", e.Selection = 0 AndAlso threwEmpty AndAlso Not e.MoveUp() AndAlso Not e.MoveDown())
    e.Add(7)
    Check("container: first item added is selected", e.Selected = 7)
    e.Clear()
    Check("container: clear", e.Count = 0 AndAlso e.Selection = 0)

    ' A list is a list
    Dim n As New Container.SingleSelection(Of Integer)({3, 1, 2})
    Check("container: works as a list", n.Sum() = 6 AndAlso n.OrderBy(Function(x) x).First() = 1 AndAlso n.IndexOf(2) = 2 AndAlso n.Contains(3))
    n.Selected = 9
    Check("container: set the selected item", n(0) = 9)
  End Sub

End Module
