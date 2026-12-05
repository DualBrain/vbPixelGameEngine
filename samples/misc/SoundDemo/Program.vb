Imports VbPixelGameEngine

' Shows the Sound extension without needing any sound files:
'   A S D F G H J K  play notes through the user synth function (hold a key; it is a simple sine)
'   Space            plays a ping, a wave that is built in memory and loaded with LoadAudioSample
'   L                starts or stops a looping hum (another generated wave)
'   T                switches a filter on or off; it softens everything that is playing
'   X                stops every sample
' The scope at the bottom is the mixed sound, as it reaches the filter function.

Friend Module Program

  Sub Main()
    Dim game As New SoundDemo
    If game.Construct(320, 200, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class SoundDemo
  Inherits PixelGameEngine

  Private Const SampleRate As Integer = 44100

  Private Shared ReadOnly NoteKeys As Key() = {Key.A, Key.S, Key.D, Key.F, Key.G, Key.H, Key.J, Key.K}
  Private Shared ReadOnly NoteNames As String() = {"C", "D", "E", "F", "G", "A", "B", "C"}
  Private Shared ReadOnly NoteFrequencies As Double() = {261.63, 293.66, 329.63, 349.23, 392.0, 440.0, 493.88, 523.25}

  ' The synth runs on the audio thread: the game thread only writes the targets
  Private ReadOnly m_target(NoteKeys.Length - 1) As Single
  Private ReadOnly m_level(NoteKeys.Length - 1) As Single
  Private ReadOnly m_phase(NoteKeys.Length - 1) As Double

  Private ReadOnly m_scope(255) As Single
  Private m_scopeIndex As Integer
  Private m_lowPass As Single
  Private m_filterOn As Boolean

  Private m_audioOk As Boolean
  Private m_ping As Integer
  Private m_hum As Integer
  Private m_humPlaying As Boolean

  Protected Overrides Function OnUserCreate() As Boolean

    ' 6 blocks of 1024 samples keep about 140 ms of sound queued. Windows' waveOut breaks up when less than about
    ' 100 ms is queued, so this is the shallowest queue that is safe everywhere; the price is that a key press is heard
    ' that much later. A game that needs a quicker response can try a smaller queue on the systems it targets.
    m_audioOk = Sound.InitialiseAudio(SampleRate, 1, 6, 1024)
    If Not m_audioOk Then Return True ' the window still opens, and says why there is no sound

    m_ping = Sound.LoadAudioSample(MakeWave(0.4, Function(t) Math.Sin(2 * Math.PI * 880 * t) * Math.Exp(-9 * t) * 1.0))
    ' 110 cycles in exactly one second, so the loop has no seam
    m_hum = Sound.LoadAudioSample(MakeWave(1.0, Function(t) (Math.Sin(2 * Math.PI * 110 * t) + 0.4 * Math.Sin(2 * Math.PI * 220 * t) + 0.2 * Math.Sin(2 * Math.PI * 330 * t)) * 0.6))

    Sound.SetUserSynthFunction(AddressOf Synth)
    Sound.SetUserFilterFunction(AddressOf Filter)

    Return True

  End Function

  Protected Overrides Function OnUserDestroy() As Boolean
    Sound.DestroyAudio()
    Return True
  End Function

  ' (channel, time, time step) -> the notes that are being held
  Private Function Synth(channel As Integer, time As Single, timeStep As Single) As Single

    Dim sum = 0.0F
    For i = 0 To NoteKeys.Length - 1
      ' A short attack and a longer release stop the keys clicking
      Dim rate = If(m_target(i) > m_level(i), timeStep / 0.005F, timeStep / 0.08F)
      m_level(i) += Math.Clamp(m_target(i) - m_level(i), -rate, rate)
      If m_level(i) > 0.0F Then
        m_phase(i) = (m_phase(i) + 2 * Math.PI * NoteFrequencies(i) * timeStep) Mod (2 * Math.PI)
        sum += CSng(Math.Sin(m_phase(i))) * m_level(i) * 0.4F
      End If
    Next
    Return sum

  End Function

  ' (channel, time, the mixed sample) -> the sample to play
  Private Function Filter(channel As Integer, time As Single, mixed As Single) As Single

    ' A soft clip keeps loud chords from distorting harshly (the engine's own limit is a hard one)
    Dim result = CSng(Math.Tanh(mixed))
    If m_filterOn Then
      m_lowPass += (result - m_lowPass) * 0.08F
      result = m_lowPass
    End If

    m_scope(m_scopeIndex) = result
    m_scopeIndex = (m_scopeIndex + 1) Mod m_scope.Length
    Return result

  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    Clear(Presets.VeryDarkGrey)

    If Not m_audioOk Then
      DrawString(10, 10, "No sound output could be opened.", Presets.White)
      DrawString(10, 24, "On Linux this needs libasound2.", Presets.Grey)
      Return True
    End If

    For i = 0 To NoteKeys.Length - 1
      m_target(i) = If(GetKey(NoteKeys(i)).Held, 1.0F, 0.0F)
    Next
    If GetKey(Key.SPACE).Pressed Then Sound.PlaySample(m_ping)
    If GetKey(Key.L).Pressed Then
      m_humPlaying = Not m_humPlaying
      If m_humPlaying Then Sound.PlaySample(m_hum, True) Else Sound.StopSample(m_hum)
    End If
    If GetKey(Key.T).Pressed Then m_filterOn = Not m_filterOn
    If GetKey(Key.X).Pressed Then
      Sound.StopAll()
      m_humPlaying = False
    End If

    DrawString(10, 8, "Sound demo", Presets.White)

    ' The keyboard
    For i = 0 To NoteKeys.Length - 1
      Dim x = 10 + i * 36
      Dim held = m_target(i) > 0.0F
      FillRect(x, 28, 32, 40, If(held, Presets.Yellow, Presets.White))
      DrawRect(x, 28, 32, 40, Presets.Black)
      DrawString(x + 12, 40, NoteKeys(i).ToString(), Presets.Black)
      DrawString(x + 12, 54, NoteNames(i), Presets.DarkGrey)
    Next

    DrawString(10, 82, "Space: ping", Presets.White)
    DrawString(10, 94, "L: hum " & If(m_humPlaying, "(on)", "(off)"), Presets.White)
    DrawString(10, 106, "T: soften " & If(m_filterOn, "(on)", "(off)"), Presets.White)
    DrawString(10, 118, "X: stop all", Presets.White)

    ' The scope: the last 256 samples that were mixed, oldest on the left
    Dim top = 140
    DrawRect(10, top, 256, 50, Presets.DarkGrey)
    Dim previousY = top + 25
    For x = 0 To 255
      Dim v = m_scope((m_scopeIndex + x) Mod m_scope.Length)
      Dim y = top + 25 - CInt(Math.Clamp(v, -1.0F, 1.0F) * 24)
      If x > 0 Then DrawLine(10 + x - 1, previousY, 10 + x, y, Presets.Green)
      previousY = y
    Next

    Return True

  End Function

  ' Builds a mono 16-bit wave of the given length: f gives each sample from its time in seconds
  Private Shared Function MakeWave(seconds As Double, f As Func(Of Double, Double)) As Byte()

    Dim frames = CInt(seconds * SampleRate)
    Using ms As New IO.MemoryStream, w As New IO.BinaryWriter(ms)
      w.Write(Text.Encoding.ASCII.GetBytes("RIFF"))
      w.Write(36 + frames * 2)
      w.Write(Text.Encoding.ASCII.GetBytes("WAVEfmt "))
      w.Write(16)
      w.Write(CShort(1))               ' PCM
      w.Write(CShort(1))               ' mono
      w.Write(SampleRate)
      w.Write(SampleRate * 2)
      w.Write(CShort(2))
      w.Write(CShort(16))
      w.Write(Text.Encoding.ASCII.GetBytes("data"))
      w.Write(frames * 2)
      For i = 0 To frames - 1
        w.Write(CShort(Fix(Math.Clamp(f(i / CDbl(SampleRate)), -1.0, 1.0) * 32767.0)))
      Next
      Return ms.ToArray()
    End Using

  End Function

End Class
