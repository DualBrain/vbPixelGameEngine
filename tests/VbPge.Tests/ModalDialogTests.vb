#Disable Warning PGEX002 ' the experimental extensions are what is being tested
Imports System.IO
Imports VbPixelGameEngine
Imports VbPixelGameEngine.QuickGui
Imports VbPge.Tests.Harness

' QuickGui's ModalDialog: it hooks the engine's frames, takes over the screen, lists a folder, goes into a folder on a click and up on Backspace, and closes on Escape.
Friend Module ModalDialogTests

  ' The engine's frame number, as the script was last called with it (the program's own frame count stops while the dialog has the frames)
  Private m_engineFrame As Integer

  ' Runs a game on the windowless backend, big enough for the dialog's two 300 x 500 lists; the script sends input at the start of each frame.
  ' Escape is tapped from engine frame closeAt on, because the program's update is not called while the dialog is shown, so the game could not end by itself.
  ' The game ends after <paramref name="frames"/> calls of the program's update.
  Private Function RunDialog(frames As Integer, closeAt As Integer, script As Action(Of IEngineHost, Integer), frame As Action(Of ScriptGame, Integer)) As Sprite
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = frames, .Frame = frame}
    game.Construct(700, 540, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n)
                                                                             m_engineFrame = n
                                                                             script(host, n)
                                                                             Tap(host, n, closeAt, PixelGameEngine.Key.ESCAPE)
                                                                           End Sub), Function() renderer)
    game.Start()
    Return renderer.LastFrame
  End Function

  ' A tap: down for two frames, then up
  Private Sub Tap(host As IEngineHost, n As Integer, start As Integer, key As PixelGameEngine.Key)
    If n = start Then host.UpdateKey(key, True)
    If n = start + 2 Then host.UpdateKey(key, False)
  End Sub

  Public Sub Run()
    Dim root = Path.Combine(Path.GetTempPath(), "vbpge-modal-" & Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory(Path.Combine(root, "alpha"))
    Directory.CreateDirectory(Path.Combine(root, "beta"))
    File.WriteAllText(Path.Combine(root, "a.txt"), "a")
    File.WriteAllText(Path.Combine(root, "b.txt"), "b")
    Try
      Checks(Path.GetFullPath(root).Replace("\"c, "/"c) & "/", root)
    Finally
      Directory.Delete(root, True)
    End Try
  End Sub

  Private Function Same(a As String, b As String) As Boolean
    Return String.Equals(a.Replace("\"c, "/"c), b.Replace("\"c, "/"c), StringComparison.OrdinalIgnoreCase)
  End Function

  Private Sub Checks(rootWithSlash As String, root As String)
    ' Hooked: while the dialog is shown the program's update is not called, and it is again once Escape closes it
    Dim dialog As ModalDialog = Nothing
    Dim userFrames As New List(Of Integer)
    Dim reportedWhileOpen = False, reportedAfter = True
    RunDialog(4, 4, Sub(host, n) Return,
              Sub(g, n)
                userFrames.Add(m_engineFrame)
                If n = 1 Then
                  dialog = New ModalDialog()
                  dialog.ShowFileOpen(root)
                  reportedWhileOpen = dialog.Update()
                End If
                If n = 4 Then reportedAfter = dialog.Update()
              End Sub)
    Check("modal dialog: the program's update runs before the dialog is shown", userFrames.Contains(1))
    Check("modal dialog: ... and is skipped while the dialog is shown", Not userFrames.Contains(2) AndAlso Not userFrames.Contains(3))
    Check("modal dialog: Escape closes it and the program's update runs again from then on", Not dialog.IsOpen AndAlso userFrames.Count = 4 AndAlso userFrames(1) >= 4 AndAlso userFrames(3) = userFrames(1) + 2)
    Check("modal dialog: Update still reports whether it is shown (True while open, False after)", reportedWhileOpen AndAlso Not reportedAfter)

    ' It takes over the screen: what the program drew is wiped, and the two lists are drawn
    Dim shown = RunDialog(2, 4, Sub(host, n) Return,
                          Sub(g, n)
                            If n = 1 Then
                              g.Clear(Presets.Red)
                              Dim d As New ModalDialog()
                              d.ShowFileOpen(root)
                            End If
                          End Sub)
    Check("modal dialog: it clears what was on the screen", shown.GetPixel(695, 535) = Presets.Black)
    Check("modal dialog: ... and draws the folder list and the file list", shown.GetPixel(100, 300) <> Presets.Black AndAlso shown.GetPixel(450, 300) <> Presets.Black)

    ' The path it starts in, and the list of that folder
    Dim started As ModalDialog = Nothing
    Dim missing As String = Nothing
    RunDialog(2, 3, Sub(host, n) Return,
              Sub(g, n)
                If n = 1 Then
                  started = New ModalDialog()
                  started.ShowFileOpen(root)
                  Dim other As New ModalDialog()
                  other.ShowFileOpen(Path.Combine(root, "no-such-folder"))
                  missing = other.CurrentPath
                End If
              End Sub)
    Check("modal dialog: ShowFileOpen starts in the folder it is given, with / between the parts", Same(started.CurrentPath, rootWithSlash) AndAlso Not started.CurrentPath.Contains("\"))
    Check("modal dialog: ... and keeps the root when that folder does not exist", missing = "/")

    ' A click on the second folder goes into it, and Backspace comes back out
    Dim paths As New List(Of String)
    Dim nav As ModalDialog = Nothing
    RunDialog(3, 12, Sub(host, n)
                    If n = 3 Then host.UpdateMouse(30, 35)
                    If n = 4 Then host.UpdateMouseButton(0, True)
                    If n = 6 Then host.UpdateMouseButton(0, False)
                    Tap(host, n, 9, PixelGameEngine.Key.BACK)
                    If nav IsNot Nothing Then paths.Add(nav.CurrentPath)
                  End Sub,
              Sub(g, n)
                If n = 1 Then
                  nav = New ModalDialog()
                  nav.ShowFileOpen(root)
                End If
              End Sub)
    Dim deepest = paths.OrderByDescending(Function(p) p.Length).First()
    Check("modal dialog: it starts in the folder it was shown in", paths.Count > 0 AndAlso Same(paths(0), rootWithSlash))
    Check("modal dialog: a click on the second folder goes into it", deepest.Length > rootWithSlash.Length AndAlso deepest.StartsWith(rootWithSlash, StringComparison.OrdinalIgnoreCase) AndAlso (deepest.EndsWith("/alpha/") OrElse deepest.EndsWith("/beta/")))
    Check("modal dialog: Backspace goes back up to the folder it came from", Same(paths.Last(), rootWithSlash))

    ' Backspace at the top of a drive leaves it where it is (it once asked for the parent of nothing)
    Dim top = Path.GetPathRoot(Path.GetFullPath(root))
    Dim atTop As ModalDialog = Nothing
    Dim failed As Exception = Nothing
    Try
      RunDialog(2, 6, Sub(host, n) Tap(host, n, 3, PixelGameEngine.Key.BACK),
                Sub(g, n)
                  If n = 1 Then
                    atTop = New ModalDialog()
                    atTop.ShowFileOpen(top)
                  End If
                End Sub)
    Catch ex As Exception
      failed = ex
    End Try
    Check("modal dialog: Backspace at the top of a drive does nothing and does not fail", failed Is Nothing AndAlso Same(atTop.CurrentPath, top.TrimEnd("/"c, "\"c) & "/"))
  End Sub

End Module
