Imports System.IO
Imports System.Threading
Imports VbPixelGameEngine.PixelGameEngine

''' <summary>
''' The built-in <see cref="IAudioEngine"/>: a software mixer. It mixes every playing sound into blocks of 16-bit sound on its
''' own thread and gives them to an <see cref="Sound.IAudioOutput"/> (the sound card; waveOut on Windows, ALSA on Linux, or one of
''' your own). Short sounds are decoded to memory when loaded; music is decoded as it plays, so a long sound needs no memory
''' for the whole. File formats come from <see cref="IAudioDecoder"/>s: WAV is built in, others are added with
''' <see cref="Sound.AddDecoder"/>.
''' </summary>
Public NotInheritable Class SoftwareAudioEngine
  Implements IAudioEngine, IUserSound, IPumpedAudioEngine, IPausableAudioEngine, IMasterMixer

  Private NotInheritable Class Entry
    Public Sample As Sound.AudioSample
    Public Music As Byte()
    Public Decoder As IAudioDecoder
  End Class

  Private NotInheritable Class Voice
    Public Entry As Entry
    Public Id As Integer
    Public Position As Double       ' in frames; for music, within Buffer
    Public Finished As Boolean
    Public Looping As Boolean
    Public FlagForStop As Boolean
    Public Volume As Single = 1.0F
    ' Music only
    Public Source As IAudioSource
    Public Buffer As Single()
    Public BufferFrames As Integer
    Public SourceEnded As Boolean
  End Class

  Private ReadOnly m_lock As New Object
  Private ReadOnly m_entries As New List(Of Entry)
  Private ReadOnly m_active As New List(Of Voice)
  Private ReadOnly m_pending As New List(Of Voice)   ' started by Play; they join the mix at the start of the next frame
  Private ReadOnly m_finishedSources As New List(Of IAudioSource)

  Private m_output As Sound.IAudioOutput
  Private m_thread As Thread
  Private m_pumped As IPumpedAudioOutput
  Private m_pumpBlock As Short()
  Private m_pumpTime As Double
  Private m_pumpBlocks As Integer
  Private m_running As Boolean
  Private m_sampleRate As Integer = 44100
  Private m_channels As Integer = 1
  Private m_blockSamples As Integer
  Private m_synth As Func(Of Integer, Single, Single, Single)
  Private m_filter As Func(Of Integer, Single, Single, Single)

  ''' <summary>An engine that plays through the sound card of this system.</summary>
  Public Sub New()
  End Sub

  ''' <summary>An engine that plays through an output of your own. The engine owns it and disposes it.</summary>
  Public Sub New(output As Sound.IAudioOutput)
    m_output = output
  End Sub

  Public Function Open(settings As AudioSettings) As Boolean Implements IAudioEngine.Open

    Dim output = m_output
    If output Is Nothing Then
      If OperatingSystem.IsWindows() Then
        output = New WaveOutAudioOutput
      ElseIf OperatingSystem.IsLinux() Then
        output = New AlsaAudioOutput
      End If
    End If
    If output Is Nothing Then Return False

    ' A block has to hold whole frames
    Dim channels = settings.Channels
    Dim blockSamples = settings.BlockSamples
    If settings.SampleRate < 1 OrElse channels < 1 OrElse settings.Blocks < 1 Then Return False
    blockSamples -= blockSamples Mod channels
    If blockSamples < channels Then Return False

    Dim opened As Boolean
    Try
      opened = output.Open(settings.SampleRate, channels, settings.Blocks, blockSamples)
    Catch ex As Exception When TypeOf ex Is DllNotFoundException OrElse TypeOf ex Is EntryPointNotFoundException
      opened = False
    End Try
    If Not opened Then
      output.Dispose()
      m_output = Nothing
      Return False
    End If

    m_output = output
    m_sampleRate = settings.SampleRate
    m_channels = channels
    m_blockSamples = blockSamples
    m_pumped = TryCast(output, IPumpedAudioOutput)
    If m_pumped IsNot Nothing Then
      ' No thread: the program calls Pump
      m_pumpBlock = New Short(blockSamples - 1) {}
      m_pumpBlocks = settings.Blocks
      Return True
    End If
    Volatile.Write(m_running, True)
    m_thread = New Thread(AddressOf AudioThread) With {.IsBackground = True, .Name = "Sound"}
    m_thread.Start()
    Return True

  End Function

  Public Sub Dispose() Implements IDisposable.Dispose

    Volatile.Write(m_running, False)

    If m_thread IsNot Nothing Then
      m_thread.Join(2000)
      m_thread = Nothing
    End If

    If m_output IsNot Nothing Then
      m_output.Dispose()
      m_output = Nothing
    End If

    Dim sources As New List(Of IAudioSource)
    SyncLock m_lock
      For Each v In m_active : If v.Source IsNot Nothing Then sources.Add(v.Source)
      Next
      For Each v In m_pending : If v.Source IsNot Nothing Then sources.Add(v.Source)
      Next
      sources.AddRange(m_finishedSources)
      m_active.Clear()
      m_pending.Clear()
      m_finishedSources.Clear()
    End SyncLock
    For Each s In sources : s.Dispose() : Next

  End Sub

#Region "Loading"

  Public Function LoadSample(data As Byte()) As Integer Implements IAudioEngine.LoadSample

    If data Is Nothing Then Return -1

    Dim sample As New Sound.AudioSample
    If sample.LoadFromMemory(data) <> RCode.Ok Then

      ' Not a wave: decode the whole of it with whichever decoder knows the format
      For Each decoder In Sound.Decoders()
        Dim source = decoder.Open(New MemoryStream(data, False))
        If source Is Nothing Then Continue For
        Using source
          Dim values As New List(Of Single)
          Dim chunk(8191) As Single
          Do
            Dim n = source.Read(chunk, 0, chunk.Length)
            If n <= 0 Then Exit Do
            For i = 0 To n - 1 : values.Add(chunk(i)) : Next
          Loop
          sample.SetData(values.ToArray(), source.SampleRate, source.Channels)
        End Using
        Exit For
      Next

    End If

    If Not sample.SampleValid Then Return -1
    Return Add(New Entry With {.Sample = sample})

  End Function

  Public Function LoadMusic(data As Byte()) As Integer Implements IAudioEngine.LoadMusic

    If data Is Nothing Then Return -1

    ' Find the decoder that knows the format, by opening the file once
    Dim candidates As New List(Of IAudioDecoder) From {New WavDecoder}
    candidates.AddRange(Sound.Decoders())
    For Each decoder In candidates
      Dim source = decoder.Open(New MemoryStream(data, False))
      If source Is Nothing Then Continue For
      source.Dispose()
      Return Add(New Entry With {.Music = data, .Decoder = decoder})
    Next

    Return -1

  End Function

  Private Function Add(e As Entry) As Integer
    SyncLock m_lock
      m_entries.Add(e)
      Return m_entries.Count
    End SyncLock
  End Function

#End Region

#Region "Playing"

  Public Sub Play(id As Integer, looping As Boolean, volume As Single) Implements IAudioEngine.Play

    Dim e As Entry
    SyncLock m_lock
      If id < 1 OrElse id > m_entries.Count Then Return
      e = m_entries(id - 1)
    End SyncLock

    Dim v As New Voice With {.Entry = e, .Id = id, .Looping = looping, .Volume = volume}

    If e.Music IsNot Nothing Then
      v.Source = e.Decoder.Open(New MemoryStream(e.Music, False))
      If v.Source Is Nothing Then Return
      v.Buffer = New Single(16383 * Math.Max(v.Source.Channels, 1) - 1) {}
    End If

    SyncLock m_lock
      m_pending.Add(v)
    End SyncLock

  End Sub

  Public Sub StopPlaying(id As Integer) Implements IAudioEngine.StopPlaying
    SyncLock m_lock
      Dim s = m_active.Find(Function(p) p.Id = id AndAlso Not p.Finished AndAlso Not p.FlagForStop)
      If s Is Nothing Then s = m_pending.Find(Function(p) p.Id = id AndAlso Not p.FlagForStop)
      If s IsNot Nothing Then s.FlagForStop = True
    End SyncLock
  End Sub

  Private m_paused As Boolean

  ''' <summary>While True the mixer sends silence and leaves every sound where it is, so playing carries on from the same place.</summary>
  Public Property Paused As Boolean Implements IPausableAudioEngine.Paused
    Get
      Return Volatile.Read(m_paused)
    End Get
    Set(value As Boolean)
      Volatile.Write(m_paused, value)
    End Set
  End Property

  Private m_masterVolume As Single = 1.0F
  Private m_softLimit As Boolean = True

  ''' <summary>The overall volume, applied to the whole mix (after the user filter) before it is limited. 0 is silence, 1 the mix as it is.</summary>
  Public Property MasterVolume As Single Implements IMasterMixer.MasterVolume
    Get
      Return Volatile.Read(m_masterVolume)
    End Get
    Set(value As Single)
      Volatile.Write(m_masterVolume, If(Single.IsNaN(value), 0.0F, Math.Max(0.0F, value)))
    End Set
  End Property

  ''' <summary>True (the default): above SoftKnee a peak bends smoothly toward 1 instead of being cut off, which sounds far less harsh when sounds pile up.</summary>
  Public Property SoftLimit As Boolean Implements IMasterMixer.SoftLimit
    Get
      Return Volatile.Read(m_softLimit)
    End Get
    Set(value As Boolean)
      Volatile.Write(m_softLimit, value)
    End Set
  End Property

  ' Below the knee the mix is untouched; above it, the curve starts with the same slope and levels off at 1
  Private Const SoftKnee As Single = 0.8F

  Private Shared Function Limit(v As Single, soft As Boolean) As Single
    Dim a = Math.Abs(v)
    If soft AndAlso a > SoftKnee Then
      Const room As Single = 1.0F - SoftKnee
      a = SoftKnee + room * CSng(Math.Tanh((a - SoftKnee) / room))
      Return If(v < 0.0F, -a, a)
    End If
    Return Math.Clamp(v, -1.0F, 1.0F)
  End Function

  Public Sub StopAll() Implements IAudioEngine.StopAll
    SyncLock m_lock
      For Each s In m_active : s.FlagForStop = True : Next
      For Each s In m_pending : s.FlagForStop = True : Next
    End SyncLock
  End Sub

  Public Sub SetUserSynthFunction(func As Func(Of Integer, Single, Single, Single)) Implements IUserSound.SetUserSynthFunction
    m_synth = func
  End Sub

  Public Sub SetUserFilterFunction(func As Func(Of Integer, Single, Single, Single)) Implements IUserSound.SetUserFilterFunction
    m_filter = func
  End Sub

  ''' <summary>Mixes one sample for one channel. The audio thread calls it for channel 0, 1, ... in turn for every frame; playback moves forward after the last channel.</summary>
  Public Function GetMixerOutput(channel As Integer, globalTime As Single, timeStep As Single) As Single Implements IUserSound.GetMixerOutput

    Dim mix = 0.0F

    SyncLock m_lock
      Dim lastChannel = channel >= m_channels - 1

      ' New sounds start with a whole frame, so a stereo wave never begins on its second channel
      If channel = 0 AndAlso m_pending.Count > 0 Then
        m_active.AddRange(m_pending)
        m_pending.Clear()
      End If

      For Each s In m_active
        If s.Finished Then Continue For

        If s.FlagForStop Then
          s.Looping = False
          s.Finished = True
          Continue For
        End If

        If s.Source IsNot Nothing Then
          mix += MixMusic(s, channel, lastChannel)
        Else
          mix += MixSample(s, channel, lastChannel)
        End If
      Next

      If lastChannel Then
        For Each s In m_active
          If s.Finished AndAlso s.Source IsNot Nothing Then m_finishedSources.Add(s.Source)
        Next
        m_active.RemoveAll(Function(p) p.Finished)
      End If
    End SyncLock

    ' The application may be making sound of its own; this is outside the lock in case it calls back in
    Dim synth = m_synth
    If synth IsNot Nothing Then mix += synth(channel, globalTime, timeStep)

    Dim filter = m_filter
    If filter IsNot Nothing Then Return filter(channel, globalTime, mix)

    Return mix

  End Function

  Private Function MixSample(s As Voice, channel As Integer, lastChannel As Boolean) As Single

    Dim a = s.Entry.Sample
    Dim index = CInt(Math.Floor(s.Position))
    If index >= a.Samples Then
      s.Finished = True
      Return 0.0F
    End If

    ' A mono wave plays on every channel; otherwise a channel the wave lacks plays its last one
    Dim value = a.Data(index * a.Channels + Math.Min(channel, a.Channels - 1)) * s.Volume

    If lastChannel Then
      s.Position += a.SampleRate / CDbl(m_sampleRate)
      If s.Position >= a.Samples Then
        If s.Looping Then
          s.Position -= Math.Floor(s.Position / a.Samples) * a.Samples
        Else
          s.Finished = True
        End If
      End If
    End If

    Return value

  End Function

  Private Function MixMusic(s As Voice, channel As Integer, lastChannel As Boolean) As Single

    Dim index = CInt(Math.Floor(s.Position))
    If index >= s.BufferFrames Then
      ' Either the end, or the decoder is behind: play silence and wait
      If s.SourceEnded Then s.Finished = True
      Return 0.0F
    End If

    Dim sourceChannels = s.Source.Channels
    Dim value As Single
    If m_channels = 1 AndAlso sourceChannels > 1 Then
      For c = 0 To sourceChannels - 1 : value += s.Buffer(index * sourceChannels + c) : Next
      value /= sourceChannels
    Else
      value = s.Buffer(index * sourceChannels + Math.Min(channel, sourceChannels - 1))
    End If

    If lastChannel Then s.Position += s.Source.SampleRate / CDbl(m_sampleRate)

    Return value * s.Volume

  End Function

#End Region

#Region "The mixer thread"

  ' Music is decoded ahead of the mix, outside the lock, so that PlaySample and StopSample are never held up by a decoder
  Private Sub Refill()

    Dim streams As New List(Of Voice)
    SyncLock m_lock
      For Each v In m_active : If v.Source IsNot Nothing AndAlso Not v.Finished Then streams.Add(v)
      Next
      For Each v In m_pending : If v.Source IsNot Nothing Then streams.Add(v)
      Next
    End SyncLock

    For Each v In streams
      Refill(v)
    Next

    Dim done As IAudioSource() = Nothing
    SyncLock m_lock
      If m_finishedSources.Count > 0 Then
        done = m_finishedSources.ToArray()
        m_finishedSources.Clear()
      End If
    End SyncLock
    If done IsNot Nothing Then
      For Each s In done : s.Dispose() : Next
    End If

  End Sub

  Private Sub Refill(v As Voice)

    Dim channels = Math.Max(v.Source.Channels, 1)

    ' Drop the frames that have been played
    Dim consumed = Math.Min(CInt(Math.Floor(v.Position)), v.BufferFrames)
    If consumed > 0 Then
      Array.Copy(v.Buffer, consumed * channels, v.Buffer, 0, (v.BufferFrames - consumed) * channels)
      v.BufferFrames -= consumed
      v.Position -= consumed
    End If

    ' Have at least the next block's worth ready
    Dim capacity = v.Buffer.Length \ channels
    Dim ratio = v.Source.SampleRate / CDbl(m_sampleRate)
    Dim want = Math.Min(capacity, CInt(Math.Ceiling((m_blockSamples \ m_channels) * ratio)) + 8)

    Dim justRewound = False
    While v.BufferFrames < want AndAlso Not v.SourceEnded
      Dim n = v.Source.Read(v.Buffer, v.BufferFrames * channels, Math.Min(capacity - v.BufferFrames, 2048) * channels)
      If n <= 0 Then
        If v.Looping AndAlso Not justRewound AndAlso v.Source.Rewind() Then
          justRewound = True
        Else
          v.SourceEnded = True
        End If
      Else
        v.BufferFrames += n \ channels
        justRewound = False
      End If
    End While

  End Sub

  ' Fills one block with mixed sound
  Private Sub MixBlock(block As Short(), ByRef globalTime As Double)

    ' On hold: silence, and nothing is read or moved
    If Paused Then
      Array.Clear(block)
      Return
    End If

    Refill()

    Dim channels = m_channels
    Dim timeStep = 1.0F / m_sampleRate
    Dim master = MasterVolume, soft = SoftLimit
    For n = 0 To m_blockSamples - 1 Step channels
      Dim t = CSng(globalTime + timeStep * (n \ channels))
      For c = 0 To channels - 1
        Dim v = GetMixerOutput(c, t, timeStep)
        If Single.IsNaN(v) Then v = 0.0F
        block(n + c) = CShort(Fix(Limit(v * master, soft) * 32767.0F))
      Next
    Next
    globalTime += timeStep * (m_blockSamples \ channels)

  End Sub

  ''' <summary>With an <see cref="IPumpedAudioOutput"/>: mixes blocks for as long as the output wants them (and no more than its queue holds). Does nothing otherwise, when the engine has a thread of its own.</summary>
  Public Sub Pump() Implements IPumpedAudioEngine.Pump
    Dim output = m_pumped
    If output Is Nothing Then Return
    Dim n = 0
    While n < m_pumpBlocks AndAlso output.WantsBlock()
      MixBlock(m_pumpBlock, m_pumpTime)
      If Not output.Write(m_pumpBlock) Then Exit While
      n += 1
    End While
  End Sub

  ' Gives blocks to the output, which makes this wait when the device is full
  Private Sub AudioThread()

    Dim output = m_output
    Dim block(m_blockSamples - 1) As Short
    Dim globalTime As Double = 0

    While Volatile.Read(m_running)
      MixBlock(block, globalTime)
      If Not output.Write(block) Then Exit While
    End While

  End Sub

