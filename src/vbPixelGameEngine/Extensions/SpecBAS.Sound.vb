Imports System
Imports System.Collections.Concurrent
Imports System.IO

' SpecBAS's sound: BEEP, and the SAMPLE banks with SAMPLE PLAY and CHANNEL STOP.
'
' The sound itself goes through the engine's own Sound class (the software mixer), started the first time something is played. A BEEP is made as
' a short run of samples and queued on the user synth, so beeps follow one another without gaps; BEEPQUEUED says how much is still waiting, for a
' program that wants to hold back (a BEEP in SpecBAS does not return until it has finished). A sample bank holds raw samples that can be poked, or a
' WAV file; SAMPLEPLAY builds a WAV from it at the rate asked for and plays that.
Partial Public Class SpecBAS

  Private Const BeepRate As Integer = 44100
  ' SpecBAS's tones are full scale square waves, which are painfully loud
  Private Const BeepHeadroom As Double = 0.25

  Private Shared m_audioTried As Boolean
  Private Shared m_audioOk As Boolean
  Private Shared ReadOnly m_beepQueue As New ConcurrentQueue(Of Short())
  Private Shared m_beepCurrent As Short()
  Private Shared m_beepPos As Integer
  Private Shared m_beepQueued As Long

  Private Class SampleBank
    Friend Data As Byte()
    Friend Rate As Integer
    Friend Bits As Integer
    Friend Channels As Integer
    Friend Version As Integer
    Friend ReadOnly Loaded As New Dictionary(Of String, Integer)
  End Class

  Private Shared ReadOnly m_banks As New List(Of SampleBank)

  Private Shared Function EnsureAudio() As Boolean
    If Not m_audioTried Then
      m_audioTried = True
      Try
        m_audioOk = VbPixelGameEngine.Sound.InitialiseAudio()
        If m_audioOk Then VbPixelGameEngine.Sound.SetUserSynthFunction(AddressOf BeepSynth)
      Catch ex As Exception
        m_audioOk = False
      End Try
    End If
    Return m_audioOk
  End Function

  Private Shared Function BeepSynth(channel As Integer, globalTime As Single, timeStep As Single) As Single
    If channel <> 0 Then Return 0.0F
    Dim v = PlaySynthSample()
    If m_beepCurrent Is Nothing OrElse m_beepPos >= m_beepCurrent.Length Then
      m_beepCurrent = Nothing
      If Not m_beepQueue.TryDequeue(m_beepCurrent) Then Return v
      m_beepPos = 0
    End If
    v += m_beepCurrent(m_beepPos) / 32768.0F
    m_beepPos += 1
    Threading.Interlocked.Decrement(m_beepQueued)
    Return v
  End Function

  ''' <summary>Seconds of BEEP sound that are still waiting to be heard (0 when nothing can be played).</summary>
  Public Shared Function BEEPQUEUED() As Double
    If Not m_audioOk Then Return 0.0
    Return Math.Max(0L, Threading.Interlocked.Read(m_beepQueued)) / BeepRate
  End Function

  ''' <summary>The pitch of a note name ("c", "C#3", "e$1") in semitones above middle C: lower case is the octave of middle C, upper case the one above.</summary>
  Public Shared Function NOTEPITCH(name As String) As Double
    Dim s = name.Trim()
    If s.StartsWith("!") Then s = s.Substring(1)
    If s.Length < 1 Then Return 0.0
    Dim c = s(0)
    Dim semi As Integer
    Dim tones() As Integer = {0, 2, 4, 5, 7, 9, 11}
    Select Case c
      Case "c"c To "g"c : semi = tones(AscW(c) - AscW("c"c))
      Case "a"c, "b"c : semi = 9 + 2 * (AscW(c) - AscW("a"c))
      Case "C"c To "G"c : semi = tones(AscW(c) - AscW("C"c)) + 12
      Case "A"c, "B"c : semi = 21 + 2 * (AscW(c) - AscW("A"c))
      Case Else : Return 0.0
    End Select
    Dim octave = 5
    Dim i = 1
    If i < s.Length AndAlso s(i) = "$"c Then semi -= 1 : i += 1
    If i < s.Length AndAlso s(i) = "#"c Then semi += 1 : i += 1
    If i < s.Length AndAlso Char.IsDigit(s(i)) Then octave = AscW(s(i)) - AscW("0"c)
    Return semi + (octave - 5) * 12
  End Function

  ''' <summary>BEEP duration, pitch: a tone of the given length in seconds, the pitch in semitones above middle C. It is queued after any beep still playing.</summary>
  Public Shared Sub BEEP(seconds As Double, pitch As Double)
    BEEP(seconds, pitch, Nothing)
  End Sub

  Public Shared Sub BEEP(seconds As Double, note As String)
    BEEP(seconds, NOTEPITCH(note), Nothing)
  End Sub

  Public Shared Sub BEEP(seconds As Double, note As String, format As Double())
    BEEP(seconds, NOTEPITCH(note), format)
  End Sub

  ''' <summary>BEEP with FORMAT: wave (0 square, 1 sine, 2 sawtooth, 3 triangle), attack, decay (seconds), sustain (0 to 1), release (seconds), noise (0 to 1), roughness (0 to 1).</summary>
  Public Shared Sub BEEP(seconds As Double, pitch As Double, format As Double())
    If Not EnsureAudio() Then Return
    If seconds <= 0 Then Return
    Dim f = If(format IsNot Nothing AndAlso format.Length >= 7, format, New Double() {0, 0, 0, 1, 0, 0, 0})
    Dim hz = 220.0 * Math.Pow(2.0, 0.25) * Math.Pow(2.0, pitch / 12.0)
    Dim buf = RenderBeep(seconds, hz, CInt(f(0)), f(1), f(2), f(3), f(4), f(5), f(6))
    If buf.Length = 0 Then Return
    Threading.Interlocked.Add(m_beepQueued, buf.Length)
    m_beepQueue.Enqueue(buf)
  End Sub

  Private Shared Function RenderBeep(seconds As Double, hz As Double, wave As Integer, attack As Double, decay As Double, sustain As Double,
                                     release As Double, noise As Double, roughness As Double) As Short()
    Dim n = CInt(Math.Round(seconds * BeepRate))
    Dim buf(Math.Max(0, n) - 1) As Short
    If n <= 0 Then Return buf
    Dim sa = CInt(Math.Round(attack * BeepRate))
    Dim sd = CInt(Math.Round(decay * BeepRate))
    Dim sr = Math.Max(CInt(Math.Round(release * BeepRate)), 16)
    Dim gotAdsr = attack <> 0 OrElse decay <> 0 OrElse release <> 0 OrElse sustain <> 1
    Dim rnd As New Random(12345)
    Dim phase = 0.0
    Dim rough = roughness * Math.PI
    Dim declick = Math.Min(44, n \ 4)
    For i = 0 To n - 1
      Dim s As Double
      Select Case wave
        Case 1 : s = Math.Sin(phase)
        Case 2 : s = phase / Math.PI - 1
        Case 3 : s = If(phase < Math.PI, -1 + 2 / Math.PI * phase, 3 - 2 / Math.PI * phase)
        Case Else : s = If(phase < Math.PI, 1.0, -1.0)
      End Select
      If noise <> 0 Then s = s * (1 - noise) + (rnd.NextDouble() - 0.5) * noise * 2
      If gotAdsr Then
        Dim e As Double
        If i < sa Then
          e = i / CDbl(sa)
        ElseIf i < sa + sd Then
          e = 1 - (1 - sustain) * (i - sa) / CDbl(sd)
        ElseIf i < n - sr Then
          e = sustain
        Else
          e = sustain * Math.Max(0, (n - i) / CDbl(sr))
        End If
        s *= e
      End If
      If declick > 0 Then
        If i < declick Then s *= i / CDbl(declick)
        If n - 1 - i < declick Then s *= (n - 1 - i) / CDbl(declick)
      End If
      buf(i) = CShort(Math.Max(-32767.0, Math.Min(32767.0, s * BeepHeadroom * 32767.0)))
      phase += 2 * Math.PI * hz / BeepRate
      If phase > 2 * Math.PI Then
        phase -= 2 * Math.PI
        If roughness <> 0 Then phase += rnd.NextDouble() * rough - rough / 2
        If phase < 0 Then phase += 2 * Math.PI
      End If
    Next
    Return buf
  End Function

  ' ---------------------------------------------------------------- sample banks

  Private Shared Function Bank(id As Double) As SampleBank
    Dim i = CInt(id) - 1
    If i < 0 OrElse i >= m_banks.Count OrElse m_banks(i) Is Nothing Then Return Nothing
    Return m_banks(i)
  End Function

  ''' <summary>SAMPLE NEW id RATE r BITS b SIZE n: an empty sample bank of n bytes (8 bit samples are unsigned, 16 bit samples signed). Returns the bank number.</summary>
  Public Shared Function SAMPLENEW(rate As Double, bits As Double, size As Double) As Double
    m_banks.Add(New SampleBank With {.Data = New Byte(Math.Max(0, CInt(size)) - 1) {}, .Rate = Math.Max(1, CInt(rate)), .Bits = If(CInt(bits) = 8, 8, 16), .Channels = 1})
    Return m_banks.Count
  End Function

  ''' <summary>SAMPLE NEW id,"file.wav": a bank loaded from a WAV file (found beside the program, in its assets folder). Returns the bank number, or 0 if the file is missing or is not a WAV.</summary>
  Public Shared Function SAMPLELOAD(file As String) As Double
    Dim path = FindAsset(file)
    If path Is Nothing Then Return 0.0
    Dim raw = System.IO.File.ReadAllBytes(path)
    Dim b = ParseWav(raw)
    If b Is Nothing Then Return 0.0
    m_banks.Add(b)
    Return m_banks.Count
  End Function

  Private Shared Function ParseWav(raw As Byte()) As SampleBank
    If raw.Length < 44 OrElse raw(0) <> AscW("R"c) OrElse raw(1) <> AscW("I"c) OrElse raw(8) <> AscW("W"c) Then Return Nothing
    Dim b As New SampleBank With {.Rate = 44100, .Bits = 16, .Channels = 1}
    Dim p = 12
    Dim gotData = False
    Do While p + 8 <= raw.Length
      Dim id = System.Text.Encoding.ASCII.GetString(raw, p, 4)
      Dim len = BitConverter.ToInt32(raw, p + 4)
      Dim body = p + 8
      If id = "fmt " Then
        If BitConverter.ToInt16(raw, body) <> 1 Then Return Nothing
        b.Channels = BitConverter.ToInt16(raw, body + 2)
        b.Rate = BitConverter.ToInt32(raw, body + 4)
        b.Bits = BitConverter.ToInt16(raw, body + 14)
      ElseIf id = "data" Then
        Dim n = Math.Max(0, Math.Min(len, raw.Length - body))
        b.Data = New Byte(n - 1) {}
        Buffer.BlockCopy(raw, body, b.Data, 0, n)
        gotData = True
        Exit Do
      End If
      p = body + len + (len And 1)
    Loop
    If Not gotData OrElse (b.Bits <> 8 AndAlso b.Bits <> 16) Then Return Nothing
    Return b
  End Function

  ''' <summary>POKE bank,offset,value on a sample bank (one byte). Returns False if there is no such bank.</summary>
  Public Shared Function SAMPLEPOKE(id As Double, offset As Double, value As Double, bytes As Integer) As Boolean
    Dim b = Bank(id)
    If b Is Nothing Then Return False
    Dim o = CInt(offset)
    If o < 0 OrElse o + bytes > b.Data.Length Then Return True
    Dim v = CLng(Math.Floor(value))
    For k = 0 To bytes - 1
      b.Data(o + k) = CByte((v >> (8 * k)) And &HFFL)
    Next
    b.Version += 1
    Return True
  End Function

  ''' <summary>SAMPLE PLAY id [RATE r] [LOOP] [VOLUME v]: plays a bank (a rate of 0 or less means the bank's own). Returns a channel number for CHANNEL STOP.</summary>
  Public Shared Function SAMPLEPLAY(id As Double, rate As Double, looping As Boolean, volume As Double) As Double
    Dim b = Bank(id)
    If b Is Nothing OrElse Not EnsureAudio() Then Return 0.0
    Dim r = If(rate > 0, CInt(rate), b.Rate)
    Dim key = r & "/" & b.Version
    Dim sid As Integer
    If Not b.Loaded.TryGetValue(key, sid) Then
      sid = VbPixelGameEngine.Sound.LoadAudioSample(MakeWav(b, r))
      b.Loaded(key) = sid
    End If
    VbPixelGameEngine.Sound.PlaySample(sid, looping, CSng(If(volume < 0, 1.0, volume)))
    Return sid
  End Function

  ''' <summary>VOLUME v: the master volume of everything that is played, 0 (silent) to 1.</summary>
  Public Shared Sub VOLUME(v As Double)
    If EnsureAudio() Then VbPixelGameEngine.Sound.MasterVolume = CSng(Math.Clamp(v, 0.0, 1.0))
  End Sub

  ''' <summary>CHANNEL STOP c: stops what SAMPLE PLAY started on that channel.</summary>
  Public Shared Sub CHANNELSTOP(channel As Double)
    If m_audioOk AndAlso channel > 0 Then VbPixelGameEngine.Sound.StopSample(CInt(channel))
  End Sub

  Private Shared Function MakeWav(b As SampleBank, rate As Integer) As Byte()
    Dim n = b.Data.Length
    Dim ms As New MemoryStream(44 + n)
    Dim w As New BinaryWriter(ms)
    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"))
    w.Write(36 + n)
    w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "))
    w.Write(16)
    w.Write(CShort(1))
    w.Write(CShort(b.Channels))
    w.Write(rate)
    w.Write(rate * b.Channels * b.Bits \ 8)
    w.Write(CShort(b.Channels * b.Bits \ 8))
    w.Write(CShort(b.Bits))
    w.Write(System.Text.Encoding.ASCII.GetBytes("data"))
    w.Write(n)
    w.Write(b.Data)
    w.Flush()
    Return ms.ToArray()
  End Function

End Class
