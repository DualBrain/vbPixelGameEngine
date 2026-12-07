Imports System.IO
Imports System.Text

' A tracker music player: the original Amiga ProTracker module (.mod), four channels, 31 samples.
'
' Three pieces, from the bottom up:
'
'   ModSong     the file, read: title, samples, the order list and the patterns.
'   ModPlayer   plays a ModSong in real time, a piece at a time (an IAudioSource), emulating what the Amiga's Paula
'               chip and the ProTracker replay routine did: the 4 channels step through their 8-bit samples at the pitch
'               the note's period asks for, with the effects of the format (arpeggio, slides, vibrato, tremolo, sample
'               offset, jumps, pattern loops and delays, retrigger, cut, delay, speed and tempo).
'   ModDecoder  an IAudioDecoder, so that Sound can play a module like any other music:
'
'                   Sound.AddDecoder(New ModDecoder)
'                   Sound.InitialiseAudio(44100, 2, 8, 4096)
'                   Dim music = Sound.LoadMusic("beast.mod")
'                   Sound.PlaySample(music, True)          ' loops where the song itself loops
'
' A module needs no decoder library: ModPlayer makes the sound and the engine (or any other IAudioEngine) plays it.
' To use the player without the engine, create one and call Read.
'
' What is and is not supported:
'   - M.K., M!K!, 4CHN and FLT4 modules (4 channels, 31 samples). Older 15-sample modules and the 6 and 8 channel
'     variants are refused, as are other tracker formats.
'   - The effects of ProTracker 2.x except E0 (the Amiga's low pass filter switch), E3 (glissando) and EF (invert loop),
'     which are read and ignored. Effect 8 is not defined in the original format and is ignored.
'   - Finetune periods are calculated, not read from ProTracker's table, so a few periods can differ by one.
'   - Linear interpolation between sample values is on by default; set Interpolate to False for the Amiga's raw steps.
'   - The stereo mix is a blend of the Amiga's hard pan (channels 1 and 4 left, 2 and 3 right); see StereoSeparation.
'   - A song that ends by jumping back to a row it has already played (the usual way a module loops) continues from
'     that row when Rewind is called, so the loop is the song's own; a song that simply ends starts again from the top.