#End Region

End Class

''' <summary>WAV, as a decoder, so that a wave can be played as music too.</summary>
Friend NotInheritable Class WavDecoder
  Implements IAudioDecoder

  Public Function Open(data As Stream) As IAudioSource Implements IAudioDecoder.Open
    Dim bytes As Byte()
    Using data
      Using copy As New MemoryStream
        data.CopyTo(copy)
        bytes = copy.ToArray()
      End Using
    End Using
    Dim sample As New Sound.AudioSample
    If sample.LoadFromMemory(bytes) <> RCode.Ok Then Return Nothing
    Return New SampleSource(sample)
  End Function

  Private NotInheritable Class SampleSource
    Implements IAudioSource

    Private ReadOnly m_sample As Sound.AudioSample
    Private m_frame As Integer

    Public Sub New(sample As Sound.AudioSample)
      m_sample = sample
    End Sub

    Public ReadOnly Property SampleRate As Integer Implements IAudioSource.SampleRate
      Get
        Return m_sample.SampleRate
      End Get
    End Property

    Public ReadOnly Property Channels As Integer Implements IAudioSource.Channels
      Get
        Return m_sample.Channels
      End Get
    End Property

    Public Function Read(buffer As Single(), offset As Integer, count As Integer) As Integer Implements IAudioSource.Read
      Dim frames = Math.Min(count \ m_sample.Channels, m_sample.Samples - m_frame)
      If frames <= 0 Then Return 0
      Array.Copy(m_sample.Data, m_frame * m_sample.Channels, buffer, offset, frames * m_sample.Channels)
      m_frame += frames
      Return frames * m_sample.Channels
    End Function

    Public Function Rewind() As Boolean Implements IAudioSource.Rewind
      m_frame = 0
      Return True
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
    End Sub

  End Class

End Class
