Imports System.IO
Imports VbPixelGameEngine

' Plays MP3 files, to show how to teach the sound engine a format it does not have: Mp3Decoder.vb is an IAudioDecoder that
' wraps NLayer, a decoder written entirely in managed code. The library itself has no MP3 support (so that no game carries a
' decoder it does not use); a game that wants it adds a decoder like this one, and Sound.LoadMusic then plays MP3 like WAV.
' NLayer compiles into the program, so the result still publishes as one native AOT executable with no files beside it.
'
'   Mp3Demo [folder or file ...]    without arguments it looks for .mp3 files next to the program and in the current folder
'
'   Left, Right   the previous or next file
'   Space         plays the current file again from the start
'
' No MP3 is included.

Friend Module Program

  Sub Main(args As String())
    Dim files As New List(Of String)
    Dim places = If(args.Length > 0, args, {AppContext.BaseDirectory, Directory.GetCurrentDirectory()})
    For Each place In places
      If Directory.Exists(place) Then
        files.AddRange(Directory.GetFiles(place, "*.mp3", SearchOption.TopDirectoryOnly))
      ElseIf File.Exists(place) Then
        files.Add(place)
      End If
    Next
    Dim game As New Mp3Demo(files.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Function(f) f, StringComparer.OrdinalIgnoreCase).ToList())
    If game.Construct(320, 200, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class Mp3Demo
  Inherits PixelGameEngine

  Private ReadOnly m_files As List(Of String)
  Private ReadOnly m_clock As New Stopwatch
  Private ReadOnly m_scope(255) As Single
  Private m_scopeIndex As Integer
  Private m_peak As Single
  Private m_index As Integer
  Private m_music As Integer
  Private m_audioOk As Boolean

  Public Sub New(files As List(Of String))
    m_files = files
    AppName = "MP3 player"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean

    ' This one line is all it takes to add a format
    Sound.AddDecoder(New Mp3Decoder)

    ' Music has no need for quick response, and Windows' waveOut breaks up when less than about 100 ms is queued
    m_audioOk = Sound.InitialiseAudio(44100, 2, 8, 4096)
    If m_audioOk Then
      Sound.SetUserFilterFunction(AddressOf Filter)
      If m_files.Count > 0 Then PlayCurrent()
    End If
    Return True

  End Function

  ' Runs on the audio thread for every sample that is played, and here only watches
  Private Function Filter(channel As Integer, time As Single, mixed As Single) As Single
    If channel = 0 Then
      m_scope(m_scopeIndex) = mixed
      m_scopeIndex = (m_scopeIndex + 1) Mod m_scope.Length
    End If
    m_peak = Math.Max(m_peak, Math.Abs(mixed))
    Return mixed
  End Function

  Private Sub PlayCurrent()
    Sound.StopAll()
    m_music = Sound.LoadMusic(m_files(m_index))
    If m_music > 0 Then
      Sound.PlaySample(m_music, True, 0.9F)
      m_clock.Restart()
    End If
  End Sub

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    Clear(Presets.VeryDarkGrey)
    DrawString(10, 8, "MP3 player", Presets.White)

    If Not m_audioOk Then
      DrawString(10, 30, "No sound output could be opened.", Presets.White)
      Return True
    End If
    If m_files.Count = 0 Then
      DrawString(10, 30, "No .mp3 files found.", Presets.White)
      DrawString(10, 44, "Run Mp3Demo <folder or file>.", Presets.Grey)
      Return True
    End If

    If GetKey(Key.RIGHT).Pressed Then m_index = (m_index + 1) Mod m_files.Count : PlayCurrent()
    If GetKey(Key.LEFT).Pressed Then m_index = (m_index + m_files.Count - 1) Mod m_files.Count : PlayCurrent()
    If GetKey(Key.SPACE).Pressed Then PlayCurrent()

    DrawString(10, 24, $"{m_index + 1}/{m_files.Count}  {Path.GetFileName(m_files(m_index))}", Presets.Yellow)

    If m_music <= 0 Then
      DrawString(10, 44, "Not a file the decoder can play.", Presets.Red)
    Else
      Dim t = m_clock.Elapsed
      DrawString(10, 44, $"{CInt(Math.Floor(t.TotalMinutes))}:{t.Seconds:00}", Presets.White)

      ' A level meter that falls back, and the scope: the last 256 samples that were mixed
      Dim level = CInt(Math.Min(m_peak, 1.0F) * 300)
      m_peak *= 0.9F
      FillRect(10, 64, level, 8, If(level > 270, Presets.Red, Presets.Green))
      DrawRect(10, 64, 300, 8, Presets.DarkGrey)

      Dim top = 90
      DrawRect(10, top, 256, 50, Presets.DarkGrey)
      Dim previousY = top + 25
      For x = 0 To 255
        Dim v = m_scope((m_scopeIndex + x) Mod m_scope.Length)
        Dim y = top + 25 - CInt(Math.Clamp(v, -1.0F, 1.0F) * 24)
        If x > 0 Then DrawLine(10 + x - 1, previousY, 10 + x, y, Presets.Green)
        previousY = y
      Next
    End If

    DrawString(10, 160, "Left/Right: file", Presets.White)
    DrawString(10, 172, "Space: play again", Presets.White)

    Return True

  End Function

  Protected Overrides Function OnUserDestroy() As Boolean
    Sound.DestroyAudio()
    Return True
  End Function

End Class
