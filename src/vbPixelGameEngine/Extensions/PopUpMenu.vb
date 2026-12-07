Imports VbPixelGameEngine.PixelGameEngine

' Port of olcPGEX_PopUpMenu: keyboard-driven, tabular pop-up menus drawn from a 9-patch sprite.
'
' The sprite sheet holds 8x8 pixel patches laid out as:
'   | PANEL TL | PANEL T | PANEL TR | SCROLL UP   | CURSOR TL | CURSOR TR |
'   | PANEL L  | PANEL M | PANEL R  | SUBMENU     | CURSOR BL | CURSOR BR |
'   | PANEL BL | PANEL B | PANEL BR | SCROLL DOWN | UNUSED    | UNUSED    |
' Transparent pixels in the panel and arrow patches are skipped; the cursor patches are alpha blended.
'
' Building a menu (indexing by name creates the item the first time):
'   Dim m As New Menu
'   m.SetTable(1, 5)                                 ' the root is a 1 column, 5 row table
'   m("Menu1").SetTable(1, 5)                        ' a submenu
'   m("Menu1").AddItem("Item1")                    ' a plain item (a bare m("Menu1")("Item1") is not a VB statement)
'   m("Menu1")("Item3").SetTable(4, 3)               ' a 4x3 submenu
'   m("Menu1")("Item3")("Option3").Enable(False)     ' a disabled item
'   m("Menu2")("Item2").SetID(1001)
'   m.Build()                                        ' call again if items are added later
'
' Showing it:
'   Dim man As New Manager
'   man.Open(m)
'   man.Draw(sprite, New Vi2d(30, 30))
'   ... man.OnUp(), OnDown(), OnLeft(), OnRight(), OnBack(), and OnConfirm(), which returns the chosen item or Nothing

