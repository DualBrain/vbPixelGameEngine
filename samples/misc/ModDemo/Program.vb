Imports System.IO
Imports VbPixelGameEngine

' A module player in the spirit of MOD4WIN (the Windows tracker player of the 1990s) with a WinAmp style playlist editor.
' Plays Amiga ProTracker modules (.mod) with the ModPlayer extension, on Windows, Linux and (see the Web folder) in a browser.
' It only uses the engine (the mouse, the keyboard, dropped files), so it is the same program on every backend.
'
'   ModDemo [folder or file ...]    without arguments it looks for .mod files next to the program and in the current folder
'
'   Mouse         the buttons play, pause, stop and skip; the list selects (click) and plays (double click), the wheel scrolls
'   Drop files    modules (or a folder of them) dropped on the window join the list (on the web page, ADD or the A key chooses files)
'   Space         pause or play         Left, Right   the previous or next module
'   Up, Down      move in the list      Enter         play the selected module      Delete   remove it from the list
'   I  interpolation on or off (off is the Amiga's rougher, brighter sound)     S   stereo separation: mono, a blend, hard pan
'   N  the pitch of a PAL or an NTSC Amiga (NTSC is 0.9% higher; many PC players use it)     1 to 4   turn a channel off and on
'
' No module is included. Modules are widely shared (modarchive.org has thousands) but each belongs to its composer.

