Imports System
Imports System.Collections.Concurrent

' SpecBAS's PLAY: the music language (notes, octaves, tempo, lengths, triplets, ties, brackets that repeat, volume, the mixer and waveform effects, comments,
' strings that run side by side). It is a port of the interpreter in SpecBas.Compatibility, which follows SpecBAS's own. Each string runs on a channel of its
' own and makes note events as time goes on; a worker thread renders them, a little ahead of the time they are heard, into a queue that the same user synth
' as BEEP mixes in. The Y commands (MIDI) are played as plain tones, there being no MIDI synthesizer here. A mistake in a string ends the PLAY.
Partial Public Class SpecBAS

  ''' <summary>Where the S and = commands of a PLAY string find a variable (its name, with a trailing $ for a string): Nothing means there are none.</summary>
  Public Shared PlayVariables As Func(Of String, Object)

  Private Shared ReadOnly m_playQueue As New ConcurrentQueue(Of Short())
  Private Shared m_playCurrent As Short()
  Private Shared m_playPos As Integer
  Private Shared m_playQueued As Long
  Private Shared m_playGen As Integer
  Private Shared m_playDone As Boolean = True

  ''' <summary>One sample of what PLAY has rendered (0 when nothing waits); called by the user synth.</summary>
  Private Shared Function PlaySynthSample() As Single
    If m_playCurrent Is Nothing OrElse m_playPos >= m_playCurrent.Length Then
      m_playCurrent = Nothing
      If Not m_playQueue.TryDequeue(m_playCurrent) Then Return 0.0F
      m_playPos = 0
    End If
    Dim v = m_playCurrent(m_playPos) / 32768.0F
    m_playPos += 1
    Threading.Interlocked.Decrement(m_playQueued)
    Return v
  End Function

  ''' <summary>PLAY a$, b$, ...: starts the strings (one channel each) and returns; a PLAY already going is stopped. Use PLAYBUSY to wait for the end.</summary>
  Public Shared Sub PLAYSTART(ParamArray strings As String())
    PLAYSTOP()
    If Not EnsureAudio() Then Return
    Dim session As PlaySession
    Try
      session = New PlaySession(strings)
    Catch ex As InvalidOperationException
      Return
    End Try
    Dim gen = Threading.Interlocked.Increment(m_playGen)
    m_playDone = False
    Dim t As New Threading.Thread(Sub() PlayWorker(session, gen)) With {.IsBackground = True}
    t.Start()
  End Sub

  ''' <summary>PLAY STOP.</summary>
  Public Shared Sub PLAYSTOP()
    Threading.Interlocked.Increment(m_playGen)
    Dim junk As Short() = Nothing
    Do While m_playQueue.TryDequeue(junk) : Loop
    m_playCurrent = Nothing
    Threading.Interlocked.Exchange(m_playQueued, 0L)
    m_playDone = True
  End Sub

  ''' <summary>True while a PLAY is still being rendered or heard (False when nothing can be played).</summary>
  Public Shared Function PLAYBUSY() As Boolean
    If Not m_audioOk Then Return False
    Return Not m_playDone OrElse Threading.Interlocked.Read(m_playQueued) > 0
  End Function

  ''' <summary>How many seconds a PLAY of these strings lasts (a string that repeats for ever is cut off at ten minutes), or -1 for a mistake in a string.</summary>
  Public Shared Function PLAYSECONDS(ParamArray strings As String()) As Double
    Try
      Dim session As New PlaySession(strings)
      session.Take(600000.0)
      Return session.TotalMs / 1000.0
    Catch ex As InvalidOperationException
      Return -1.0
    End Try
  End Function

  Private Const PlayChunkFrames As Integer = 2205      ' 50 ms

  Private Shared Sub PlayWorker(session As PlaySession, gen As Integer)
    Dim active As New List(Of PlayNote)
    Dim rnd As New Random(7)
    Dim frame As Long = 0
    Try
      Do While gen = m_playGen
        If Threading.Interlocked.Read(m_playQueued) >= PlaySynth.Rate \ 2 Then
          Threading.Thread.Sleep(20)
          Continue Do
        End If
        Dim t1 = (frame + PlayChunkFrames) * 1000.0 / PlaySynth.Rate
        active.AddRange(session.Take(t1))
        Dim acc(PlayChunkFrames - 1) As Single
        For Each ev In active
          PlaySynth.MixNote(ev, acc, frame, PlayChunkFrames, rnd)
        Next
        frame += PlayChunkFrames
        active.RemoveAll(Function(e) CLng(Math.Round(e.EndMs * PlaySynth.Rate / 1000.0)) <= frame)
        If gen <> m_playGen Then Exit Do
        Threading.Interlocked.Add(m_playQueued, PlayChunkFrames)
        m_playQueue.Enqueue(PlaySynth.ToPcm(acc))
        If session.Finished AndAlso active.Count = 0 AndAlso frame >= CLng(Math.Round(session.TotalMs * PlaySynth.Rate / 1000.0)) Then Exit Do
      Loop
    Catch ex As InvalidOperationException
      ' a mistake in a string ends the PLAY
    End Try
    If gen = m_playGen Then m_playDone = True
  End Sub

  ''' <summary>
  ''' One note of a PLAY string, as the interpreter of the music language produces it: when it starts and how long it lasts (milliseconds since
  ''' the PLAY statement began), its pitch, and the sound shaping that was set (volume, noise mix, waveform effect).
  ''' </summary>
  Friend NotInheritable Class PlayNote
    ''' <summary>Which of the strings of the PLAY statement (0 for the first).</summary>
    Public Property Channel As Integer
    Public Property StartMs As Double
    Public Property DurationMs As Double
    ''' <summary>Semitones above middle C.</summary>
    Public Property Pitch As Double
    Public Property Frequency As Double
    ''' <summary>0 to 1: the volume (M0 mixer mode and V volume included).</summary>
    Public Property Amplitude As Double
    ''' <summary>0 (pure tone), 0.5 or 1 (noise): the M mixer mode.</summary>
    Public Property Noise As Double
    ''' <summary>True when the U (waveform effect) mode is on: the W effect shapes the note, X sets the length of one envelope step in samples.</summary>
    Public Property EffectOn As Boolean
    Public Property Effect As Integer
    Public Property EffectLength As Integer
    ''' <summary>True when the string was switched to MIDI with Y (there is no MIDI synthesiser here: such a note is played as a plain tone).</summary>
    Public Property IsMidi As Boolean
    Public Property MidiVoice As Integer
    Public Property MidiInstrument As Integer
    Public ReadOnly Property EndMs As Double
      Get
        Return StartMs + DurationMs
      End Get
    End Property
  End Class

  Friend NotInheritable Class PlaySynth

    Private Sub New()
    End Sub

    Public Const Rate As Integer = 44100
    ''' <summary>Everything is made at a fraction of full scale: SpecBAS's tones are full scale square waves, which are painfully loud.</summary>
    Public Const Headroom As Double = 0.25

    ''' <summary>Semitones from middle C to Hz: middle C is 261.63 Hz.</summary>
    Public Shared Function SemitonesToHz(semitone As Double) As Double
      Return 220.0 * Math.Pow(2.0, 0.25) * Math.Pow(2.0, semitone / 12.0)
    End Function

    ''' <summary>SpecBAS's volume curve (it matches the voltages of an AY chip); 0 to 1 in, 0 to 1 out.</summary>
    Public Shared Function AYLogVolume(v As Double) As Double
      If v <= 0 Then Return 0
      If v >= 1 Then Return 1
      Return Math.Pow(v * v * v, 0.95 - v / 110.0)
    End Function

    ''' <summary>
    ''' A note name ("c", "C#3", "e$1", "A") as semitones above middle C.  A lower case name is in octave 5 (that of middle C) unless it has a digit,
    ''' an upper case name is an octave higher; # sharpens and $ flattens (only notes that have such a note: a leading "!" allows any).
    ''' </summary>
    Public Shared Function NoteToSemitones(text As String) As Double
      Dim s = text
      Dim relaxed = False
      If s.StartsWith("!", StringComparison.Ordinal) Then
        relaxed = True
        s = s.Substring(1)
      End If
      If s.Length < 1 OrElse s.Length > 3 Then Throw InvalidNote(text)
      Dim tones() As Integer = {0, 2, 4, 5, 7, 9, 11}
      Dim c = s(0)
      Dim semi As Integer
      Select Case c
        Case "c"c To "g"c : semi = tones(AscW(c) - AscW("c"c))
        Case "a"c, "b"c : semi = 9 + 2 * (AscW(c) - AscW("a"c))
        Case "C"c To "G"c : semi = tones(AscW(c) - AscW("C"c)) + 12
        Case "A"c, "B"c : semi = 21 + 2 * (AscW(c) - AscW("A"c))
        Case Else : Throw InvalidNote(text)
      End Select
      Dim octave = 5
      If s.Length > 1 Then
        Dim c2 = s(1)
        If c2 = "$"c Then
          If "degabDEGAB".IndexOf(c) >= 0 OrElse relaxed Then semi -= 1 Else Throw InvalidNote(text)
        ElseIf c2 = "#"c Then
          If "cdfgaCDFGA".IndexOf(c) >= 0 OrElse relaxed Then semi += 1 Else Throw InvalidNote(text)
        ElseIf c2 >= "0"c AndAlso c2 <= "9"c Then
          octave = AscW(c2) - AscW("0"c)
          If s.Length = 3 Then Throw InvalidNote(text)
        Else
          Throw InvalidNote(text)
        End If
        If s.Length = 3 Then
          If s(2) >= "0"c AndAlso s(2) <= "9"c Then octave = AscW(s(2)) - AscW("0"c) Else Throw InvalidNote(text)
        End If
      End If
      Return semi + (octave - 5) * 12
    End Function

    Private Shared Function InvalidNote(text As String) As InvalidOperationException
      Return New InvalidOperationException("Invalid note name: " & text)
    End Function

    ''' <summary>The step letters of the W waveform effects: A rises, D falls, 1 is full volume, 0 silence.  The third step repeats from the second.</summary>
    Private Shared ReadOnly Effects() As String = {"D00", "A00", "D11", "A11", "DDD", "AAA", "ADA", "DAD"}

    ''' <summary>The level (0 to 1) of effect <paramref name="effect"/> at sample <paramref name="k"/> of a note, steps being <paramref name="stepLength"/> samples long.</summary>
    Public Shared Function EffectLevel(effect As Integer, stepLength As Integer, k As Long) As Double
      Dim len = Math.Max(1, stepLength)
      Dim segment = k \ len
      Dim stepIndex = If(segment = 0, 0, 1 + CInt((segment - 1) Mod 2))
      Dim p = (k Mod len) / CDbl(len)
      Select Case Effects(Math.Max(0, Math.Min(7, effect)))(stepIndex)
        Case "A"c : Return AYLogVolume(p)
        Case "D"c : Return AYLogVolume(1 - p)
        Case "1"c : Return 1
        Case Else : Return 0
      End Select
    End Function

    ''' <summary>Adds the part of a note that falls in frames [chunkStart, chunkStart + frames) to the (mono, full scale = 1) accumulator.</summary>
    Public Shared Sub MixNote(ev As PlayNote, acc() As Single, chunkStart As Long, frames As Integer, rnd As Random)
      Dim startFrame = CLng(Math.Round(ev.StartMs * Rate / 1000.0))
      Dim endFrame = CLng(Math.Round(ev.EndMs * Rate / 1000.0))
      Dim n = endFrame - startFrame
      If n <= 0 OrElse ev.Amplitude <= 0 Then Return
      Dim lo = Math.Max(startFrame, chunkStart)
      Dim hi = Math.Min(endFrame, chunkStart + frames)
      Dim declick = CInt(Math.Min(44, n \ 4))
      Dim hz = ev.Frequency
      Dim amp = ev.Amplitude * Headroom
      ' MIDI: SpecBAS numbers its notes (octave + 1) * 12 + the note in the octave, so O2 G# is 44 (a closed hi-hat on the drum track, 10) and O1 G is 31 (a low bass note)
      Dim midiNote = Math.Round(ev.Pitch) + 72
      If ev.IsMidi Then hz = 440.0 * Math.Pow(2.0, (midiNote - 69) / 12.0)
      Dim drums = ev.IsMidi AndAlso ev.MidiVoice = 10
      Dim lastNoise = 0.0
      For f = lo To hi - 1
        Dim k = f - startFrame
        Dim ph = (k * hz / Rate) Mod 1.0
        Dim s As Double
        If drums Then
          s = DrumSample(CInt(midiNote), k, rnd, lastNoise)
        ElseIf ev.IsMidi Then
          s = If(ph < 0.5, -1 + 4 * ph, 3 - 4 * ph)      ' (a triangle: the nearest to an instrument there is)
          s = (s * 0.8 + Math.Sin(2 * Math.PI * ph) * 0.4) * Math.Exp(-3.0 * k / n)   ' with a plucked note's fading
        Else
          s = If(ph < 0.5, 1.0, -1.0)
        End If
        If ev.Noise > 0 Then s = s * (1 - ev.Noise) + (rnd.NextDouble() - 0.5) * ev.Noise * 2
        If ev.EffectOn Then s *= EffectLevel(ev.Effect, ev.EffectLength, k)
        If declick > 0 Then
          If k < declick Then s *= k / CDbl(declick)
          If n - 1 - k < declick Then s *= (n - 1 - k) / CDbl(declick)
        End If
        acc(CInt(f - chunkStart)) += CSng(s * amp)
      Next
    End Sub

    ''' <summary>One sample of a General MIDI drum (the numbers 35 to 59 sound different here): a noise burst or a falling tone, fading fast.</summary>
    Private Shared Function DrumSample(note As Integer, k As Long, rnd As Random, ByRef lastNoise As Double) As Double
      Dim t = k / CDbl(Rate)
      Dim white = rnd.NextDouble() * 2 - 1
      Dim bright = (white - lastNoise) * 0.5           ' (noise with the low end taken off)
      lastNoise = white
      Select Case note
        Case 35, 36                                     ' kick: a tone falling from 130 to 45 Hz
          Return Math.Sin(2 * Math.PI * (45 * t + 85 * 0.04 * (1 - Math.Exp(-t / 0.04)))) * Math.Exp(-t / 0.12) * 1.4
        Case 38, 40                                     ' snare: noise and a tone
          Return white * 0.8 * Math.Exp(-t / 0.07) + Math.Sin(2 * Math.PI * 190 * t) * 0.6 * Math.Exp(-t / 0.05)
        Case 42, 44                                     ' closed and pedal hi-hat
          Return bright * 1.2 * Math.Exp(-t / 0.018)
        Case 46                                         ' open hi-hat
          Return bright * Math.Exp(-t / 0.12)
        Case 41, 43, 45, 47, 48, 50                     ' toms
          Dim f0 = 80 + (note - 41) * 14
          Return Math.Sin(2 * Math.PI * f0 * t) * Math.Exp(-t / 0.15) * 1.2
        Case 49, 51, 52, 53, 55, 57, 59                 ' cymbals
          Return bright * 0.9 * Math.Exp(-t / 0.35)
        Case 31, 32, 33, 34, 37, 39                     ' sticks, clicks, side stick, clap
          Return (Math.Sin(2 * Math.PI * 1500 * t) * 0.5 + white * 0.3) * Math.Exp(-t / 0.012)
        Case Else
          Return bright * Math.Exp(-t / 0.03)
      End Select
    End Function

    ''' <summary>Converts a mono accumulator (full scale = 1) to 16 bit samples.</summary>
    Public Shared Function ToPcm(acc() As Single) As Short()
      Dim r(acc.Length - 1) As Short
      For i = 0 To acc.Length - 1
        r(i) = CShort(Math.Max(-32767.0F, Math.Min(32767.0F, acc(i) * 32767.0F)))
      Next
      Return r
    End Function
  End Class

  ''' <summary>
  ''' The PLAY statement's strings, interpreted: each string runs on a channel of its own and produces <see cref="PlayNote"/>s as time goes on
  ''' (a string can repeat for ever, so nothing is made ahead of time).  The tempo is shared by all the strings of one PLAY.
  ''' </summary>
  Friend NotInheritable Class PlaySession

    Private ReadOnly m_channels As New List(Of PlayChannel)

    ''' <summary>Beats (crotchets) per minute, 60 to 240.</summary>
    Public Property Tempo As Integer = 120
    ''' <summary>Set by H: everything stops.</summary>
    Public Property Halted As Boolean
    Friend HaltMs As Double
    ''' <summary>True once a string has jumped back to its start (a ")" without a "(").</summary>
    Public Property Restarted As Boolean

    Public Sub New(strings As IEnumerable(Of String))
      Dim t = 120
      Dim list = strings.ToList()
      For Each s In list
        t = TempoInformation(s, t)
      Next
      Tempo = t
      For i = 0 To list.Count - 1
        m_channels.Add(New PlayChannel(Me, list(i), i))
      Next
    End Sub

    ''' <summary>The tempo a string starts with (its leading T command, if the string begins with settings only).</summary>
    Public Shared Function TempoInformation(text As String, defaultTempo As Integer) As Integer
      Dim i = 0
      Dim l = text.Length
      Dim result = defaultTempo
      Do While i < l
        Dim c = text(i)
        Select Case c
          Case "0"c To "9"c, "a"c To "g"c, "A"c To "G"c, "H"c, "$"c, "#"c, "_"c, "&"c
            Return result
          Case "("c, ")"c, "U"c, "N"c
            i += 1
          Case "O"c, "M"c, "X"c, "V"c, "W"c
            i += 1
            Do While i < l AndAlso Char.IsAsciiDigit(text(i))
              i += 1
            Loop
          Case "!"c
            i += 1
            Do While i < l AndAlso text(i) <> "!"c
              i += 1
            Loop
            If i >= l - 1 Then Return result
            i += 1
          Case "T"c
            i += 1
            Dim v = 0
            Do While i < l AndAlso Char.IsAsciiDigit(text(i))
              v = Math.Min(100000, v * 10 + (AscW(text(i)) - 48))
              i += 1
            Loop
            result = v
          Case Else
            i += 1
        End Select
      Loop
      Return result
    End Function

    Public ReadOnly Property ChannelCount As Integer
      Get
        Return m_channels.Count
      End Get
    End Property

    ''' <summary>True when every string has come to its end and everything it made has been taken.</summary>
    Public ReadOnly Property Finished As Boolean
      Get
        Return m_channels.All(Function(c) c.Done AndAlso c.Pending Is Nothing)
      End Get
    End Property

    ''' <summary>When the last string ended (only meaningful once <see cref="Finished"/>).</summary>
    Public ReadOnly Property TotalMs As Double
      Get
        Dim t = 0.0
        For Each c In m_channels
          t = Math.Max(t, c.ClockMs)
        Next
        Return t
      End Get
    End Property

    ''' <summary>The notes that start before this time, in order of their start.  Throws a <see cref="InvalidOperationException"/> for a mistake in a string.</summary>
    Public Function Take(untilMs As Double) As List(Of PlayNote)
      Dim result As New List(Of PlayNote)
      Do
        Dim best As PlayChannel = Nothing
        For Each c In m_channels
          If Not c.Done AndAlso c.Pending Is Nothing Then c.Fetch()
          If c.Pending IsNot Nothing AndAlso (best Is Nothing OrElse c.Pending.StartMs < best.Pending.StartMs) Then best = c
        Next
        If best Is Nothing Then Exit Do
        If Halted AndAlso best.Pending.StartMs >= HaltMs Then
          best.Pending = Nothing
          best.Done = True
          Continue Do
        End If
        If best.Pending.StartMs >= untilMs Then Exit Do
        result.Add(best.Pending)
        best.Pending = Nothing
      Loop
      Return result
    End Function

    ''' <summary>Runs the strings far enough to find a mistake in them (up to the point where one starts over): throws the error PLAY would.</summary>
    Public Shared Sub Validate(strings As IEnumerable(Of String))
      Dim s As New PlaySession(strings)
      Dim t = 0.0
      For i = 1 To 200
        t += 60000
        s.Take(t)
        If s.Finished OrElse s.Restarted Then Exit For
      Next
    End Sub

    ''' <summary>All the notes of the strings, for a PLAY that doesn't go on for ever (or up to <paramref name="limitMs"/>).</summary>
    Public Shared Function AllNotes(strings As IEnumerable(Of String), Optional limitMs As Double = 3600000.0) As List(Of PlayNote)
      Dim s As New PlaySession(strings)
      Return s.Take(limitMs)
    End Function

  End Class

  ''' <summary>One string of a PLAY statement: its state (octave, volume, ...) and the interpreter as an iterator.</summary>
  Friend NotInheritable Class PlayChannel

    Private NotInheritable Class Cursor
      Public ReadOnly Text As String
      Public I As Integer = 1      ' (1 based, as in SpecBAS)
      Public Sub New(text As String)
        Me.Text = text
      End Sub
      Public ReadOnly Property Length As Integer
        Get
          Return Text.Length
        End Get
      End Property
    End Class

    Private Shared ReadOnly NoteLengths() As Integer = {0, 6, 9, 12, 18, 24, 36, 48, 72, 96, 4, 8, 16}

    Private ReadOnly m_session As PlaySession
    Private ReadOnly m_text As String
    Private ReadOnly m_index As Integer
    Private m_enum As IEnumerator(Of PlayNote)

    Public ClockMs As Double
    Public Pending As PlayNote
    Public Done As Boolean

    ' ---- the state of the string
    Private m_octave As Integer = 5
    Private m_sharp As Integer
    Private m_effectsOn As Boolean
    Private m_volumeOn As Boolean
    Private m_volume As Integer = 15
    Private m_effect As Integer = 7
    Private m_effectLen As Integer = 65535
    Private m_noteLen As Integer = 24
    Private m_lastNoteLen As Integer = 24
    Private m_tripletCount As Integer
    Private m_tripletLen As Integer = 24
    Private m_tied As Boolean
    Private m_mix As Integer = 1
    Private m_midiVoice As Integer
    Private m_midiInstrument As Integer = -1
    Private m_isMidi As Boolean
    Private m_bc As Integer = -1
    Private ReadOnly m_bracketPos(4) As Integer
    Private ReadOnly m_bracketDone(4) As Boolean
    Private m_eventsSinceRestart As Integer

    Public Sub New(session As PlaySession, text As String, index As Integer)
      m_session = session
      m_text = text
      m_index = index
      m_enum = Run().GetEnumerator()
    End Sub

    ''' <summary>Runs the string to its next sounding note (<see cref="Pending"/>) or to its end (<see cref="Done"/>).</summary>
    Public Sub Fetch()
      If Done Then Return
      If m_session.Halted Then
        Done = True
        Return
      End If
      If m_enum.MoveNext() Then
        Pending = m_enum.Current
      Else
        Done = True
      End If
    End Sub

    Private Function NoteMs(length As Integer) As Double
      Return length * 2500.0 / m_session.Tempo
    End Function

    Private Shared Function RangeError() As InvalidOperationException
      Return New InvalidOperationException("Integer out of range")
    End Function

    Private Function ReadNumber(c As Cursor) As Integer
      Dim result = 0
      If c.I <= c.Length AndAlso c.Text(c.I - 1) = "="c Then
        c.I += 1
        Dim name = ReadName(c, False)
        Dim value = LookUp(name)
        If TypeOf value Is Double Then Return CInt(Math.Round(CDbl(value)))
        Throw New InvalidOperationException("Missing variable: " & name)
      End If
      Do While c.I <= c.Length AndAlso c.Text(c.I - 1) >= "0"c AndAlso c.Text(c.I - 1) <= "9"c
        result = Math.Min(10000000, result * 10 + (AscW(c.Text(c.I - 1)) - 48))
        c.I += 1
      Loop
      Return result
    End Function

    Private Shared Function LookUp(name As String) As Object
      Dim f = SpecBAS.PlayVariables
      If f Is Nothing Then Throw New InvalidOperationException("Missing variable: " & name)
      Dim v = f.Invoke(name)
      If v Is Nothing Then Throw New InvalidOperationException("Missing variable: " & name)
      If TypeOf v Is Double OrElse TypeOf v Is String Then Return v
      Return Convert.ToDouble(v, Globalization.CultureInfo.InvariantCulture)
    End Function

    Private Shared Function ReadName(c As Cursor, isString As Boolean) As String
      Dim sb As New Text.StringBuilder
      Dim s = c.Text
      Do While c.I <= c.Length AndAlso (Char.IsAsciiLetter(s(c.I - 1)) OrElse s(c.I - 1) = "_"c OrElse s(c.I - 1) = " "c)
        sb.Append(s(c.I - 1))
        c.I += 1
      Loop
      Do While c.I <= c.Length AndAlso (Char.IsAsciiLetterOrDigit(s(c.I - 1)) OrElse s(c.I - 1) = "_"c OrElse s(c.I - 1) = " "c)
        sb.Append(s(c.I - 1))
        c.I += 1
      Loop
      If isString AndAlso c.I <= c.Length AndAlso s(c.I - 1) = "$"c Then
        sb.Append("$"c)
        c.I += 1
      End If
      Return sb.ToString().Trim()
    End Function

    Private Iterator Function Run() As IEnumerable(Of PlayNote)
      For Each ev In PlayString(m_text)
        Yield ev
      Next
    End Function

    Private Iterator Function PlayString(text As String) As IEnumerable(Of PlayNote)
      Dim c As New Cursor(text)
      Do While c.I <= c.Length
        If m_session.Halted Then Return
        Dim ch = text(c.I - 1)
        Select Case ch
          Case ChrW(0) To " "c, "N"c, ";"c
            c.I += 1

          Case "&"c, "R"c      ' a rest
            c.I += 1
            ClockMs += NoteMs(m_noteLen)

          Case "#"c
            m_sharp += 1
            c.I += 1

          Case "$"c
            m_sharp -= 1
            c.I += 1

          Case "a"c To "g"c, "A"c To "G"c      ' a note
            Dim pitch = PlaySynth.NoteToSemitones("!" & ch & ChrW(48 + m_octave)) + m_sharp
            Dim vol As Double
            Dim noise As Double
            Select Case m_mix
              Case 0 : vol = 0 : noise = 0
              Case 1 : vol = 1 : noise = 0
              Case 2 : vol = 1 : noise = 0.5
              Case 3 : vol = 1 : noise = 1
              Case Else : vol = 1 : noise = 0
            End Select
            If m_volumeOn Then vol *= PlaySynth.AYLogVolume(m_volume / 15.0)
            Dim ev As New PlayNote With {
              .Channel = m_index, .StartMs = ClockMs, .DurationMs = NoteMs(m_noteLen), .Pitch = pitch,
              .Frequency = PlaySynth.SemitonesToHz(pitch), .Amplitude = vol, .Noise = noise,
              .EffectOn = m_effectsOn, .Effect = m_effect, .EffectLength = m_effectLen,
              .IsMidi = m_isMidi, .MidiVoice = m_midiVoice, .MidiInstrument = m_midiInstrument}
            If m_isMidi Then
              ev.Amplitude = Math.Min(1.0, m_volume * 8 / 127.0)
              ev.Noise = 0
              ev.EffectOn = False
            End If
            m_eventsSinceRestart += 1
            Yield ev
            ClockMs += ev.DurationMs
            If m_tripletCount > 0 Then
              m_tripletCount -= 1
              m_noteLen = m_tripletLen
            Else
              m_noteLen = m_lastNoteLen
            End If
            m_sharp = 0
            c.I += 1

          Case "L"c      ' (only checks that a number follows)
            c.I += 1
            If c.I > c.Length OrElse Not Char.IsAsciiDigit(text(c.I - 1)) Then Throw RangeError()

          Case "0"c To "9"c      ' a note length; 10, 11 and 12 are triplets
            m_sharp = 0
            Dim v = ReadNumber(c)
            If v >= 1 AndAlso v <= 12 Then
              If v < 10 Then
                m_lastNoteLen = NoteLengths(v)
                m_noteLen = If(m_tied, m_noteLen + m_lastNoteLen, m_lastNoteLen)
              Else
                m_tripletCount = 2
                m_tripletLen = NoteLengths(v)
                m_noteLen = If(m_tied, m_noteLen + m_tripletLen, m_tripletLen)
              End If
            Else
              Throw RangeError()
            End If
            m_tied = False

          Case "_"c
            m_tied = True
            c.I += 1

          Case "I"c
            c.I += 1
            Dim v = ReadNumber(c)
            If m_isMidi AndAlso (v < 0 OrElse v > 127) Then Throw RangeError()
            m_midiInstrument = v

          Case "O"c
            c.I += 1
            Dim v = ReadNumber(c)
            If v < 0 OrElse v > 8 Then Throw RangeError()
            m_octave = v

          Case "<"c
            c.I += 1
            If m_octave > 0 Then m_octave -= 1

          Case ">"c
            c.I += 1
            If m_octave < 8 Then m_octave += 1

          Case "("c
            c.I += 1
            m_bc += 1
            If m_bc < 5 Then
              m_bracketPos(m_bc) = c.I
              m_bracketDone(m_bc) = False
            Else
              Throw New InvalidOperationException("Too many brackets")
            End If

          Case ")"c
            c.I += 1
            If m_bc >= 0 Then
              If Not m_bracketDone(m_bc) Then
                m_bracketDone(m_bc) = True
                c.I = m_bracketPos(m_bc)
              Else
                m_bc -= 1
              End If
            Else
              ' a ")" with no "(": the string starts again (SpecBAS does this for ever; a string that makes no sound at all ends instead)
              m_session.Restarted = True
              If m_eventsSinceRestart = 0 Then Return
              m_eventsSinceRestart = 0
              c.I = 1
            End If

          Case "T"c
            c.I += 1
            Dim v = ReadNumber(c)
            If v < 60 OrElse v > 240 Then Throw RangeError()
            m_session.Tempo = v

          Case "M"c
            c.I += 1
            Dim v = ReadNumber(c)
            If v < 0 OrElse v > 3 Then Throw RangeError()
            m_mix = v

          Case "V"c
            c.I += 1
            Dim v = ReadNumber(c)
            If v < 0 OrElse v > 15 Then Throw RangeError()
            m_volumeOn = True
            m_effectsOn = False
            m_volume = v

          Case "U"c
            m_volumeOn = False
            m_effectsOn = True
            m_volume = 15
            c.I += 1

          Case "X"c      ' the length of one envelope step: 1 Hz is 6928; made into samples
            c.I += 1
            Dim v = ReadNumber(c)
            If v < 0 OrElse v > 65535 Then Throw RangeError()
            If v = 0 Then v = 1
            m_effectLen = CInt(Math.Round(v / (1773500.0 / 256.0) * PlaySynth.Rate))

          Case "W"c
            c.I += 1
            Dim v = ReadNumber(c)
            If v < 0 OrElse v > 7 Then Throw RangeError()
            m_effect = v

          Case "H"c      ' stop everything
            m_session.Halted = True
            m_session.HaltMs = ClockMs
            Return

          Case "!"c      ' a comment up to the next "!"
            c.I += 1
            Do While c.I <= c.Length AndAlso text(c.I - 1) <> "!"c
              c.I += 1
            Loop
            If c.I >= c.Length Then Return
            c.I += 1

          Case "S"c      ' play a string variable
            c.I += 1
            Dim name = ReadName(c, True)
            If name.Length = 0 OrElse name(name.Length - 1) <> "$"c Then Throw New InvalidOperationException("Missing variable: " & name)
            Dim value = LookUp(name)
            If TypeOf value IsNot String Then Throw New InvalidOperationException("Missing variable: " & name)
            For Each ev In PlayString(CStr(value))
              Yield ev
            Next

          Case "Y"c      ' a MIDI track
            c.I += 1
            Dim v = ReadNumber(c)
            If v < 1 OrElse v > 16 Then Throw RangeError()
            m_isMidi = True
            m_midiVoice = v
            m_midiInstrument = -1

          Case "Z"c      ' a byte for the MIDI device (there is none)
            c.I += 1
            ReadNumber(c)

          Case Else
            Throw New InvalidOperationException("Invalid note name: " & ch)
        End Select
      Loop
    End Function

  End Class
End Class