Namespace PopUp

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Module PopUpConstants
    ''' <summary>The size, in pixels, of one patch of the sprite sheet.</summary>
    Public Const Patch As Integer = 8
  End Module

  ''' <summary>A menu item. An item that has children is a submenu, shown as a table of its children.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Class Menu

    Private ReadOnly m_items As New List(Of Menu)
    Private ReadOnly m_itemPointer As New Dictionary(Of String, Integer)

    Private m_id As Integer = -1
    Private m_cellTable As New Vi2d(1, 0)
    Private m_sizeInPatches As New Vi2d(0, 0)
    Private m_cellSize As New Vi2d(0, 0)
    Private ReadOnly m_cellPadding As New Vi2d(2, 0)
    Private m_cellCursor As New Vi2d(0, 0)
    Private m_cursorItem As Integer
    Private m_topVisibleRow As Integer
    Private m_totalRows As Integer
    Private ReadOnly m_name As String
    Private m_cursorPos As New Vi2d(0, 0)
    Private m_enabled As Boolean = True

    Public Sub New()
      m_name = ""
    End Sub

    Public Sub New(name As String)
      m_name = name
    End Sub

    ''' <summary>Makes this item's children a table of the given size; the rows scroll when there are more than fit.</summary>
    Public Function SetTable(columns As Integer, rows As Integer) As Menu
      m_cellTable = New Vi2d(Math.Max(columns, 1), Math.Max(rows, 1))
      Return Me
    End Function

    Public Function SetID(id As Integer) As Menu
      m_id = id
      Return Me
    End Function

    Public Function Enable(b As Boolean) As Menu
      m_enabled = b
      Return Me
    End Function

    Public ReadOnly Property ID As Integer
      Get
        Return m_id
      End Get
    End Property

    Public ReadOnly Property Name As String
      Get
        Return m_name
      End Get
    End Property

    Public ReadOnly Property Enabled As Boolean
      Get
        Return m_enabled
      End Get
    End Property

    Public ReadOnly Property HasChildren As Boolean
      Get
        Return m_items.Count > 0
      End Get
    End Property

    ''' <summary>The size of this item as a table cell, in patches: its name's length by one row.</summary>
    Public Function GetSize() As Vi2d
      Return New Vi2d(m_name.Length, 1)
    End Function

    ''' <summary>Where the cursor should be drawn, in screen pixels; valid after this panel has been drawn.</summary>
    Public Function GetCursorPosition() As Vi2d
      Return m_cursorPos
    End Function

    ''' <summary>Finds a child by name, creating it if it does not exist yet.</summary>
    Default Public ReadOnly Property Item(name As String) As Menu
      Get
        Dim index As Integer
        If Not m_itemPointer.TryGetValue(name, index) Then
          index = m_items.Count
          m_itemPointer(name) = index
          m_items.Add(New Menu(name))
        End If
        Return m_items(index)
      End Get
    End Property

    ''' <summary>Adds a child item (if it is not there already) and returns it; the same as the indexer, but usable as a statement.</summary>
    Public Function AddItem(name As String) As Menu
      Return Item(name)
    End Function

    ''' <summary>Works out the size of every panel. Call once the structure is complete, and again after adding items.</summary>
    Public Sub Build()

      ' Recursively build all children so they know their size; the longest child name sets the cell width
      m_cellSize = New Vi2d(0, 0)
      For Each m In m_items
        If m.HasChildren Then m.Build()
        m_cellSize.x = Math.Max(m.GetSize().x, m_cellSize.x)
        m_cellSize.y = Math.Max(m.GetSize().y, m_cellSize.y)
      Next

      ' The size of this item, in patches, when drawn as a panel
      m_sizeInPatches.x = m_cellTable.x * m_cellSize.x + (m_cellTable.x - 1) * m_cellPadding.x + 2
      m_sizeInPatches.y = m_cellTable.y * m_cellSize.y + (m_cellTable.y - 1) * m_cellPadding.y + 2

      ' How many rows this item has to hold
      m_totalRows = m_items.Count \ m_cellTable.x + If(m_items.Count Mod m_cellTable.x > 0, 1, 0)

    End Sub

    Public Sub DrawSelf(engine As PixelGameEngine, sprite As Sprite, screenOffset As Vi2d)

      ' Keep the pixel mode the game is using, and put it back afterwards
      Dim currentPixelMode = engine.GetPixelMode
      engine.SetPixelMode(Pixel.Mode.Mask)

      Dim patchSize As New Vi2d(Patch, Patch)

      ' Draw the panel and border
      For x = 0 To m_sizeInPatches.x - 1
        For y = 0 To m_sizeInPatches.y - 1
          Dim screenLocation = New Vi2d(x, y) * Patch + screenOffset

          ' Which patch is needed
          Dim sourcePatch As New Vi2d(0, 0)
          If x > 0 Then sourcePatch.x = 1
          If x = m_sizeInPatches.x - 1 Then sourcePatch.x = 2
          If y > 0 Then sourcePatch.y = 1
          If y = m_sizeInPatches.y - 1 Then sourcePatch.y = 2

          engine.DrawPartialSprite(screenLocation, sprite, sourcePatch * Patch, patchSize)
        Next
      Next

      ' Work out the visible items
      Dim topLeftItem = m_topVisibleRow * m_cellTable.x
      Dim bottomRightItem = Math.Min(m_items.Count, m_cellTable.y * m_cellTable.x + topLeftItem)
      Dim visibleItems = bottomRightItem - topLeftItem

      ' Draw the scroll markers, if required
      If m_topVisibleRow > 0 Then
        Dim screenLocation = New Vi2d(m_sizeInPatches.x - 2, 0) * Patch + screenOffset
        engine.DrawPartialSprite(screenLocation, sprite, New Vi2d(3, 0) * Patch, patchSize)
      End If
      If m_totalRows - m_topVisibleRow > m_cellTable.y Then
        Dim screenLocation = New Vi2d(m_sizeInPatches.x - 2, m_sizeInPatches.y - 1) * Patch + screenOffset
        engine.DrawPartialSprite(screenLocation, sprite, New Vi2d(3, 2) * Patch, patchSize)
      End If

      ' Draw the visible items
      For i = 0 To visibleItems - 1
        Dim cell As New Vi2d(i Mod m_cellTable.x, i \ m_cellTable.x)
        Dim item = m_items(topLeftItem + i)

        ' Patch location, including the border offset and the padding
        Dim patchPos As New Vi2d(cell.x * (m_cellSize.x + m_cellPadding.x) + 1, cell.y * (m_cellSize.y + m_cellPadding.y) + 1)
        engine.DrawString(patchPos * Patch + screenOffset, item.m_name, If(item.m_enabled, Presets.White, Presets.DarkGrey))

        If item.HasChildren Then
          ' An indicator that the item has a sub panel
          patchPos.x += m_cellSize.x
          engine.DrawPartialSprite(patchPos * Patch + screenOffset, sprite, New Vi2d(3, 1) * Patch, patchSize)
        End If
      Next

      ' The cursor position in screen space, in case the system draws it
      m_cursorPos.x = (m_cellCursor.x * (m_cellSize.x + m_cellPadding.x)) * Patch + screenOffset.x - Patch
      m_cursorPos.y = ((m_cellCursor.y - m_topVisibleRow) * (m_cellSize.y + m_cellPadding.y)) * Patch + screenOffset.y + Patch

      engine.SetPixelMode(currentPixelMode)

    End Sub

    Public Sub ClampCursor()

      If m_items.Count = 0 Then
        m_cellCursor = New Vi2d(0, 0)
        m_cursorItem = 0
        Return
      End If

      ' Find the item in the children
      m_cursorItem = m_cellCursor.y * m_cellTable.x + m_cellCursor.x

      ' Clamp the cursor to the last item
      If m_cursorItem >= m_items.Count Then
        m_cursorItem = m_items.Count - 1
        m_cellCursor.y = m_cursorItem \ m_cellTable.x
        m_cellCursor.x = m_cursorItem Mod m_cellTable.x
      End If

    End Sub

    Public Sub OnUp()
      m_cellCursor.y -= 1
      If m_cellCursor.y < 0 Then m_cellCursor.y = 0
      If m_cellCursor.y < m_topVisibleRow Then
        m_topVisibleRow -= 1
        If m_topVisibleRow < 0 Then m_topVisibleRow = 0
      End If
      ClampCursor()
    End Sub

    Public Sub OnDown()
      If m_totalRows = 0 Then Return
      m_cellCursor.y += 1
      If m_cellCursor.y = m_totalRows Then m_cellCursor.y = m_totalRows - 1
      If m_cellCursor.y > m_topVisibleRow + m_cellTable.y - 1 Then
        m_topVisibleRow += 1
        If m_topVisibleRow > m_totalRows - m_cellTable.y Then m_topVisibleRow = m_totalRows - m_cellTable.y
      End If
      ClampCursor()
    End Sub

    Public Sub OnLeft()
      m_cellCursor.x -= 1
      If m_cellCursor.x < 0 Then m_cellCursor.x = 0
      ClampCursor()
    End Sub

    Public Sub OnRight()
      m_cellCursor.x += 1
      If m_cellCursor.x = m_cellTable.x Then m_cellCursor.x = m_cellTable.x - 1
      ClampCursor()
    End Sub

    ''' <summary>Returns the selected item if it is a submenu (to open it), otherwise this menu.</summary>
    Public Function OnConfirm() As Menu
      If m_items.Count > 0 AndAlso m_items(m_cursorItem).HasChildren Then Return m_items(m_cursorItem)
      Return Me
    End Function

    ''' <summary>The item under the cursor, or Nothing if the menu has no items.</summary>
    Public Function GetSelectedItem() As Menu
      If m_items.Count = 0 Then Return Nothing
      Return m_items(m_cursorItem)
    End Function

  End Class

  ''' <summary>Tracks the open panels (a submenu opens on top of its parent) and routes the keys to the front one.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Class Manager
    Inherits PgeExtension

    Private ReadOnly m_panels As New List(Of Menu)

    ''' <summary>Opens a menu, closing any that were open.</summary>
    Public Sub Open(menu As Menu)
      Close()
      m_panels.Add(menu)
    End Sub

    Public Sub Close()
      m_panels.Clear()
    End Sub

    Public ReadOnly Property IsOpen As Boolean
      Get
        Return m_panels.Count > 0
      End Get
    End Property

    Private Function Front() As Menu
      Return If(m_panels.Count > 0, m_panels(m_panels.Count - 1), Nothing)
    End Function

    Public Sub OnUp()
      Front()?.OnUp()
    End Sub

    Public Sub OnDown()
      Front()?.OnDown()
    End Sub

    Public Sub OnLeft()
      Front()?.OnLeft()
    End Sub

    Public Sub OnRight()
      Front()?.OnRight()
    End Sub

    ''' <summary>Closes the front panel, going back to its parent.</summary>
    Public Sub OnBack()
      If m_panels.Count > 0 Then m_panels.RemoveAt(m_panels.Count - 1)
    End Sub

    ''' <summary>Opens the selected submenu, or returns the selected item if it is enabled; otherwise Nothing.</summary>
    Public Function OnConfirm() As Menu

      If m_panels.Count = 0 Then Return Nothing

      Dim front = m_panels(m_panels.Count - 1)
      Dim [next] = front.OnConfirm()
      If [next] Is front Then
        Dim selected = front.GetSelectedItem()
        If selected IsNot Nothing AndAlso selected.Enabled Then Return selected
      ElseIf [next].Enabled Then
        m_panels.Add([next])
      End If
      Return Nothing

    End Function

    ''' <summary>Draws every open panel, each offset 10 pixels from the one below, then the cursor.</summary>
    Public Sub Draw(sprite As Sprite, screenOffset As Vi2d)

      If m_panels.Count = 0 Then Return

      For Each p In m_panels
        p.DrawSelf(Pge, sprite, screenOffset)
        screenOffset += New Vi2d(10, 10)
      Next

      ' Draw the cursor
      Dim currentPixelMode = Pge.GetPixelMode
      Pge.SetPixelMode(Pixel.Mode.Alpha)
      Pge.DrawPartialSprite(m_panels(m_panels.Count - 1).GetCursorPosition(), sprite, New Vi2d(4, 0) * Patch, New Vi2d(Patch * 2, Patch * 2))
      Pge.SetPixelMode(currentPixelMode)

    End Sub

  End Class

End Namespace