''' <summary>One 8-bit instrument of a module.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class ModSample

  ''' <summary>The name the composer gave it (often used for a message).</summary>
  Public Name As String = ""

  ''' <summary>The wave, scaled to between -1 and 1. Empty when the sample has no sound.</summary>
  Public Data As Single() = Array.Empty(Of Single)()

  ''' <summary>The finetune, -8 to 7 (in eighths of a semitone).</summary>
  Public FineTune As Integer

  ''' <summary>The volume it starts at, 0 to 64.</summary>
  Public Volume As Integer

  ''' <summary>Where the repeating part starts, in sample values.</summary>
  Public LoopStart As Integer

  ''' <summary>How long the repeating part is, in sample values; 0 when the sample plays once.</summary>
  Public LoopLength As Integer

End Class

''' <summary>A module file, read into memory.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class ModSong

  Friend Structure Cell
    Public Period As Integer
    Public Sample As Integer
    Public Effect As Integer
    Public Param As Integer
  End Structure

  ''' <summary>The title in the file's header.</summary>
  Public ReadOnly Title As String

  ''' <summary>The 31 samples (some are empty).</summary>
  Public ReadOnly Samples As ModSample()

  ''' <summary>The order the patterns are played in.</summary>
  Public ReadOnly Orders As Byte()

  ''' <summary>The number of different patterns.</summary>
  Public ReadOnly Property PatternCount As Integer
    Get
      Return Patterns.Length
    End Get
  End Property

  ' Patterns(pattern)(row * 4 + channel)
  Friend ReadOnly Patterns As Cell()()

  Private Sub New(title As String, samples As ModSample(), orders As Byte(), patterns As Cell()())
    Me.Title = title
    Me.Samples = samples
    Me.Orders = orders
    Me.Patterns = patterns
  End Sub

  Private Shared Function ReadText(data As Byte(), start As Integer, length As Integer) As String
    Dim n = 0
    While n < length AndAlso data(start + n) <> 0 : n += 1 : End While
    Dim chars(n - 1) As Char
    For i = 0 To n - 1
      Dim b = data(start + i)
      chars(i) = If(b >= 32 AndAlso b < 127, ChrW(b), "?"c)
    Next
    Return New String(chars).TrimEnd()
  End Function

  ''' <summary>Reads a module. Returns Nothing when the data is not a 4 channel ProTracker module.</summary>
  Public Shared Function Load(data As Byte()) As ModSong

    If data Is Nothing OrElse data.Length < 1084 Then Return Nothing

    Select Case Encoding.ASCII.GetString(data, 1080, 4)
      Case "M.K.", "M!K!", "4CHN", "FLT4"
      Case Else : Return Nothing
    End Select

    Dim songLength = CInt(data(950))
    If songLength < 1 OrElse songLength > 128 Then Return Nothing

    Dim orders(songLength - 1) As Byte
    Array.Copy(data, 952, orders, 0, songLength)

    ' The patterns that exist are 0 to the highest number anywhere in the table, even past the song's end
    Dim highest = 0
    For i = 0 To 127
      highest = Math.Max(highest, CInt(data(952 + i)))
    Next
    Dim patternCount = highest + 1
    If data.Length < 1084 + patternCount * 1024 Then Return Nothing

    Dim patterns(patternCount - 1)() As Cell
    For p = 0 To patternCount - 1
      Dim cells(64 * 4 - 1) As Cell
      Dim at = 1084 + p * 1024
      For i = 0 To cells.Length - 1
        Dim b0 = CInt(data(at)), b1 = CInt(data(at + 1)), b2 = CInt(data(at + 2)), b3 = CInt(data(at + 3))
        cells(i).Period = ((b0 And &HF) << 8) Or b1
        cells(i).Sample = (b0 And &HF0) Or (b2 >> 4)
        cells(i).Effect = b2 And &HF
        cells(i).Param = b3
        at += 4
      Next
      patterns(p) = cells
    Next

    ' The samples' wave data follows the patterns, one after the other; a file cut short just has less
    Dim samples(30) As ModSample
    Dim waveAt = 1084 + patternCount * 1024
    For s = 0 To 30
      Dim h = 20 + s * 30
      Dim smp As New ModSample With {.Name = ReadText(data, h, 22)}
      Dim length = ((CInt(data(h + 22)) << 8) Or CInt(data(h + 23))) * 2
      Dim fine = CInt(data(h + 24)) And &HF
      smp.FineTune = If(fine >= 8, fine - 16, fine)
      smp.Volume = Math.Min(CInt(data(h + 25)), 64)
      Dim loopStart = ((CInt(data(h + 26)) << 8) Or CInt(data(h + 27))) * 2
      Dim loopLength = ((CInt(data(h + 28)) << 8) Or CInt(data(h + 29))) * 2

      Dim available = Math.Max(0, Math.Min(length, data.Length - waveAt))
      Dim wave(available - 1) As Single
      For i = 0 To available - 1
        Dim b = CInt(data(waveAt + i))
        wave(i) = If(b > 127, b - 256, b) / 128.0F
      Next
      waveAt += length

      ' A repeat of 2 bytes or less (a single word) means no repeat
      If loopLength > 2 AndAlso loopStart < available Then
        smp.LoopStart = loopStart
        smp.LoopLength = Math.Min(loopLength, available - loopStart)
      End If
      smp.Data = wave
      samples(s) = smp
    Next

    Return New ModSong(ReadText(data, 0, 20), samples, orders, patterns)

  End Function

End Class

''' <summary>
''' Plays a <see cref="ModSong"/>. Read pieces of the stereo mix (interleaved left and right, between -1 and 1) as fast as
''' the sound card wants them; nothing is rendered ahead of time.
''' </summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class ModPlayer
  Implements IAudioSource

  ' The Amiga's PAL colour clock, which is what a period counts: a channel moves on one sample value every <period> ticks of it,
  ' so period 428 (the note C-2) plays at 8287 samples a second. (The other form of the formula, 7093789 / (period * 2), has
  ' twice the clock and half the period and comes to the same: do not mix the two.)
  Private Const PalClock As Double = 3546895.0
  Private Const NtscClock As Double = 3579545.0

  Private Const MinPeriod As Integer = 113
  Private Const MaxPeriod As Integer = 856

  Private Shared ReadOnly BasePeriods As Integer() = {
    856, 808, 762, 720, 678, 640, 604, 570, 538, 508, 480, 453,
    428, 404, 381, 360, 339, 320, 302, 285, 269, 254, 240, 226,
    214, 202, 190, 180, 170, 160, 151, 143, 135, 127, 120, 113}

  ' Periods for the 36 notes at each finetune, -8 to 7 (row = finetune + 8)
  Private Shared ReadOnly Periods As Integer()() = BuildPeriods()

  Private Shared Function BuildPeriods() As Integer()()
    Dim table(15)() As Integer
    For f = 0 To 15
      Dim fine = f - 8
      Dim row(35) As Integer
      For n = 0 To 35
        row(n) = CInt(Math.Round(BasePeriods(n) * Math.Pow(2.0, -fine / 96.0)))
      Next
      table(f) = row
    Next
    Return table
  End Function

  Private Shared ReadOnly SineTable As Integer() = {
    0, 24, 49, 74, 97, 120, 141, 161, 180, 197, 212, 224, 235, 244, 250, 253,
    255, 253, 250, 244, 235, 224, 212, 197, 180, 161, 141, 120, 97, 74, 49, 24}

  Private NotInheritable Class Voice
    Public Selected As Integer = -1      ' the sample a sample number chose (used at the next note)
    Public Playing As Integer = -1       ' the sample sounding now
    Public Position As Double
    Public Period As Integer             ' the pitch the song is at
    Public TargetPeriod As Integer       ' where a tone portamento is heading
    Public OutPeriod As Integer          ' the pitch this tick, with vibrato and arpeggio
    Public Volume As Integer             ' 0 to 64
    Public OutVolume As Integer          ' with tremolo
    Public FineTune As Integer
    Public Effect As Integer
    Public Param As Integer
    Public NoteDelay As Integer = -1     ' for ED: the tick the note starts on
    Public PendingPeriod As Integer
    Public PortaSpeed As Integer
    Public VibratoSpeed As Integer
    Public VibratoDepth As Integer
    Public VibratoPos As Integer
    Public VibratoWave As Integer
    Public TremoloSpeed As Integer
    Public TremoloDepth As Integer
    Public TremoloPos As Integer
    Public TremoloWave As Integer
    Public OffsetMemory As Integer
    Public LoopRow As Integer
    Public LoopCount As Integer
  End Class

  Private ReadOnly m_song As ModSong
  Private ReadOnly m_rate As Integer
  Private ReadOnly m_voices(3) As Voice
  Private ReadOnly m_visited(128 * 64 - 1) As Boolean

  Private m_order As Integer
  Private m_row As Integer
  Private m_tick As Integer
  Private m_speed As Integer = 6
  Private m_tempo As Integer = 125
  Private m_patternDelay As Integer
  Private m_delayRepeat As Boolean

  Private m_nextOrder As Integer = -1
  Private m_nextRow As Integer = -1
  Private m_jumped As Boolean
  Private m_loopJump As Integer = -1

  Private m_started As Boolean
  Private m_tickRemaining As Double
  Private m_ended As Boolean
  Private m_loopOrder As Integer = -1
  Private m_loopRow As Integer
  Private m_disposed As Boolean

  Public Sub New(song As ModSong, Optional sampleRate As Integer = 44100)
    ArgumentNullException.ThrowIfNull(song)
    If sampleRate < 8000 Then Throw New ArgumentOutOfRangeException(NameOf(sampleRate))
    m_song = song
    m_rate = sampleRate
    Reset()
  End Sub

  ''' <summary>Mixes the 2 channels on each side with this much of the other side: 0 is both sides the same (mono), 1 is the Amiga's hard pan. 0.5 by default.</summary>
  Public Property StereoSeparation As Single = 0.5F

  ''' <summary>The loudness of the whole mix; 1 by default.</summary>
  Public Property Gain As Single = 1.0F

  ''' <summary>True to blend between sample values (smoother); False to step as the Amiga did (rougher and brighter).</summary>
  Public Property Interpolate As Boolean = True

  Public ReadOnly Property Song As ModSong
    Get
      Return m_song
    End Get
  End Property

  ''' <summary>The position in the order list now.</summary>
  Public ReadOnly Property Order As Integer
    Get
      Return m_order
    End Get
  End Property

  ''' <summary>The row (0 to 63) of the pattern now playing.</summary>
  Public ReadOnly Property Row As Integer
    Get
      Return m_row
    End Get
  End Property

  ''' <summary>Ticks to a row.</summary>
  Public ReadOnly Property Speed As Integer
    Get
      Return m_speed
    End Get
  End Property

  ''' <summary>The tempo in beats per minute (125 and speed 6 are the defaults).</summary>
  Public ReadOnly Property Tempo As Integer
    Get
      Return m_tempo
    End Get
  End Property

  ''' <summary>True once the song has played to its end (and until <see cref="Rewind"/>).</summary>
  Public ReadOnly Property Ended As Boolean
    Get
      Return m_ended
    End Get
  End Property

  ''' <summary>How loud a channel (0 to 3) is now, 0 to 1: its volume while it makes sound, 0 otherwise. For level meters.</summary>
  Public ReadOnly Property ChannelLevel(channel As Integer) As Single
    Get
      Dim v = m_voices(channel)
      Return If(v.Playing >= 0, v.OutVolume / 64.0F, 0.0F)
    End Get
  End Property

  Private m_clock As Double = PalClock

  ''' <summary>
  ''' False (the default) plays at the pitch of a European (PAL) Amiga, which is what most modules were made on. True uses the
  ''' American (NTSC) Amiga's clock, which is 0.9% faster (about a sixth of a semitone sharper); many PC players do this. The
  ''' speed of the song is not affected, only the pitch.
  ''' </summary>
  Public Property Ntsc As Boolean
    Get
      Return m_clock = NtscClock
    End Get
    Set(value As Boolean)
      m_clock = If(value, NtscClock, PalClock)
    End Set
  End Property

  Private ReadOnly m_muted(3) As Boolean

  ''' <summary>Silences a channel (0 to 3) without stopping it: the song goes on as before, that channel's part just is not heard. For listening to one part, or checking one.</summary>
  Public Property ChannelMuted(channel As Integer) As Boolean
    Get
      Return m_muted(channel)
    End Get
    Set(value As Boolean)
      m_muted(channel) = value
    End Set
  End Property

  Public ReadOnly Property SampleRate As Integer Implements IAudioSource.SampleRate
    Get
      Return m_rate
    End Get
  End Property

  Public ReadOnly Property Channels As Integer Implements IAudioSource.Channels
    Get
      Return 2
    End Get
  End Property

