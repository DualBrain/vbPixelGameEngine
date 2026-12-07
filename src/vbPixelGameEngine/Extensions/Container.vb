' Port of olcUTIL_Container v1.00: a list of items, one of which is selected, such as the layers in an image editor.
Imports System.Collections

''' <summary>Containers with a way of getting at their items that a plain list does not have.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class Container

  Private Sub New()
  End Sub

  ''' <summary>
  ''' A list in which one item is selected and items can be moved up and down. "Up" means toward the end of the list (a higher index).
  ''' The selection stays on the same item when items are added, removed or moved around it.
  ''' </summary>
  Public NotInheritable Class SingleSelection(Of T)
    Implements IList(Of T), IReadOnlyList(Of T)

    Private ReadOnly m_items As New List(Of T)
    Private m_selection As Integer

    Public Sub New()
    End Sub

    Public Sub New(items As IEnumerable(Of T))
      If items Is Nothing Then Throw New ArgumentNullException(NameOf(items))
      m_items.AddRange(items)
    End Sub

    ''' <summary>The index of the selected item (0 when the list is empty).</summary>
    Public ReadOnly Property Selection As Integer
      Get
        Return m_selection
      End Get
    End Property

    ''' <summary>The selected item. An error when the list is empty.</summary>
    Public Property Selected As T
      Get
        If m_items.Count = 0 Then Throw New InvalidOperationException("The list is empty, so nothing is selected.")
        Return m_items(m_selection)
      End Get
      Set(value As T)
        If m_items.Count = 0 Then Throw New InvalidOperationException("The list is empty, so nothing is selected.")
        m_items(m_selection) = value
      End Set
    End Property

    ''' <summary>Select an item. An index past either end selects the first or last item; nothing changes in an empty list.</summary>
    Public Sub [Select](index As Integer)
      If m_items.Count = 0 Then
        m_selection = 0
      Else
        m_selection = Math.Max(0, Math.Min(m_items.Count - 1, index))
      End If
    End Sub

    ''' <summary>Move the selected item toward the end of the list; the selection goes with it. False if it was already last.</summary>
    Public Function MoveUp() As Boolean
      Return MoveUp(m_selection)
    End Function

    ''' <summary>Move the selected item toward the start of the list; the selection goes with it. False if it was already first.</summary>
    Public Function MoveDown() As Boolean
      Return MoveDown(m_selection)
    End Function

    ''' <summary>Swap an item with the one after it. False if there is none. The selection stays on the item that was selected.</summary>
    Public Function MoveUp(index As Integer) As Boolean
      If index < 0 OrElse index >= m_items.Count - 1 Then Return False
      Swap(index, index + 1)
      Return True
    End Function

    ''' <summary>Swap an item with the one before it. False if there is none. The selection stays on the item that was selected.</summary>
    Public Function MoveDown(index As Integer) As Boolean
      If index <= 0 OrElse index >= m_items.Count Then Return False
      Swap(index - 1, index)
      Return True
    End Function

    Private Sub Swap(a As Integer, b As Integer)
      Dim t = m_items(a)
      m_items(a) = m_items(b)
      m_items(b) = t
      If m_selection = a Then
        m_selection = b
      ElseIf m_selection = b Then
        m_selection = a
      End If
    End Sub

    ''' <summary>Insert an item after the one at an index (the original's version of this does not compile).</summary>
    Public Sub InsertAfter(index As Integer, value As T)
      If index < 0 OrElse index >= m_items.Count Then Throw New ArgumentOutOfRangeException(NameOf(index))
      Insert(index + 1, value)
    End Sub

    Public ReadOnly Property Count As Integer Implements ICollection(Of T).Count, IReadOnlyCollection(Of T).Count
      Get
        Return m_items.Count
      End Get
    End Property

    Private ReadOnly Property IsReadOnly As Boolean Implements ICollection(Of T).IsReadOnly
      Get
        Return False
      End Get
    End Property

    Default Public Property Item(index As Integer) As T Implements IList(Of T).Item, IReadOnlyList(Of T).Item
      Get
        Return m_items(index)
      End Get
      Set(value As T)
        m_items(index) = value
      End Set
    End Property

    Public Sub Add(item As T) Implements ICollection(Of T).Add
      m_items.Add(item)
    End Sub

    Public Sub Insert(index As Integer, item As T) Implements IList(Of T).Insert
      m_items.Insert(index, item)
      If m_items.Count > 1 AndAlso index <= m_selection Then m_selection += 1
    End Sub

    Public Sub RemoveAt(index As Integer) Implements IList(Of T).RemoveAt
      m_items.RemoveAt(index)
      If index < m_selection Then m_selection -= 1
      If m_selection >= m_items.Count Then m_selection = Math.Max(0, m_items.Count - 1)
    End Sub

    Public Function Remove(item As T) As Boolean Implements ICollection(Of T).Remove
      Dim i = m_items.IndexOf(item)
      If i < 0 Then Return False
      RemoveAt(i)
      Return True
    End Function

    Public Sub Clear() Implements ICollection(Of T).Clear
      m_items.Clear()
      m_selection = 0
    End Sub

    Public Function IndexOf(item As T) As Integer Implements IList(Of T).IndexOf
      Return m_items.IndexOf(item)
    End Function

    Public Function Contains(item As T) As Boolean Implements ICollection(Of T).Contains
      Return m_items.Contains(item)
    End Function

    Public Sub CopyTo(array() As T, arrayIndex As Integer) Implements ICollection(Of T).CopyTo
      m_items.CopyTo(array, arrayIndex)
    End Sub

    Public Function GetEnumerator() As IEnumerator(Of T) Implements IEnumerable(Of T).GetEnumerator
      Return m_items.GetEnumerator()
    End Function

    Private Function GetEnumeratorObject() As IEnumerator Implements IEnumerable.GetEnumerator
      Return m_items.GetEnumerator()
    End Function

  End Class

End Class