Friend Module Program

  Sub Main(args As String())
    Dim files As New List(Of String)
    Dim places = If(args.Length > 0, args, {AppContext.BaseDirectory, Directory.GetCurrentDirectory()})
    For Each place In places
      If Directory.Exists(place) Then
        files.AddRange(Directory.GetFiles(place, "*.mod", SearchOption.TopDirectoryOnly))
      ElseIf File.Exists(place) Then
        files.Add(place)
      End If
    Next
    Dim game As New ModDemo(files.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Function(f) f, StringComparer.OrdinalIgnoreCase).ToList())
    ' The size is shared with Web\wwwroot\main.js, which opens the file picker for a click on the ADD button
    If game.Construct(ModDemo.W, ModDemo.H, 2, 2) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class ModDemo
  Inherits PixelGameEngine

  Public Const W As Integer = 280
  Public Const H As Integer = 264

  ' Where things are. The playlist's rows are RowH high, ListRows of them show.
  Private Const ListX As Integer = 6, ListY As Integer = 113, ListW As Integer = 256, RowH As Integer = 9, ListRows As Integer = 14
  Private Const BarX As Integer = 264, BarW As Integer = 10
  Private Const ButtonY As Integer = 243 ' the playlist's buttons; the ADD button is at x 6, 28 wide (see main.js)

  Private ReadOnly m_files As List(Of String)
  Private ReadOnly m_decoder As New ModDecoder
  Private ReadOnly m_random As New Random
  Private m_index As Integer = -1 ' the module that plays (or was stopped), -1 for none
  Private m_sel As Integer ' the highlighted row
  Private m_scroll As Integer
  Private m_music As Integer
  Private m_player As ModPlayer
  Private m_audioOk As Boolean
  Private m_interpolate As Boolean = True
  Private m_separation As Integer = 1
  Private m_ntsc As Boolean
  Private m_shuffle As Boolean
  Private m_repeat As Boolean = True
  Private m_failed As Boolean ' the module that was tried is not one this player can play
  Private m_elapsed As Single
  Private m_time As Single
  Private m_clickTime As Single = -10.0F
  Private m_clickRow As Integer = -1
  Private m_dragBar As Boolean
  Private m_status As String = ""
  Private m_statusUntil As Single

  Private Shared ReadOnly Separations As Single() = {0.0F, 0.5F, 1.0F}
  Private Shared ReadOnly SeparationNames As String() = {"MONO", "MIX", "PAN"}

  Private Shared ReadOnly Face As New Pixel(86, 90, 108)
  Private Shared ReadOnly Light As New Pixel(158, 163, 184)
  Private Shared ReadOnly Shade As New Pixel(34, 36, 48)
  Private Shared ReadOnly Back As New Pixel(58, 60, 78)
  Private Shared ReadOnly Gold As New Pixel(222, 196, 120)
  Private Shared ReadOnly Lcd As New Pixel(60, 255, 90)
  Private Shared ReadOnly LcdDim As New Pixel(30, 120, 50)

  Public Sub New(files As List(Of String))
    m_files = files
    AppName = "Module player"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean

    AddHandler m_decoder.Opened, Sub(player) m_player = player
    Sound.AddDecoder(m_decoder)
    ' A module is rendered as it plays, so the queue only has to be deep enough for the sound card (see Sound.vb)
    m_audioOk = Sound.InitialiseAudio(44100, 2, 8, 2048)
    If m_audioOk AndAlso m_files.Count > 0 Then PlayIndex(0)
    Return True

  End Function

  ' ---- Playing -------------------------------------------------------------------------------------------------------

  Private Sub PlayIndex(index As Integer)
    If Not m_audioOk OrElse index < 0 OrElse index >= m_files.Count Then Return
    m_index = index
    m_sel = index
    ShowRow(index)
    Sound.Paused = False ' a new module starts playing, whatever was paused
    Sound.StopAll()
    m_player = Nothing
    m_elapsed = 0.0F
    m_failed = False
    m_music = Sound.LoadMusic(m_files(index))
    If m_music > 0 Then
      m_decoder.StereoSeparation = Separations(m_separation)
      m_decoder.Ntsc = m_ntsc
      m_player = Nothing
      ' Not looped: the player says when the song has ended, and the list goes on to the next module
      Sound.PlaySample(m_music, False, 0.9F)
      ApplySettings()
    Else
      m_failed = True
    End If
  End Sub

  Private Sub StopPlaying()
    Sound.StopAll()
    Sound.Paused = False
    m_player = Nothing
    m_music = 0
    m_elapsed = 0.0F
    m_failed = False
  End Sub

  Private Function Playing() As Boolean
    Return m_player IsNot Nothing
  End Function

  ' The module after the current one, by the list's order or at random. False when the list is at its end and does not repeat.
  Private Function NextIndex(forward As Boolean) As Integer
    If m_files.Count = 0 Then Return -1
    If m_shuffle AndAlso m_files.Count > 1 Then
      Dim i As Integer
      Do
        i = m_random.Next(m_files.Count)
      Loop While i = m_index
      Return i
    End If
    Dim n = m_index + If(forward, 1, -1)
    If n >= m_files.Count Then Return If(m_repeat, 0, -1)
    If n < 0 Then Return If(m_repeat, m_files.Count - 1, 0)
    Return n
  End Function

  Private Sub Skip(forward As Boolean)
    Dim n = NextIndex(forward)
    If n >= 0 Then PlayIndex(n) Else StopPlaying()
  End Sub

  Private Sub ApplySettings()
    Dim p = m_player
    If p Is Nothing Then Return
    p.Interpolate = m_interpolate
    p.StereoSeparation = Separations(m_separation)
    p.Ntsc = m_ntsc
  End Sub

  Private Sub TogglePause()
    If Playing() Then Sound.Paused = Not Sound.Paused
  End Sub

  Private Sub PlayButton()
    If Playing() Then
      Sound.Paused = False
    ElseIf m_files.Count > 0 Then
      PlayIndex(If(m_sel >= 0 AndAlso m_sel < m_files.Count, m_sel, 0))
    End If
  End Sub

  ' ---- The playlist ---------------------------------------------------------------------------------------------------

  Private Sub Say(text As String)
    m_status = text
    m_statusUntil = m_time + 4.0F
  End Sub

  Private Function MaxScroll() As Integer
    Return Math.Max(0, m_files.Count - ListRows)
  End Function

  Private Sub ShowRow(row As Integer)
    If row < m_scroll Then m_scroll = row
    If row >= m_scroll + ListRows Then m_scroll = row - ListRows + 1
    m_scroll = Math.Clamp(m_scroll, 0, MaxScroll())
  End Sub

  Private Sub RemoveSelected()
    If m_sel < 0 OrElse m_sel >= m_files.Count Then Return
    m_files.RemoveAt(m_sel)
    If m_sel = m_index Then
      StopPlaying()
      m_index = -1
    ElseIf m_sel < m_index Then
      m_index -= 1
    End If
    m_sel = Math.Min(m_sel, m_files.Count - 1)
    m_scroll = Math.Clamp(m_scroll, 0, MaxScroll())
  End Sub

  Private Sub ClearList()
    StopPlaying()
    m_files.Clear()
    m_index = -1 : m_sel = 0 : m_scroll = 0
  End Sub

  ' Reorders the list; the module that plays goes on playing and stays marked
  Private Sub Reorder(order As Action)
    Dim current = If(m_index >= 0 AndAlso m_index < m_files.Count, m_files(m_index), Nothing)
    order()
    If current IsNot Nothing Then m_index = m_files.IndexOf(current)
    m_sel = Math.Max(m_index, 0)
    ShowRow(m_sel)
  End Sub

  Private Sub SortList()
    Reorder(Sub() m_files.Sort(Function(a, b) String.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase)))
  End Sub

  Private Sub ShuffleList()
    Reorder(Sub()
              For i = m_files.Count - 1 To 1 Step -1
                Dim j = m_random.Next(i + 1)
                Dim t = m_files(i) : m_files(i) = m_files(j) : m_files(j) = t
              Next
            End Sub)
  End Sub

  ' ---- Drawing helpers -------------------------------------------------------------------------------------------------

  Private Shared Function Inside(x As Integer, y As Integer, rx As Integer, ry As Integer, rw As Integer, rh As Integer) As Boolean
    Return x >= rx AndAlso y >= ry AndAlso x < rx + rw AndAlso y < ry + rh
  End Function

  Private Sub Bevel(x As Integer, y As Integer, w As Integer, h As Integer, down As Boolean)
    FillRect(x, y, w, h, Face)
    DrawLine(x, y, x + w - 1, y, If(down, Shade, Light))
    DrawLine(x, y, x, y + h - 1, If(down, Shade, Light))
    DrawLine(x, y + h - 1, x + w - 1, y + h - 1, If(down, Light, Shade))
    DrawLine(x + w - 1, y, x + w - 1, y + h - 1, If(down, Light, Shade))
  End Sub

  ' A push button; True in the frame it is clicked. A lit button shows its label in green.
  Private Function Button(x As Integer, y As Integer, w As Integer, h As Integer, text As String, Optional lit As Boolean = False) As Boolean
    Dim over = Inside(GetMouseX(), GetMouseY(), x, y, w, h)
    Dim down = over AndAlso GetMouse(0).Held
    Bevel(x, y, w, h, down)
    Dim col = If(lit, Lcd, If(over, Presets.White, Light))
    DrawString(x + (w - text.Length * 8) \ 2 + If(down, 1, 0), y + (h - 8) \ 2 + If(down, 1, 0), text, col)
    Return over AndAlso GetMouse(0).Pressed
  End Function

  Private Sub TitleBar(y As Integer, text As String)
    FillRect(0, y, W, 10, Back)
    For x = 3 To W - 4 Step 2
      DrawLine(x, y + 3, x, y + 3, Gold)
      DrawLine(x, y + 6, x, y + 6, Gold)
    Next
    Dim w2 = text.Length * 8 + 8
    FillRect((W - w2) \ 2, y + 1, w2, 8, Back)
    DrawString((W - text.Length * 8) \ 2, y + 1, text, Gold)
  End Sub

  Private Shared Function Clock(seconds As Single) As String
    Dim s = CInt(seconds)
    Return $"{s \ 60}:{s Mod 60:00}"
  End Function

  Private Shared Function Fit(text As String, chars As Integer) As String
    Return If(text.Length <= chars, text, text.Substring(0, chars))
  End Function

  ' ---- A frame ---------------------------------------------------------------------------------------------------------

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    m_time += elapsedTime
    Clear(Back)

    Dim p = m_player
    If p IsNot Nothing AndAlso Not Sound.Paused Then m_elapsed += elapsedTime
    If p IsNot Nothing AndAlso p.Ended AndAlso Not Sound.Paused Then Skip(True) : p = m_player

    HandleKeys()

    DrawPlayer(p)
    DrawPlaylist()

    Return True

  End Function

  Private Sub HandleKeys()

    If GetKey(Key.SPACE).Pressed Then TogglePause()
    If GetKey(Key.RIGHT).Pressed Then Skip(True)
    If GetKey(Key.LEFT).Pressed Then Skip(False)
    If GetKey(Key.I).Pressed Then m_interpolate = Not m_interpolate : ApplySettings()
    If GetKey(Key.S).Pressed Then m_separation = (m_separation + 1) Mod Separations.Length : ApplySettings()
    If GetKey(Key.N).Pressed Then m_ntsc = Not m_ntsc : ApplySettings()
    ' 1 to 4 turn a channel off and on, to listen to one part
    For c = 0 To 3
      If GetKey(CType(Key.K1 + c, Key)).Pressed AndAlso m_player IsNot Nothing Then m_player.ChannelMuted(c) = Not m_player.ChannelMuted(c)
    Next

    If GetKey(Key.DOWN).Pressed AndAlso m_sel < m_files.Count - 1 Then m_sel += 1 : ShowRow(m_sel)
    If GetKey(Key.UP).Pressed AndAlso m_sel > 0 Then m_sel -= 1 : ShowRow(m_sel)
    If GetKey(Key.ENTER).Pressed Then PlayIndex(m_sel)
    If GetKey(Key.DEL).Pressed Then RemoveSelected()
    If GetKey(Key.A).Pressed Then Say("Drop modules on the window")

    Dim wheel = GetMouseWheel
    If wheel <> 0 Then m_scroll = Math.Clamp(m_scroll - Math.Sign(wheel) * 3, 0, MaxScroll())

  End Sub

  Private Sub DrawPlayer(p As ModPlayer)

    TitleBar(0, "MODULE PLAYER")

    ' The display: time, position, the module's name and a meter for each channel
    FillRect(6, 13, 268, 54, Presets.Black)
    DrawRect(6, 13, 268, 54, Shade)
    Dim shown = If(Sound.Paused AndAlso (CInt(m_time * 2) And 1) = 0, LcdDim, Lcd)
    DrawString(10, 17, Clock(m_elapsed), shown, 2)

    If Not m_audioOk Then
      DrawString(10, 52, "No sound output could be opened.", Presets.Red)
    ElseIf m_files.Count = 0 Then
      DrawString(10, 52, "Drop .mod files on the window", Presets.Grey)
    ElseIf m_failed Then
      DrawString(10, 52, "Not a 4 channel module", Presets.Red)
    ElseIf p IsNot Nothing Then
      DrawString(96, 17, $"ORD {p.Order + 1:00}/{p.Song.Orders.Length:00} ROW {p.Row:00}", Lcd)
      DrawString(96, 27, $"SPD {p.Speed} TMP {p.Tempo}", Lcd)
      DrawString(96, 37, $"{If(m_ntsc, "NTSC", "PAL")} {SeparationNames(m_separation)}{If(m_interpolate, " INT", "")}", LcdDim)
      DrawString(10, 52, Fit(If(p.Song.Title.Length > 0, p.Song.Title, Path.GetFileNameWithoutExtension(m_files(m_index))), 32), Presets.White)
      For c = 0 To 3
        Dim x = 232 + c * 10
        Dim level = CInt(p.ChannelLevel(c) * 30)
        Dim muted = p.ChannelMuted(c)
        FillRect(x, 47 - level, 7, level, If(muted, Presets.DarkGrey, If(c = 0 OrElse c = 3, Presets.Cyan, Presets.Orange)))
        DrawRect(x - 1, 16, 8, 32, Shade)
      Next
    ElseIf m_index >= 0 Then
      DrawString(10, 52, Fit(Path.GetFileName(m_files(m_index)), 32), Presets.Grey)
    End If

    ' The transport
    Dim ty = 71
    If Button(6, ty, 22, 11, "|<") Then Skip(False)
    If Button(30, ty, 22, 11, ">", Playing() AndAlso Not Sound.Paused) Then PlayButton()
    If Button(54, ty, 22, 11, "||", Sound.Paused) Then TogglePause()
    If Button(78, ty, 22, 11, "[]") Then StopPlaying()
    If Button(102, ty, 22, 11, ">|") Then Skip(True)
    If Button(130, ty, 24, 11, "INT", m_interpolate) Then m_interpolate = Not m_interpolate : ApplySettings()
    If Button(156, ty, 30, 11, SeparationNames(m_separation)) Then m_separation = (m_separation + 1) Mod Separations.Length : ApplySettings()
    If Button(188, ty, 28, 11, If(m_ntsc, "NTS", "PAL")) Then m_ntsc = Not m_ntsc : ApplySettings()
    If Button(218, ty, 24, 11, "SHF", m_shuffle) Then m_shuffle = Not m_shuffle
    If Button(244, ty, 24, 11, "REP", m_repeat) Then m_repeat = Not m_repeat

    ' The channels: a click turns one off, to listen to the others
    DrawString(6, 88, "CH", Presets.Grey)
    For c = 0 To 3
      Dim muted = p IsNot Nothing AndAlso p.ChannelMuted(c)
      If Button(26 + c * 16, 85, 14, 11, (c + 1).ToString(), p IsNot Nothing AndAlso Not muted) AndAlso p IsNot Nothing Then p.ChannelMuted(c) = Not muted
    Next
    DrawString(96, 88, "Space pause  <- -> skip", Presets.Grey)

  End Sub

  Private Sub DrawPlaylist()

    TitleBar(100, "PLAYLIST EDITOR")

    FillRect(ListX, ListY, ListW, ListRows * RowH, Presets.Black)
    FillRect(BarX, ListY, BarW, ListRows * RowH, Shade)
    DrawRect(ListX - 1, ListY - 1, ListW + 2 + BarW + 2, ListRows * RowH + 2, Shade)

    Dim mx = GetMouseX(), my = GetMouseY()
    Dim left = GetMouse(0)

    ' Click selects a row, a second click on it soon after plays it
    If left.Pressed AndAlso Inside(mx, my, ListX, ListY, ListW, ListRows * RowH) Then
      Dim row = m_scroll + (my - ListY) \ RowH
      If row < m_files.Count Then
        If row = m_clickRow AndAlso m_time - m_clickTime < 0.4F Then
          PlayIndex(row)
          m_clickRow = -1
        Else
          m_sel = row
          m_clickRow = row
          m_clickTime = m_time
        End If
      End If
    End If

    ' The scroll bar: drag the thumb, or click in the track
    Dim thumbH = If(m_files.Count <= ListRows, ListRows * RowH, Math.Max(10, ListRows * RowH * ListRows \ m_files.Count))
    If left.Pressed AndAlso Inside(mx, my, BarX, ListY, BarW, ListRows * RowH) Then m_dragBar = True
    If Not left.Held Then m_dragBar = False
    If m_dragBar AndAlso MaxScroll() > 0 Then
      Dim fraction = Math.Clamp((my - ListY - thumbH / 2.0) / (ListRows * RowH - thumbH), 0.0, 1.0)
      m_scroll = CInt(fraction * MaxScroll())
    End If
    m_scroll = Math.Clamp(m_scroll, 0, MaxScroll())
    Dim thumbY = If(MaxScroll() = 0, 0, (ListRows * RowH - thumbH) * m_scroll \ MaxScroll())
    Bevel(BarX, ListY + thumbY, BarW, thumbH, m_dragBar)

    For r = 0 To ListRows - 1
      Dim i = m_scroll + r
      If i >= m_files.Count Then Exit For
      Dim y = ListY + r * RowH
      If i = m_sel Then FillRect(ListX, y, ListW, RowH, New Pixel(30, 50, 110))
      Dim playing = i = m_index
      Dim col = If(playing, Presets.White, Lcd)
      Dim time = If(playing AndAlso m_player IsNot Nothing, Clock(m_elapsed), "")
      DrawString(ListX + 1, y + 1, Fit($"{i + 1}. {Path.GetFileName(m_files(i))}", ListW \ 8 - 6), col)
      If time.Length > 0 Then DrawString(ListX + ListW - time.Length * 8 - 1, y + 1, time, col)
    Next

    ' The buttons under the list
    If Button(6, ButtonY, 28, 11, "ADD") Then Say("Drop modules on the window")
    If Button(36, ButtonY, 28, 11, "REM") Then RemoveSelected()
    If Button(66, ButtonY, 28, 11, "CLR") Then ClearList()
    If Button(96, ButtonY, 34, 11, "SORT") Then SortList()
    If Button(132, ButtonY, 34, 11, "RND") Then ShuffleList()

    Dim text = If(m_time < m_statusUntil, m_status, $"{m_files.Count} module{If(m_files.Count = 1, "", "s")}")
    DrawString(W - 6 - text.Length * 8, ButtonY + 2, text, Presets.Grey)

  End Sub

  ' ---- Dropped files ---------------------------------------------------------------------------------------------------

  ' Modules dropped on the window (or the folders they are in) join the list. A module is a file ending in .mod, or the Amiga
  ' way round, starting with "mod." (mod.songname). When nothing is playing the first of them starts.
  Protected Overrides Sub OnUserFilesDropped(files As String())

    Dim first As String = Nothing
    Dim added = 0
    For Each dropped In files
      Dim found As IEnumerable(Of String) = If(Directory.Exists(dropped), Directory.GetFiles(dropped), {dropped})
      For Each path In found.OrderBy(Function(f) f, StringComparer.OrdinalIgnoreCase)
        Dim name = IO.Path.GetFileName(path)
        If Not (name.EndsWith(".mod", StringComparison.OrdinalIgnoreCase) OrElse name.StartsWith("mod.", StringComparison.OrdinalIgnoreCase)) Then Continue For
        If Not m_files.Contains(path, StringComparer.OrdinalIgnoreCase) Then m_files.Add(path) : added += 1
        If first Is Nothing Then first = path
      Next
    Next

    If first Is Nothing Then
      Say("No .mod files in that")
      Return
    End If
    Say($"Added {added}")
    If m_audioOk AndAlso Not Playing() Then PlayIndex(m_files.FindIndex(Function(f) String.Equals(f, first, StringComparison.OrdinalIgnoreCase)))

  End Sub

  Protected Overrides Function OnUserDestroy() As Boolean
    Sound.DestroyAudio()
    Return True
  End Function

End Class