#Region "Control"

  Private Sub Reset()
    For i = 0 To 3 : m_voices(i) = New Voice : Next
    Array.Clear(m_visited)
    m_order = 0 : m_row = 0 : m_tick = 0
    m_speed = 6 : m_tempo = 125
    m_patternDelay = 0 : m_delayRepeat = False
    m_nextOrder = -1 : m_nextRow = -1 : m_jumped = False : m_loopJump = -1
    m_started = False : m_tickRemaining = 0 : m_ended = False
    m_loopOrder = -1
  End Sub

  ''' <summary>Starts again: from the row the song loops to if it ended by looping, otherwise from the top.</summary>
  Public Function Rewind() As Boolean Implements IAudioSource.Rewind
    If m_loopOrder >= 0 Then
      m_order = m_loopOrder : m_row = m_loopRow : m_tick = 0
      m_patternDelay = 0 : m_delayRepeat = False
      m_nextOrder = -1 : m_nextRow = -1 : m_jumped = False : m_loopJump = -1
      m_started = False : m_tickRemaining = 0 : m_ended = False
      m_loopOrder = -1
    Else
      Reset()
    End If
    Return True
  End Function

  Public Sub Dispose() Implements IDisposable.Dispose
    m_disposed = True
  End Sub

#End Region

#Region "Mixing"

  ''' <summary>Renders up to <paramref name="count"/> values (a left and a right for each frame). Returns 0 once the song has ended.</summary>
  Public Function Read(buffer As Single(), offset As Integer, count As Integer) As Integer Implements IAudioSource.Read

    If m_disposed Then Return 0
    Dim frames = count \ 2
    Dim done = 0

    Dim sep = Math.Clamp(StereoSeparation, 0.0F, 1.0F)
    Dim near = (0.5F + 0.5F * sep) * Gain * 0.5F
    Dim far = (0.5F - 0.5F * sep) * Gain * 0.5F

    While done < frames

      If m_tickRemaining < 1.0 Then
        If m_started Then
          EndTick()
          If m_ended Then Exit While
        End If
        BeginTick()
        m_started = True
        m_tickRemaining += m_rate * 2.5 / m_tempo
      End If

      ' Channels 0 and 3 are the Amiga's left, 1 and 2 its right
      ' (a muted channel still moves along, so that it is back in the right place when it is turned on)
      Dim c0 = MixVoice(m_voices(0)), c1 = MixVoice(m_voices(1)), c2 = MixVoice(m_voices(2)), c3 = MixVoice(m_voices(3))
      If m_muted(0) Then c0 = 0.0F
      If m_muted(1) Then c1 = 0.0F
      If m_muted(2) Then c2 = 0.0F
      If m_muted(3) Then c3 = 0.0F
      buffer(offset + done * 2) = (c0 + c3) * near + (c1 + c2) * far
      buffer(offset + done * 2 + 1) = (c1 + c2) * near + (c0 + c3) * far

      m_tickRemaining -= 1.0
      done += 1

    End While

    Return done * 2

  End Function

  Private Function MixVoice(v As Voice) As Single

    If v.Playing < 0 OrElse v.OutPeriod <= 0 Then Return 0.0F

    Dim smp = m_song.Samples(v.Playing)
    Dim data = smp.Data
    Dim length = data.Length

    Dim i = CInt(Math.Floor(v.Position))
    If i >= length Then
      v.Playing = -1
      Return 0.0F
    End If

    Dim value = data(i)
    If Interpolate Then
      Dim n = i + 1
      If smp.LoopLength > 0 AndAlso n >= smp.LoopStart + smp.LoopLength Then n = smp.LoopStart
      If n < length Then
        Dim frac = CSng(v.Position - i)
        value += (data(n) - value) * frac
      End If
    End If

    v.Position += m_clock / v.OutPeriod / m_rate

    If smp.LoopLength > 0 Then
      Dim loopEnd = smp.LoopStart + smp.LoopLength
      While v.Position >= loopEnd
        v.Position -= smp.LoopLength
      End While
    ElseIf v.Position >= length Then
      v.Playing = -1
    End If

    Return value * (v.OutVolume / 64.0F)

  End Function

