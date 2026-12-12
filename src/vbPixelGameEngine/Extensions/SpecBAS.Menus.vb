Imports System
Imports System.Collections.Generic
Imports System.Linq

' SpecBAS's menus: MENU NEW makes a list of items, MENU ADD MENU hangs one list off an item of another (a submenu), MENU SHOW opens one as a popup where the mouse
' is, and ON MENUITEM, ON MENU SHOW and ON MENU HIDE run a handler. When the popup closes LASTM is the menu and LASTMI the item that was chosen (0 if none was).
' The popup is drawn over the screen after each frame (like windows and the mouse picture) and the mouse is read there; the handlers run from WAIT SCREEN
' and PAUSE, where ON EVERY runs too.
Partial Public Class SpecBAS

  Private NotInheritable Class MenuDef
    Friend Items As New List(Of String)
    Friend Subs As New Dictionary(Of Integer, Integer)   ' item number (from 1) to the menu opened from it
    Friend ScaleX As Double = 1
    Friend ScaleY As Double = 1
  End Class

  Private NotInheritable Class MenuLevel
    Friend Id As Integer
    Friend X As Integer
    Friend Y As Integer
    Friend W As Integer
    Friend H As Integer
    Friend RowH As Integer
  End Class

  Private Shared ReadOnly m_menus As New Dictionary(Of Integer, MenuDef)
  Private Shared m_nextMenu As Integer = 1
  Private Shared ReadOnly m_menuOpen As New List(Of MenuLevel)
  Private Shared m_lastM As Integer
  Private Shared m_lastMI As Integer
  Private Shared m_onMenuItem As Action
  Private Shared m_onMenuShow As Action
  Private Shared m_onMenuHide As Action
  Private Shared ReadOnly m_menuEvents As New Queue(Of Integer)   ' 0 shown, 1 item chosen, 2 hidden
  Private Shared m_inMenuEvent As Boolean

  ''' <summary>MENU NEW id, "item", ...: makes a menu of the items (an item of "-" is a line between them) and returns its number.</summary>
  Public Shared Function MENUNEW(ParamArray items() As String) As Double
    Dim m As New MenuDef
    m.Items.AddRange(items)
    Dim id = m_nextMenu
    m_nextMenu += 1
    m_menus(id) = m
    Return id
  End Function

  ''' <summary>MENU ADD MENU parent, item, child: the item (counted from 1) of the parent opens the child menu beside it.</summary>
  Public Shared Sub MENUADDMENU(parent As Double, item As Double, child As Double)
    Dim m As MenuDef = Nothing
    If m_menus.TryGetValue(CInt(parent), m) Then m.Subs(CInt(item)) = CInt(child)
  End Sub

  ''' <summary>MENU FONT id, ... SCALE sx, sy: the size the text of the menu is drawn at (only the scale is used, and the submenus get it too; the menus use the font that is current).</summary>
  Public Shared Sub MENUFONT(id As Double, scaleX As Double, scaleY As Double)
    SetMenuScale(CInt(id), Math.Max(1.0, scaleX), Math.Max(1.0, scaleY), New HashSet(Of Integer))
  End Sub

  Private Shared Sub SetMenuScale(id As Integer, sx As Double, sy As Double, done As HashSet(Of Integer))
    Dim m As MenuDef = Nothing
    If Not done.Add(id) OrElse Not m_menus.TryGetValue(id, m) Then Return
    m.ScaleX = sx : m.ScaleY = sy
    For Each child In m.Subs.Values.ToList()
      SetMenuScale(child, sx, sy, done)
    Next
  End Sub

  ''' <summary>MENU SHOW id [, x, y]: opens the menu where the mouse is (or at x, y; pass -1 for the mouse's place).</summary>
  Public Shared Sub MENUSHOW(id As Double, x As Double, y As Double)
    If Not m_menus.ContainsKey(CInt(id)) Then Return
    m_menuOpen.Clear()
    Dim lv As New MenuLevel With {.Id = CInt(id)}
    lv.X = If(x < 0, Pge.GetMouseX(), CInt(x))
    lv.Y = If(y < 0, Pge.GetMouseY(), CInt(y))
    m_menuOpen.Add(lv)
    m_lastMI = 0
    m_menuEvents.Enqueue(0)
  End Sub

  Private Shared m_boxMenu As Integer

  ''' <summary>MENUBOX("title", "item", ...): opens a popup in the middle of the screen with a title over the items; MENUBOXOPEN says whether it is still there and MENUBOXRESULT is the item chosen (counted from 1) or -1 if it was closed without a choice.</summary>
  Public Shared Sub MENUBOXSHOW(title As String, ParamArray items() As String)
    Dim all As New List(Of String) From {title, "-"}
    all.AddRange(items)
    m_boxMenu = CInt(MENUNEW(all.ToArray()))
    Dim m = m_menus(m_boxMenu)
    Dim lv As New MenuLevel With {.Id = m_boxMenu}
    lv.X = Math.Max(0, Pge.ScreenWidth \ 2 - 100)
    lv.Y = Math.Max(0, Pge.ScreenHeight \ 2 - 40)
    m_menuOpen.Clear()
    m_menuOpen.Add(lv)
    m_lastMI = 0
    m_menuEvents.Enqueue(0)
  End Sub

  Public Shared Function MENUBOXOPEN() As Boolean
    Return m_menuOpen.Count > 0
  End Function

  Public Shared Function MENUBOXRESULT() As Double
    Dim i = m_lastMI - 2
    If m_lastM <> m_boxMenu OrElse i < 1 Then Return -1
    Return i
  End Function

  ''' <summary>MENU HIDE: closes the menu without choosing anything.</summary>
  Public Shared Sub MENUHIDE()
    m_menuOpen.Clear()
  End Sub

  ''' <summary>ON MENU SHOW / ON MENUITEM / ON MENU HIDE: which = 0, 1, 2; a handler of Nothing turns it off.</summary>
  Public Shared Sub ONMENU(which As Double, handler As Action)
    Select Case CInt(which)
      Case 0 : m_onMenuShow = handler
      Case 1 : m_onMenuItem = handler
      Case Else : m_onMenuHide = handler
    End Select
  End Sub

  ''' <summary>LASTM: the menu the last choice was made in.</summary>
  Public Shared Function LASTM() As Double
    Return m_lastM
  End Function

  ''' <summary>LASTMI: the item chosen in the last menu (counted from 1; 0 when it was closed without a choice).</summary>
  Public Shared Function LASTMI() As Double
    Return m_lastMI
  End Function

  Private Shared Sub PollMenus()
    If m_inMenuEvent Then Return
    m_inMenuEvent = True
    Try
      Do While m_menuEvents.Count > 0
        Select Case m_menuEvents.Dequeue()
          Case 0 : m_onMenuShow?.Invoke()
          Case 1 : m_onMenuItem?.Invoke()
          Case Else : m_onMenuHide?.Invoke()
        End Select
      Loop
    Finally
      m_inMenuEvent = False
    End Try
  End Sub

  Private Const MenuPad As Integer = 3

  ''' <summary>The text of an item as the characters to show, each with the ink the text codes in it ask for (-1 for the menu's own).</summary>
  Private Shared Sub MenuLayout(lv As MenuLevel)
    Dim m = m_menus(lv.Id)
    Dim cw = Math.Max(1, CInt(Math.Round(m_font.W * m.ScaleX))), ch = Math.Max(1, CInt(Math.Round(m_font.H * m.ScaleY)))
    Dim widest = 0
    For Each it In m.Items
      widest = Math.Max(widest, If(it = "-", 0, TextChars(it).Count))
    Next
    Dim hasSub = m.Subs.Count > 0
    lv.RowH = ch + 2
    lv.W = (widest + If(hasSub, 2, 0)) * cw + MenuPad * 2
    lv.H = m.Items.Count * lv.RowH + 2
    Dim sw = m_screenSurface.W, sh = m_screenSurface.H
    If lv.X + lv.W > sw Then lv.X = Math.Max(0, sw - lv.W)
    If lv.Y + lv.H > sh Then lv.Y = Math.Max(0, sh - lv.H)
  End Sub

  Private Shared Sub MenuRect(scr As Pixel(), x As Integer, y As Integer, w As Integer, h As Integer, c As Pixel)
    Dim sw = m_screenSurface.W, sh = m_screenSurface.H
    For yy = Math.Max(0, y) To Math.Min(sh, y + h) - 1
      For xx = Math.Max(0, x) To Math.Min(sw, x + w) - 1
        scr(yy * sw + xx) = c
      Next
    Next
  End Sub

  Private Shared Sub MenuGlyph(scr As Pixel(), code As Integer, x As Integer, y As Integer, m As MenuDef, c As Pixel)
    Dim face = m_font
    For row = 0 To face.H - 1
      Dim y0 = y + CInt(Math.Floor(row * m.ScaleY)), y1 = y + CInt(Math.Floor((row + 1) * m.ScaleY))
      If y1 <= y0 Then y1 = y0 + 1
      For col = 0 To face.W - 1
        If Not face.IsOn(code, col, row) Then Continue For
        Dim x0 = x + CInt(Math.Floor(col * m.ScaleX)), x1 = x + CInt(Math.Floor((col + 1) * m.ScaleX))
        If x1 <= x0 Then x1 = x0 + 1
        MenuRect(scr, x0, y0, x1 - x0, y1 - y0, c)
      Next
    Next
  End Sub

  ''' <summary>Draws the open menus and follows the mouse in them (called after each frame).</summary>
  Private Shared Sub MenusFrame(scr As Pixel())
    If m_menuOpen.Count = 0 OrElse m_screenSurface Is Nothing Then Return
    Dim mx = Pge.GetMouseX(), my = Pge.GetMouseY()
    Dim pressed = Pge.GetMouse(0).Pressed
    For Each lv In m_menuOpen
      MenuLayout(lv)
    Next
    ' which item is under the mouse, in the topmost menu it is over
    Dim hitLevel = -1, hitItem = 0
    For k = m_menuOpen.Count - 1 To 0 Step -1
      Dim lv = m_menuOpen(k)
      If mx >= lv.X AndAlso mx < lv.X + lv.W AndAlso my >= lv.Y AndAlso my < lv.Y + lv.H Then
        hitLevel = k
        Dim idx = (my - lv.Y - 1) \ lv.RowH + 1
        Dim mm = m_menus(lv.Id)
        If idx >= 1 AndAlso idx <= mm.Items.Count AndAlso mm.Items(idx - 1) <> "-" Then hitItem = idx
        Exit For
      End If
    Next
    If hitLevel >= 0 Then
      Dim lv = m_menuOpen(hitLevel)
      Dim mm = m_menus(lv.Id)
      ' a menu that was opened from an item stays while the mouse is on that item; moving to another item closes it
      Dim child As Integer
      Dim opensChild = hitItem > 0 AndAlso mm.Subs.TryGetValue(hitItem, child) AndAlso m_menus.ContainsKey(child)
      If hitLevel < m_menuOpen.Count - 1 Then
        Dim nextLv = m_menuOpen(hitLevel + 1)
        If Not (opensChild AndAlso nextLv.Id = child) Then m_menuOpen.RemoveRange(hitLevel + 1, m_menuOpen.Count - hitLevel - 1)
      End If
      If opensChild AndAlso m_menuOpen.Count = hitLevel + 1 Then
        m_menuOpen.Add(New MenuLevel With {.Id = child, .X = lv.X + lv.W - 1, .Y = lv.Y + 1 + (hitItem - 1) * lv.RowH})
        MenuLayout(m_menuOpen(m_menuOpen.Count - 1))
      End If
      If pressed AndAlso hitItem > 0 AndAlso Not opensChild Then
        m_lastM = lv.Id : m_lastMI = hitItem
        m_menuOpen.Clear()
        m_menuEvents.Enqueue(1) : m_menuEvents.Enqueue(2)
        Return
      End If
    ElseIf pressed Then
      m_lastMI = 0
      m_menuOpen.Clear()
      m_menuEvents.Enqueue(2)
      Return
    End If
    Dim paper = New Pixel(212, 212, 212), ink = New Pixel(0, 0, 0)
    Dim hotPaper = New Pixel(0, 0, 128), hotInk = New Pixel(255, 255, 255)
    For k = 0 To m_menuOpen.Count - 1
      Dim lv = m_menuOpen(k)
      Dim mm = m_menus(lv.Id)
      Dim cw = Math.Max(1, CInt(Math.Round(m_font.W * mm.ScaleX)))
      MenuRect(scr, lv.X, lv.Y, lv.W, lv.H, ink)
      MenuRect(scr, lv.X + 1, lv.Y + 1, lv.W - 2, lv.H - 2, paper)
      Dim hot = 0
      If k = hitLevel Then
        hot = hitItem
      ElseIf k < m_menuOpen.Count - 1 Then
        Dim childId = m_menuOpen(k + 1).Id
        For Each kv In mm.Subs
          If kv.Value = childId Then hot = kv.Key
        Next
      End If
      For i = 1 To mm.Items.Count
        Dim ry = lv.Y + 1 + (i - 1) * lv.RowH
        Dim text = mm.Items(i - 1)
        If text = "-" Then
          MenuRect(scr, lv.X + 2, ry + lv.RowH \ 2, lv.W - 4, 1, ink)
          Continue For
        End If
        If i = hot Then MenuRect(scr, lv.X + 1, ry, lv.W - 2, lv.RowH, hotPaper)
        Dim x = lv.X + MenuPad
        For Each pc In TextChars(text)
          Dim c = If(i = hot, hotInk, If(pc.Ink >= 0, ColorOf(pc.Ink), ink))
          MenuGlyph(scr, pc.Ch, x, ry + 1, mm, c)
          x += cw
        Next
        If mm.Subs.ContainsKey(i) Then MenuGlyph(scr, AscW(">"c), lv.X + lv.W - MenuPad - cw, ry + 1, mm, If(i = hot, hotInk, ink))
      Next
    Next
  End Sub

End Class
