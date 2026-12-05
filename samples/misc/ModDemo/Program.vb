Imports System.IO
Imports VbPixelGameEngine

' Plays Amiga ProTracker modules (.mod) with the ModPlayer extension.
'
'   ModDemo [folder or file ...]    without arguments it looks for .mod files next to the program and in the current folder
'
'   Left, Right   the previous or next module
'   I             interpolation on or off (off is the Amiga's rougher, brighter sound)
'   S             stereo separation: mono, a blend, the Amiga's hard pan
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
    If game.Construct(320, 200, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class ModDemo
  Inherits PixelGameEngine

  Private ReadOnly m_files As List(Of String)
  Private ReadOnly m_decoder As New ModDecoder
  Private m_index As Integer
  Private m_music As Integer
  Private m_player As ModPlayer
  Private m_audioOk As Boolean
  Private m_interpolate As Boolean = True
  Private m_separation As Integer = 1

  Private Shared ReadOnly Separations As Single() = {0.0F, 0.5F, 1.0F}
  Private Shared ReadOnly SeparationNames As String() = {"mono", "blend", "hard pan"}

  Public Sub New(files As List(Of String))
    m_files = files
    AppName = "Module player"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean

    AddHandler m_decoder.Opened, Sub(player) m_player = player
    Sound.AddDecoder(m_decoder)
    ' A module is rendered as it plays, so the queue only has to be deep enough for the sound card (see Sound.vb)
    m_audioOk = Sound.InitialiseAudio(44100, 2, 8, 2048)
    If m_audioOk AndAlso m_files.Count > 0 Then PlayCurrent()
    Return True

  End Function

  Private Sub PlayCurrent()
    Sound.StopAll()
    m_player = Nothing
    m_music = Sound.LoadMusic(m_files(m_index))
    If m_music > 0 Then
      m_decoder.StereoSeparation = Separations(m_separation)
      m_player = Nothing
      Sound.PlaySample(m_music, True, 0.9F)
      ApplySettings()
    End If
  End Sub

  Private Sub ApplySettings()
    Dim p = m_player
    If p Is Nothing Then Return
    p.Interpolate = m_interpolate
    p.StereoSeparation = Separations(m_separation)
  End Sub

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    Clear(Presets.VeryDarkGrey)
    DrawString(10, 8, "Module player", Presets.White)

    If Not m_audioOk Then
      DrawString(10, 30, "No sound output could be opened.", Presets.White)
      Return True
    End If
    If m_files.Count = 0 Then
      DrawString(10, 30, "No .mod files found.", Presets.White)
      DrawString(10, 44, "Run ModDemo <folder or file>.", Presets.Grey)
      Return True
    End If

    If GetKey(Key.RIGHT).Pressed Then m_index = (m_index + 1) Mod m_files.Count : PlayCurrent()
    If GetKey(Key.LEFT).Pressed Then m_index = (m_index + m_files.Count - 1) Mod m_files.Count : PlayCurrent()
    If GetKey(Key.I).Pressed Then m_interpolate = Not m_interpolate : ApplySettings()
    If GetKey(Key.S).Pressed Then m_separation = (m_separation + 1) Mod Separations.Length : ApplySettings()

    DrawString(10, 24, $"{m_index + 1}/{m_files.Count}  {Path.GetFileName(m_files(m_index))}", Presets.Yellow)

    Dim p = m_player
    If m_music <= 0 OrElse p Is Nothing Then
      DrawString(10, 44, "Not a 4 channel module.", Presets.Red)
    Else
      DrawString(10, 40, p.Song.Title, Presets.White)
      DrawString(10, 54, $"order {p.Order + 1}/{p.Song.Orders.Length}  row {p.Row:00}  speed {p.Speed}  tempo {p.Tempo}", Presets.Grey)

      ' The four channels: 1 and 4 come out on the left, 2 and 3 on the right
      For c = 0 To 3
        Dim x = 10 + c * 40
        Dim level = CInt(p.ChannelLevel(c) * 60)
        FillRect(x, 130 - level, 30, level, If(c = 0 OrElse c = 3, Presets.Cyan, Presets.Orange))
        DrawRect(x, 70, 30, 60, Presets.DarkGrey)
        DrawString(x + 11, 134, (c + 1).ToString(), Presets.Grey)
      Next

      ' The samples the composer named, which is often where the credits are
      Dim y = 70
      For Each smp In p.Song.Samples
        If smp.Name.Length > 3 AndAlso y < 172 Then
          DrawString(180, y, smp.Name.Substring(0, Math.Min(18, smp.Name.Length)), Presets.DarkGrey)
          y += 9
        End If
      Next
    End If

    DrawString(10, 160, "Left/Right: module", Presets.White)
    DrawString(10, 172, "I: interpolation " & If(m_interpolate, "(on)", "(off)"), Presets.White)
    DrawString(10, 184, "S: stereo " & SeparationNames(m_separation), Presets.White)

    Return True

  End Function

  Protected Overrides Function OnUserDestroy() As Boolean
    Sound.DestroyAudio()
    Return True
  End Function

End Class