#End Region

#Region "The replay routine"

  ' Where a period is in the note table at a finetune (the nearest note), for arpeggio and for finding the note
  Private Shared Function NoteIndex(period As Integer, fine As Integer) As Integer
    Dim row = Periods(fine + 8)
    Dim best = 0
    For n = 0 To 35
      If Math.Abs(row(n) - period) < Math.Abs(row(best) - period) Then best = n
    Next
    Return best
  End Function

  Private Sub BeginTick()

    If m_tick = 0 AndAlso Not m_delayRepeat Then
      m_visited(m_order * 64 + m_row) = True
      ReadRow()
    Else
      ' A row repeated by a pattern delay does not read its notes again
      For i = 0 To 3 : ApplyTick(m_voices(i)) : Next
    End If

    For i = 0 To 3 : Output(m_voices(i)) : Next

  End Sub

  Private Sub EndTick()

    m_tick += 1
    If m_tick < m_speed Then Return

    m_tick = 0
    m_delayRepeat = False

    If m_patternDelay > 0 Then
      m_patternDelay -= 1
      m_delayRepeat = True
      Return
    End If

    ' Where the song goes next
    Dim order = m_order
    Dim row = m_row + 1
    Dim jumped = False

    If m_loopJump >= 0 Then
      row = m_loopJump
    ElseIf m_jumped Then
      jumped = True
      If m_nextOrder >= 0 Then
        order = m_nextOrder : row = 0
      Else
        order += 1 : row = 0
      End If
      If m_nextRow >= 0 Then row = m_nextRow
    End If
    m_loopJump = -1 : m_jumped = False : m_nextOrder = -1 : m_nextRow = -1

    If row > 63 Then
      row = 0
      order += 1
    End If

    If order >= m_song.Orders.Length Then
      m_ended = True
      m_loopOrder = -1
      Return
    End If

    ' A jump to a row that has been played is the song looping
    If jumped AndAlso m_visited(order * 64 + row) Then
      m_ended = True
      m_loopOrder = order
      m_loopRow = row
    End If

    m_order = order
    m_row = row

  End Sub

  Private Sub ReadRow()

    Dim pattern = m_song.Patterns(m_song.Orders(m_order))

    For ch = 0 To 3

      Dim cell = pattern(m_row * 4 + ch)
      Dim v = m_voices(ch)
      v.Effect = cell.Effect
      v.Param = cell.Param
      v.NoteDelay = -1

      If cell.Sample > 0 AndAlso cell.Sample <= 31 Then
        v.Selected = cell.Sample - 1
        v.Volume = m_song.Samples(v.Selected).Volume
        v.FineTune = m_song.Samples(v.Selected).FineTune
      End If

      Dim x = cell.Param >> 4
      Dim y = cell.Param And &HF

      ' E5: a finetune change takes effect for the note on this row
      If cell.Effect = &HE AndAlso x = 5 Then v.FineTune = If(y >= 8, y - 16, y)

      Dim period = 0
      If cell.Period > 0 Then period = Periods(v.FineTune + 8)(NoteIndex(cell.Period, 0))

      Dim portamento = (cell.Effect = 3 OrElse cell.Effect = 5)
      Dim delayed = (cell.Effect = &HE AndAlso x = &HD)

      If period > 0 Then
        If portamento Then
          v.TargetPeriod = period
        ElseIf delayed AndAlso y > 0 Then
          v.PendingPeriod = period
          v.NoteDelay = y
        Else
          Trigger(v, period)
        End If
      End If

      TickZero(v, x, y, period > 0 AndAlso Not portamento)

    Next

  End Sub

  Private Sub Trigger(v As Voice, period As Integer)
    v.Period = period
    v.OutPeriod = period
    v.Playing = v.Selected
    v.Position = 0.0
    If v.VibratoWave < 4 Then v.VibratoPos = 0
    If v.TremoloWave < 4 Then v.TremoloPos = 0
    If v.Playing >= 0 AndAlso m_song.Samples(v.Playing).Data.Length = 0 Then v.Playing = -1
  End Sub

  ' The effects that act when the row is read
  Private Sub TickZero(v As Voice, x As Integer, y As Integer, triggered As Boolean)

    Select Case v.Effect

      Case 3
        If v.Param <> 0 Then v.PortaSpeed = v.Param

      Case 4
        If x <> 0 Then v.VibratoSpeed = x
        If y <> 0 Then v.VibratoDepth = y

      Case 7
        If x <> 0 Then v.TremoloSpeed = x
        If y <> 0 Then v.TremoloDepth = y

      Case 9
        If v.Param <> 0 Then v.OffsetMemory = v.Param
        If triggered AndAlso v.Playing >= 0 Then v.Position = v.OffsetMemory * 256.0

      Case &HB
        m_nextOrder = v.Param
        m_jumped = True

      Case &HC
        v.Volume = Math.Min(v.Param, 64)

      Case &HD
        Dim target = x * 10 + y
        m_nextRow = If(target > 63, 0, target)
        m_jumped = True

      Case &HE
        Select Case x
          Case 1 : v.Period = Math.Max(MinPeriod, v.Period - y)
          Case 2 : v.Period = Math.Min(MaxPeriod, v.Period + y)
          Case 4 : v.VibratoWave = y And 7
          Case 7 : v.TremoloWave = y And 7
          Case 6
            If y = 0 Then
              v.LoopRow = m_row
            ElseIf v.LoopCount = 0 Then
              v.LoopCount = y
              m_loopJump = v.LoopRow
            Else
              v.LoopCount -= 1
              If v.LoopCount > 0 Then m_loopJump = v.LoopRow
            End If
          Case &HA : v.Volume = Math.Min(64, v.Volume + y)
          Case &HB : v.Volume = Math.Max(0, v.Volume - y)
          Case &HC : If y = 0 Then v.Volume = 0
          Case &HE : If m_patternDelay = 0 Then m_patternDelay = y
        End Select

      Case &HF
        If v.Param = 0 Then
          m_ended = True ' speed 0 stops the song in ProTracker
          m_loopOrder = -1
        ElseIf v.Param < 32 Then
          m_speed = v.Param
        Else
          m_tempo = v.Param
        End If

    End Select

  End Sub

  ' The effects that act on the ticks after the first
  Private Sub ApplyTick(v As Voice)

    Dim x = v.Param >> 4
    Dim y = v.Param And &HF

    Select Case v.Effect

      Case 0
        ' Arpeggio: the note, then up x semitones, then up y, over three ticks
        If v.Param <> 0 AndAlso v.Playing >= 0 Then
          Dim phase = m_tick Mod 3
          If phase = 0 Then
            v.OutPeriod = v.Period
          Else
            Dim idx = NoteIndex(v.Period, v.FineTune) + If(phase = 1, x, y)
            v.OutPeriod = Periods(v.FineTune + 8)(Math.Min(idx, 35))
          End If
        End If

      Case 1 : v.Period = Math.Max(MinPeriod, v.Period - v.Param)
      Case 2 : v.Period = Math.Min(MaxPeriod, v.Period + v.Param)

      Case 3 : TonePortamento(v)
      Case 4 : Vibrato(v)
      Case 5 : TonePortamento(v) : VolumeSlide(v, x, y)
      Case 6 : Vibrato(v) : VolumeSlide(v, x, y)
      Case 7 : Tremolo(v)
      Case &HA : VolumeSlide(v, x, y)

      Case &HE
        Select Case x
          Case 9 ' retrigger every y ticks
            If y > 0 AndAlso m_tick Mod y = 0 AndAlso v.Playing >= 0 Then v.Position = 0.0
          Case &HC
            If m_tick = y Then v.Volume = 0
          Case &HD
            If m_tick = y AndAlso v.NoteDelay = y Then Trigger(v, v.PendingPeriod)
        End Select

    End Select

  End Sub

  Private Sub TonePortamento(v As Voice)
    If v.TargetPeriod = 0 OrElse v.Period = v.TargetPeriod Then Return
    If v.Period > v.TargetPeriod Then
      v.Period = Math.Max(v.TargetPeriod, v.Period - v.PortaSpeed)
    Else
      v.Period = Math.Min(v.TargetPeriod, v.Period + v.PortaSpeed)
    End If
  End Sub

  Private Shared Function Waveform(kind As Integer, pos As Integer) As Integer
    Select Case kind And 3
      Case 1 ' ramp down
        Dim t = (pos And 31) * 8
        Return If((pos And 32) <> 0, 255 - t, t)
      Case 2 ' square
        Return 255
      Case Else
        Return SineTable(pos And 31)
    End Select
  End Function

  Private Sub Vibrato(v As Voice)
    Dim delta = Waveform(v.VibratoWave, v.VibratoPos) * v.VibratoDepth \ 128
    v.OutPeriod = Math.Max(1, If((v.VibratoPos And 32) <> 0, v.Period - delta, v.Period + delta))
    v.VibratoPos = (v.VibratoPos + v.VibratoSpeed) And 63
  End Sub

  Private Sub Tremolo(v As Voice)
    Dim delta = Waveform(v.TremoloWave, v.TremoloPos) * v.TremoloDepth \ 64
    v.OutVolume = Math.Clamp(If((v.TremoloPos And 32) <> 0, v.Volume - delta, v.Volume + delta), 0, 64)
    v.TremoloPos = (v.TremoloPos + v.TremoloSpeed) And 63
  End Sub

  Private Shared Sub VolumeSlide(v As Voice, x As Integer, y As Integer)
    If x <> 0 Then
      v.Volume = Math.Min(64, v.Volume + x)
    Else
      v.Volume = Math.Max(0, v.Volume - y)
    End If
  End Sub

  ' What the voice sounds like for this tick: vibrato and arpeggio set their own period and tremolo its own volume
  ' on the ticks after the first; everywhere else the song's period and volume are heard
  Private Sub Output(v As Voice)
    Dim ownPitch = (v.Effect = 0 AndAlso v.Param <> 0 OrElse v.Effect = 4 OrElse v.Effect = 6) AndAlso m_tick > 0
    If Not ownPitch Then v.OutPeriod = v.Period
    If Not (v.Effect = 7 AndAlso m_tick > 0) Then v.OutVolume = v.Volume
  End Sub

