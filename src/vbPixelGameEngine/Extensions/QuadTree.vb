' Port of olcUTIL_QuadTree v1.02: a dynamic quad tree for finding things that are near one another quickly.
'
' The original keeps its items in a std::list and hands out iterators into it, which relocate and remove then use; the .NET version
' hands out an Entry for each item instead, which does the same job and cannot be invalidated by the tree changing. The original also
' has defects that are fixed here: relocating items in the tree itself called a remove that does not exist, resizing threw the tree's
' items away while the container kept them, and empty nodes were never given back.

''' <summary>
''' A quad tree: items, each with a rectangle, kept so that the ones in or near an area can be found without looking at all of them
''' (a port of olcUTIL_QuadTree). The tree covers an area, split into four, each of those into four, and so on down to a depth; an item
''' lives in the smallest part that holds its rectangle whole. An item that is not inside the area at all is kept in the top part
''' and is found like any other.
''' </summary>
''' <typeparam name="T">What is stored: anything.</typeparam>
''' <example>
''' <code>
''' Dim tree As New QuadTree(Of Enemy)(New Geometry2D.Rect(New Vf2d(0, 0), New Vf2d(1000, 1000)))
''' Dim entry = tree.Insert(enemy, New Geometry2D.Rect(enemy.Position, New Vf2d(16, 16)))
''' ' when it moves:
''' tree.Relocate(entry, New Geometry2D.Rect(enemy.Position, New Vf2d(16, 16)))
''' ' what is near the player?
''' For Each found In tree.Search(New Geometry2D.Rect(player.Position - New Vf2d(50, 50), New Vf2d(100, 100)))
'''   found.Item.Hit()
''' Next
''' </code>
''' </example>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class QuadTree(Of T)

  ''' <summary>One item in the tree, with the rectangle it was put there with. Keep it to move or remove the item later.</summary>
  Public NotInheritable Class Entry

    Friend Node As TreeNode
    Friend Link As LinkedListNode(Of Entry)
    Friend AllLink As LinkedListNode(Of Entry)
    Friend Owner As QuadTree(Of T)

    Friend Sub New(item As T, area As Geometry2D.Rect, owner As QuadTree(Of T))
      Me.Item = item
      Me.Area = area
      Me.Owner = owner
    End Sub

    ''' <summary>What was stored.</summary>
    Public ReadOnly Property Item As T

    ''' <summary>The rectangle of the item (as of the last <see cref="QuadTree(Of T).Relocate"/>).</summary>
    Public Property Area As Geometry2D.Rect
      Get
        Return m_area
      End Get
      Friend Set(value As Geometry2D.Rect)
        m_area = value
      End Set
    End Property

    Private m_area As Geometry2D.Rect

    ''' <summary>True once the item has been taken out of the tree, or the tree cleared.</summary>
    Public ReadOnly Property IsRemoved As Boolean
      Get
        Return Owner Is Nothing
      End Get
    End Property

  End Class

  ' One part of the tree: its own area, the items that live in it, and up to four parts inside it
  Friend NotInheritable Class TreeNode
    Public ReadOnly Depth As Integer
    Public ReadOnly Parent As TreeNode
    Public ReadOnly IndexInParent As Integer
    Public ReadOnly Children(3) As TreeNode
    Public ReadOnly ChildAreas(3) As Geometry2D.Rect
    Public ReadOnly Items As New LinkedList(Of Entry)
    Public Area As Geometry2D.Rect

    Public Sub New(area As Geometry2D.Rect, depth As Integer, parent As TreeNode, index As Integer)
      Me.Depth = depth
      Me.Parent = parent
      IndexInParent = index
      SetArea(area)
    End Sub

    ' The four parts: top left, top right, bottom left, bottom right
    Public Sub SetArea(value As Geometry2D.Rect)
      Area = value
      Dim half = value.Size / 2.0F
      ChildAreas(0) = New Geometry2D.Rect(value.Pos, half)
      ChildAreas(1) = New Geometry2D.Rect(New Vf2d(value.Pos.x + half.x, value.Pos.y), half)
      ChildAreas(2) = New Geometry2D.Rect(New Vf2d(value.Pos.x, value.Pos.y + half.y), half)
      ChildAreas(3) = New Geometry2D.Rect(value.Pos + half, half)
    End Sub

    Public ReadOnly Property IsEmpty As Boolean
      Get
        If Items.Count > 0 Then Return False
        For i = 0 To 3
          If Children(i) IsNot Nothing Then Return False
        Next
        Return True
      End Get
    End Property
  End Class

  Private m_root As TreeNode
  Private ReadOnly m_all As New LinkedList(Of Entry)
  Private ReadOnly m_maxDepth As Integer

  ''' <summary>Makes a tree over an area of 0, 0 to 100, 100.</summary>
  Public Sub New()
    Me.New(New Geometry2D.Rect(New Vf2d(0.0F, 0.0F), New Vf2d(100.0F, 100.0F)), 8)
  End Sub

  ''' <summary>Makes a tree over an area.</summary>
  Public Sub New(area As Geometry2D.Rect)
    Me.New(area, 8)
  End Sub

  ''' <summary>Makes a tree over an area, split into parts at most <paramref name="maxDepth"/> levels deep (8 by default; the top part is level 1).</summary>
  Public Sub New(area As Geometry2D.Rect, maxDepth As Integer)
    m_maxDepth = Math.Max(maxDepth, 1)
    m_root = New TreeNode(area, 0, Nothing, 0)
  End Sub

  ''' <summary>The area the tree covers.</summary>
  Public ReadOnly Property Area As Geometry2D.Rect
    Get
      Return m_root.Area
    End Get
  End Property

  ''' <summary>The number of items.</summary>
  Public ReadOnly Property Count As Integer
    Get
      Return m_all.Count
    End Get
  End Property

  ''' <summary>Every item, in the order they were put in.</summary>
  Public ReadOnly Property Entries As IEnumerable(Of Entry)
    Get
      Return m_all
    End Get
  End Property

  ''' <summary>Puts an item in the tree with its rectangle, and gives back the entry to move or remove it by.</summary>
  Public Function Insert(item As T, area As Geometry2D.Rect) As Entry
    Dim e As New Entry(item, area, Me)
    e.AllLink = m_all.AddLast(e)
    Place(e)
    Return e
  End Function

  ''' <summary>Takes an item out of the tree. False if it was not in this tree (or already out).</summary>
  Public Function Remove(entry As Entry) As Boolean
    If entry Is Nothing OrElse entry.Owner IsNot Me Then Return False
    Unplace(entry)
    m_all.Remove(entry.AllLink)
    entry.AllLink = Nothing
    entry.Owner = Nothing
    Return True
  End Function

  ''' <summary>Gives an item a new rectangle: the cheap way to keep the tree up to date for something that moves.</summary>
  ''' <exception cref="ArgumentException">The entry is not in this tree.</exception>
  Public Sub Relocate(entry As Entry, area As Geometry2D.Rect)
    If entry Is Nothing OrElse entry.Owner IsNot Me Then Throw New ArgumentException("The entry is not in this tree.", NameOf(entry))
    Unplace(entry)
    entry.Area = area
    Place(entry)
  End Sub

  ''' <summary>The items whose rectangles overlap an area (touching counts), items of the same part of the tree first.</summary>
  Public Function Search(area As Geometry2D.Rect) As List(Of Entry)
    Dim found As New List(Of Entry)
    Search(area, found)
    Return found
  End Function

  ''' <summary>As <see cref="Search(Geometry2D.Rect)"/>, adding to a list you give, so that a search every frame need not make a new one.</summary>
  Public Sub Search(area As Geometry2D.Rect, results As List(Of Entry))
    SearchNode(m_root, area, results)
  End Sub

  ''' <summary>Takes every item out.</summary>
  Public Sub Clear()
    For Each e In m_all
      e.Owner = Nothing
      e.AllLink = Nothing
      e.Link = Nothing
      e.Node = Nothing
    Next
    m_all.Clear()
    m_root = New TreeNode(m_root.Area, 0, Nothing, 0)
  End Sub

  ''' <summary>Changes the area the tree covers. The items stay (the original's resize forgot them), moved to where they now belong.</summary>
  Public Sub Resize(area As Geometry2D.Rect)
    m_root = New TreeNode(area, 0, Nothing, 0)
    For Each e In m_all
      e.Link = Nothing
      e.Node = Nothing
      Place(e)
    Next
  End Sub

  ' Finds the smallest part that holds the item's rectangle whole (the top part when none smaller does) and puts it there
  Private Sub Place(e As Entry)
    Dim node = m_root
    Do
      Dim deeper As TreeNode = Nothing
      If node.Depth + 1 < m_maxDepth Then
        For i = 0 To 3
          If Geometry2D.Contains(node.ChildAreas(i), e.Area) Then
            If node.Children(i) Is Nothing Then node.Children(i) = New TreeNode(node.ChildAreas(i), node.Depth + 1, node, i)
            deeper = node.Children(i)
            Exit For
          End If
        Next
      End If
      If deeper Is Nothing Then Exit Do
      node = deeper
    Loop
    e.Node = node
    e.Link = node.Items.AddLast(e)
  End Sub

  ' Takes the item out of its part, and gives back the parts that are left empty
  Private Sub Unplace(e As Entry)
    Dim node = e.Node
    node.Items.Remove(e.Link)
    e.Link = Nothing
    e.Node = Nothing
    While node.Parent IsNot Nothing AndAlso node.IsEmpty
      node.Parent.Children(node.IndexInParent) = Nothing
      node = node.Parent
    End While
  End Sub

  Private Shared Sub SearchNode(node As TreeNode, area As Geometry2D.Rect, results As List(Of Entry))
    ' This part's own items that overlap the area
    For Each e In node.Items
      If Geometry2D.Overlaps(area, e.Area) Then results.Add(e)
    Next

    For i = 0 To 3
      Dim child = node.Children(i)
      If child Is Nothing Then Continue For
      If Geometry2D.Contains(area, node.ChildAreas(i)) Then
        ' The whole part is in the area, so everything in it is: no need to look at each
        AddAll(child, results)
      ElseIf Geometry2D.Overlaps(node.ChildAreas(i), area) Then
        SearchNode(child, area, results)
      End If
    Next
  End Sub

  Private Shared Sub AddAll(node As TreeNode, results As List(Of Entry))
    results.AddRange(node.Items)
    For i = 0 To 3
      If node.Children(i) IsNot Nothing Then AddAll(node.Children(i), results)
    Next
  End Sub

End Class