#End Region

End Class

''' <summary>Lets <see cref="Sound"/> play modules: <c>Sound.AddDecoder(New ModDecoder)</c>.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class ModDecoder
  Implements IAudioDecoder

  Private Const MaxBytes As Integer = 16 * 1024 * 1024

  ''' <summary>The sample rate the module is rendered at (the engine converts if it mixes at another).</summary>
  Public Property SampleRate As Integer = 44100

  ''' <summary>How far apart the left and right are; see <see cref="ModPlayer.StereoSeparation"/>.</summary>
  Public Property StereoSeparation As Single = 0.5F

  ''' <summary>Plays at the pitch of an NTSC Amiga instead of a PAL one (0.9% higher); see <see cref="ModPlayer.Ntsc"/>.</summary>
  Public Property Ntsc As Boolean

  ''' <summary>Raised each time a module is opened, with the player that will play it, so that a game can show where the song is (<see cref="ModPlayer.Order"/>, <see cref="ModPlayer.Row"/>, <see cref="ModPlayer.ChannelLevel"/>). It can run on any thread, and the engine also opens a file once to find out what it is.</summary>
  Public Event Opened(player As ModPlayer)

  Public Function Open(data As Stream) As IAudioSource Implements IAudioDecoder.Open

    If data Is Nothing Then Return Nothing
    Using data
      If Not data.CanRead Then Return Nothing
      Using copy As New MemoryStream
        data.CopyTo(copy)
        If copy.Length > MaxBytes Then Return Nothing
        Dim song = ModSong.Load(copy.ToArray())
        If song Is Nothing Then Return Nothing
        Dim player As New ModPlayer(song, SampleRate) With {.StereoSeparation = StereoSeparation, .Ntsc = Ntsc}
        RaiseEvent Opened(player)
        Return player
      End Using
    End Using

  End Function

End Class
