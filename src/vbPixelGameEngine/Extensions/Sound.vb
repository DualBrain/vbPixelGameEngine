Imports System.Runtime.InteropServices
Imports System.Threading
Imports VbPixelGameEngine.PixelGameEngine

' Port of olcPGEX_Sound v0.4: wave playback and a user synth, through a software mixer.
'
' The mixer is plain code; the sound card is reached through an IAudioOutput. InitialiseAudio picks the one for
' this platform (the Windows waveOut API, or ALSA on Linux), and the second overload takes any IAudioOutput, so a
' game that prefers OpenAL, NAudio or anything else can supply its own.
'
'   Sound.InitialiseAudio()                          ' 44.1 kHz, mono, as in the original
'   Dim ping = Sound.LoadAudioSample("ping.wav")     ' an id of 1 or more; -1 if the file could not be used
'   Sound.PlaySample(ping)                           ' or PlaySample(ping, True) to loop it
'   Sound.SetUserSynthFunction(Function(channel, time, timeStep) CSng(Math.Sin(2 * Math.PI * 440 * time)) * 0.2F)
'   ...
'   Sound.DestroyAudio()
'
' Differences from the C++ original, apart from the output being replaceable:
'   - The playing list is locked, so PlaySample and StopSample are safe to call from the game thread.
'   - With more than one channel the original advanced every sample once per channel (a stereo mix played at double
'     speed) and a mono wave read past its buffer for the second channel. Here a sample advances once per frame, and a
'     mono wave plays on every channel.
'   - A wave may have any sample rate; it is stepped through at the right speed for the mixer's rate (the original
'     accepted 44100 Hz only). Only 16-bit PCM is supported, as in the original.
'   - Unknown ids are ignored, a damaged file no longer loops forever, and DestroyAudio shuts the thread and device down.
'   - The ALSA version of the original skipped the clipping step; the mixed signal is always clipped to -1..1.
'   - The names (InitialiseAudio, ...) are the original's.
'
' Latency: the mixer keeps blocks x blockSamples values queued (8 x 512 by default, about 93 ms at 44.1 kHz), and a sound
' started now is heard after that queue drains. For something reactive, ask for less: InitialiseAudio(44100, 1, 4, 256) is
' about 23 ms. Too small a queue can click when the machine is busy, and Windows' waveOut does worse than click: with less
' than about 100 ms queued, music played slowed down and wobbly in testing. Stereo halves the time (a block holds values for
' all the channels), so 8 x 4096 values of stereo is about 370 ms, a safe choice for music. The operating system's own audio
' layer adds more.

' Container class for sound
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public Class Sound
  Inherits PgeExtension

  ''' <summary>A wave file, read into memory as floating point samples between -1 and 1.</summary>
  Public NotInheritable Class AudioSample

    Private m_data As Single() = Array.Empty(Of Single)()
    Private m_sampleRate As Integer
    Private m_channels As Integer
    Private m_frames As Integer
    Private m_valid As Boolean

    Public Sub New()
    End Sub

    Public Sub New(wavFile As String, Optional pack As ResourcePack = Nothing)
      LoadFromFile(wavFile, pack)
    End Sub

    ''' <summary>Samples per second of the wave.</summary>
    Public ReadOnly Property SampleRate As Integer
      Get
        Return m_sampleRate
      End Get
    End Property

    Public ReadOnly Property Channels As Integer
      Get
        Return m_channels
      End Get
    End Property

    ''' <summary>The number of sample frames: one value per channel each.</summary>
    Public ReadOnly Property Samples As Integer
      Get
        Return m_frames
      End Get
    End Property

    ''' <summary>True once a wave has been loaded successfully.</summary>
    Public ReadOnly Property SampleValid As Boolean
      Get
        Return m_valid
      End Get
    End Property

    ''' <summary>Interleaved samples, one value per channel for each frame.</summary>
    Friend ReadOnly Property Data As Single()
      Get
        Return m_data
      End Get
    End Property

    ''' <summary>Loads a 16-bit PCM wave from a file, or from a resource pack when one is given. NoFile means it could not be read; Fail means it is not a wave this extension can play.</summary>
    Public Function LoadFromFile(wavFile As String, Optional pack As ResourcePack = Nothing) As RCode

      Dim bytes As Byte()
      Try
        If pack IsNot Nothing Then
          bytes = pack.GetFileBuffer(wavFile).Data
        Else
          bytes = IO.File.ReadAllBytes(wavFile)
        End If
      Catch ex As Exception When TypeOf ex Is IO.IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is NotSupportedException OrElse TypeOf ex Is KeyNotFoundException OrElse TypeOf ex Is InvalidOperationException
        Return RCode.NoFile
      End Try

      Return LoadFromMemory(bytes)

    End Function

    ''' <summary>Takes sound that was decoded elsewhere: interleaved values between -1 and 1.</summary>
    Friend Sub SetData(values As Single(), sampleRate As Integer, channels As Integer)
      If values Is Nothing OrElse sampleRate < 1 OrElse channels < 1 Then Return
      m_data = values
      m_sampleRate = sampleRate
      m_channels = channels
      m_frames = values.Length \ channels
      m_valid = True
    End Sub

    ''' <summary>Loads a 16-bit PCM wave held in memory, such as one that was generated or embedded.</summary>
    Public Function LoadFromMemory(wav As Byte()) As RCode

      m_valid = False
      m_data = Array.Empty(Of Single)()
      m_frames = 0

      If wav Is Nothing OrElse Not Parse(wav) Then Return RCode.Fail

      m_valid = True
      Return RCode.Ok

    End Function

    Private Shared Function HasTag(b As Byte(), offset As Integer, tag As String) As Boolean
      If offset + 4 > b.Length Then Return False
      For i = 0 To 3
        If b(offset + i) <> AscW(tag(i)) Then Return False
      Next
      Return True
    End Function

    Private Function Parse(b As Byte()) As Boolean

      If b.Length < 12 OrElse Not HasTag(b, 0, "RIFF") OrElse Not HasTag(b, 8, "WAVE") Then Return False

      Dim position As Long = 12
      Dim haveFormat = False
      Dim formatTag, channels, bits As Integer
      Dim rate As Long

      While position + 8 <= b.Length
        Dim p = CInt(position)
        Dim size As Long = BitConverter.ToUInt32(b, p + 4)
        Dim body = p + 8

        If HasTag(b, p, "fmt ") Then
          If size < 16 OrElse body + 16 > b.Length Then Return False
          formatTag = BitConverter.ToUInt16(b, body)
          channels = BitConverter.ToUInt16(b, body + 2)
          rate = BitConverter.ToUInt32(b, body + 4)
          bits = BitConverter.ToUInt16(b, body + 14)
          ' WAVE_FORMAT_EXTENSIBLE keeps the real format in its sub format
          If formatTag = &HFFFE AndAlso size >= 26 AndAlso body + 26 <= b.Length Then formatTag = BitConverter.ToUInt16(b, body + 24)
          haveFormat = True

        ElseIf HasTag(b, p, "data") Then
          If Not haveFormat OrElse formatTag <> 1 OrElse bits <> 16 OrElse channels < 1 OrElse rate < 1 OrElse rate > Integer.MaxValue Then Return False

          ' A file cut short still plays what it has
          Dim available = Math.Min(size, CLng(b.Length - body))
          Dim frames = CInt(available \ (channels * 2))
          Dim values(frames * channels - 1) As Single
          For i = 0 To values.Length - 1
            values(i) = BitConverter.ToInt16(b, body + i * 2) / 32767.0F
          Next

          m_data = values
          m_frames = frames
          m_channels = channels
          m_sampleRate = CInt(rate)
          Return True
        End If

        ' Chunks are padded to an even length
        position = body + size + (size And 1)
      End While

      Return False

    End Function

  End Class

  ''' <summary>Where the mixed sound goes. Implement it to play through a different library.</summary>
  Public Interface IAudioOutput
    Inherits IDisposable

    ''' <summary>Opens the device for 16-bit samples, interleaved by channel. A block holds <paramref name="blockSamples"/> values in total (so blockSamples / channels frames); up to <paramref name="blockCount"/> blocks may be queued.</summary>
    Function Open(sampleRate As Integer, channels As Integer, blockCount As Integer, blockSamples As Integer) As Boolean

    ''' <summary>Queues one block, waiting while the device is as full as it should be. Returns False once the output is closing.</summary>
    Function Write(block As Short()) As Boolean
  End Interface

  Private Shared m_engine As IAudioEngine
  Private Shared m_decoders As IAudioDecoder() = Array.Empty(Of IAudioDecoder)()
  Private Shared m_synth As Func(Of Integer, Single, Single, Single)
  Private Shared m_filter As Func(Of Integer, Single, Single, Single)
  Private Shared ReadOnly m_lock As New Object

  ''' <summary>Opens the sound engine for this platform (<see cref="AudioBackend.Default"/>) and starts it. Returns False if there is no way to play sound here.</summary>
  Public Shared Function InitialiseAudio(Optional sampleRate As Integer = 44100, Optional channels As Integer = 1, Optional blocks As Integer = 8, Optional blockSamples As Integer = 512) As Boolean
    Dim backend = AudioBackend.Default
    If backend Is Nothing Then Return False
    Return InitialiseAudio(backend, sampleRate, channels, blocks, blockSamples)
  End Function

  ''' <summary>For a system where the program has no sound thread (a web page): call this once per frame, or more often, to mix what the output wants. Does nothing when the engine has a thread.</summary>
  Public Shared Sub Pump()
    Dim engine = TryCast(m_engine, IPumpedAudioEngine)
    If engine IsNot Nothing Then engine.Pump()
  End Sub

  ''' <summary>Opens the sound engine of a backend you chose, for example your own.</summary>
  Public Shared Function InitialiseAudio(backend As AudioBackend, Optional sampleRate As Integer = 44100, Optional channels As Integer = 1, Optional blocks As Integer = 8, Optional blockSamples As Integer = 512) As Boolean
    ArgumentNullException.ThrowIfNull(backend)
    Return InitialiseAudio(backend.CreateEngine(), sampleRate, channels, blocks, blockSamples)
  End Function

  ''' <summary>Starts the software mixer on a sound output of your own. Sound owns it from here and disposes it in DestroyAudio.</summary>
  Public Shared Function InitialiseAudio(output As IAudioOutput, Optional sampleRate As Integer = 44100, Optional channels As Integer = 1, Optional blocks As Integer = 8, Optional blockSamples As Integer = 512) As Boolean
    If output Is Nothing Then Return False
    Return InitialiseAudio(New SoftwareAudioEngine(output), sampleRate, channels, blocks, blockSamples)
  End Function

  ''' <summary>Opens a sound engine of your own. Sound owns it from here and disposes it in DestroyAudio.</summary>
  Public Shared Function InitialiseAudio(engine As IAudioEngine, Optional sampleRate As Integer = 44100, Optional channels As Integer = 1, Optional blocks As Integer = 8, Optional blockSamples As Integer = 512) As Boolean

    DestroyAudio()
    If engine Is Nothing Then Return False

    Dim opened As Boolean
    Try
      opened = engine.Open(New AudioSettings With {.SampleRate = sampleRate, .Channels = channels, .Blocks = blocks, .BlockSamples = blockSamples})
    Catch ex As Exception When TypeOf ex Is DllNotFoundException OrElse TypeOf ex Is EntryPointNotFoundException
      opened = False
    End Try
    If Not opened Then
      engine.Dispose()
      Return False
    End If

    m_engine = engine
    Dim user = TryCast(engine, IUserSound)
    If user IsNot Nothing Then
      user.SetUserSynthFunction(m_synth)
      user.SetUserFilterFunction(m_filter)
    End If
    Return True

  End Function

  ''' <summary>Stops the engine and closes the sound card. Sounds that were loaded are gone with the engine.</summary>
  Public Shared Sub DestroyAudio()
    Dim engine = m_engine
    m_engine = Nothing
    engine?.Dispose()
  End Sub

  ''' <summary>The engine that is playing now, or Nothing.</summary>
  Public Shared ReadOnly Property Engine As IAudioEngine
    Get
      Return m_engine
    End Get
  End Property

  ''' <summary>Teaches the software mixer a file format (an MP3 decoder, say). Do it before loading the sound.</summary>
  Public Shared Sub AddDecoder(decoder As IAudioDecoder)
    ArgumentNullException.ThrowIfNull(decoder)
    SyncLock m_lock
      m_decoders = m_decoders.Append(decoder).ToArray()
    End SyncLock
  End Sub

  Friend Shared Function Decoders() As IAudioDecoder()
    Return m_decoders
  End Function

  ''' <summary>Sets a function that is asked for a sample of your own sound, for each channel, as the mixer runs: (channel, time in seconds, time per sample). It runs on the audio thread, and is added to whatever is playing. Needs an engine that mixes in software.</summary>
  Public Shared Sub SetUserSynthFunction(func As Func(Of Integer, Single, Single, Single))
    m_synth = func
    TryCast(m_engine, IUserSound)?.SetUserSynthFunction(func)
  End Sub

  ''' <summary>Sets a function that can change each mixed sample before it is played: (channel, time in seconds, the mixed sample). It returns the sample to play. Needs an engine that mixes in software.</summary>
  Public Shared Sub SetUserFilterFunction(func As Func(Of Integer, Single, Single, Single))
    m_filter = func
    TryCast(m_engine, IUserSound)?.SetUserFilterFunction(func)
  End Sub

  ''' <summary>Loads a short sound from a file (or a resource pack) so that it can play at once. A wave always works; other formats need an engine that knows them. Returns its id (1 or more), or -1 if it could not be used. Initialise the audio first.</summary>
  Public Shared Function LoadAudioSample(wavFile As String, Optional pack As ResourcePack = Nothing) As Integer
    Return LoadAudioSample(ReadFile(wavFile, pack))
  End Function

  ''' <summary>Loads a short sound held in memory. Returns its id (1 or more), or -1 if it could not be used.</summary>
  Public Shared Function LoadAudioSample(wav As Byte()) As Integer
    Dim engine = m_engine
    If engine Is Nothing OrElse wav Is Nothing Then Return -1
    Return engine.LoadSample(wav)
  End Function

  ''' <summary>Loads a long sound such as music, which is decoded as it plays. Returns its id (1 or more), or -1 if it could not be used. Play it with <see cref="PlaySample"/>.</summary>
  Public Shared Function LoadMusic(file As String, Optional pack As ResourcePack = Nothing) As Integer
    Return LoadMusic(ReadFile(file, pack))
  End Function

  ''' <summary>Loads a long sound held in memory.</summary>
  Public Shared Function LoadMusic(data As Byte()) As Integer
    Dim engine = m_engine
    If engine Is Nothing OrElse data Is Nothing Then Return -1
    Return engine.LoadMusic(data)
  End Function

  Private Shared Function ReadFile(file As String, pack As ResourcePack) As Byte()
    Try
      If pack IsNot Nothing Then Return pack.GetFileBuffer(file).Data
      Return IO.File.ReadAllBytes(file)
    Catch ex As Exception When TypeOf ex Is IO.IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is NotSupportedException OrElse TypeOf ex Is KeyNotFoundException OrElse TypeOf ex Is InvalidOperationException
      Return Nothing
    End Try
  End Function

  ''' <summary>Starts playing a loaded sound or music. The same one can be playing several times at once.</summary>
  Public Shared Sub PlaySample(id As Integer, Optional looping As Boolean = False, Optional volume As Single = 1.0F)
    m_engine?.Play(id, looping, volume)
  End Sub

  ''' <summary>Stops the first instance of a sound that is playing.</summary>
  Public Shared Sub StopSample(id As Integer)
    m_engine?.StopPlaying(id)
  End Sub

  Public Shared Sub StopAll()
    m_engine?.StopAll()
  End Sub

  ''' <summary>
  ''' Puts all sound on hold (True), or lets it carry on from where it was (False). Sound that has already been queued to the
  ''' sound card plays out first, so the silence comes a fraction of a second later. Needs an engine that can pause
  ''' (<see cref="IPausableAudioEngine"/>, as the software mixer does); for another engine, it does nothing and reads False.
  ''' </summary>
  Public Shared Property Paused As Boolean
    Get
      Dim engine = TryCast(m_engine, IPausableAudioEngine)
      Return engine IsNot Nothing AndAlso engine.Paused
    End Get
    Set(value As Boolean)
      Dim engine = TryCast(m_engine, IPausableAudioEngine)
      If engine IsNot Nothing Then engine.Paused = value
    End Set
  End Property

  ''' <summary>
  ''' The overall volume of everything that is playing: 0 is silence, 1 (the default) leaves the mix as it is, more amplifies. Good for a
  ''' volume setting or a fade out. Needs an engine that has one (<see cref="IMasterMixer"/>, as the software mixer does); for
  ''' another engine, it does nothing and reads 1.
  ''' </summary>
  Public Shared Property MasterVolume As Single
    Get
      Dim engine = TryCast(m_engine, IMasterMixer)
      Return If(engine Is Nothing, 1.0F, engine.MasterVolume)
    End Get
    Set(value As Single)
      Dim engine = TryCast(m_engine, IMasterMixer)
      If engine IsNot Nothing Then engine.MasterVolume = value
    End Set
  End Property

  ''' <summary>
  ''' True (the default): when sounds pile up, peaks above about 0.8 bend smoothly toward the limit instead of being cut off, which
  ''' sounds much less harsh. False: the mix is cut off at the limit, as the original does. Needs an engine with
  ''' <see cref="IMasterMixer"/>; for another engine, it does nothing and reads False.
  ''' </summary>
  Public Shared Property SoftLimit As Boolean
    Get
      Dim engine = TryCast(m_engine, IMasterMixer)
      Return engine IsNot Nothing AndAlso engine.SoftLimit
    End Get
    Set(value As Boolean)
      Dim engine = TryCast(m_engine, IMasterMixer)
      If engine IsNot Nothing Then engine.SoftLimit = value
    End Set
  End Property

  ''' <summary>Mixes one sample for one channel (the original's public mixer call). Only an engine that mixes in software has one; otherwise 0.</summary>
  Public Shared Function GetMixerOutput(channel As Integer, globalTime As Single, timeStep As Single) As Single
    Dim user = TryCast(m_engine, IUserSound)
    Return If(user Is Nothing, 0.0F, user.GetMixerOutput(channel, globalTime, timeStep))
  End Function

End Class

' ===== Windows: waveOut ======================================================================================

Friend NotInheritable Class WaveOutAudioOutput
  Implements Sound.IAudioOutput

  Private Const WAVE_MAPPER As UInteger = &HFFFFFFFFUI
  Private Const CALLBACK_FUNCTION As UInteger = &H30000UI
  Private Const WOM_DONE As UInteger = &H3BDUI
  Private Const WHDR_PREPARED As Integer = 2
  Private Const OffsetFlags As Integer = 24

  <StructLayout(LayoutKind.Sequential)>
  Private Structure WaveFormatEx
    Public wFormatTag As UShort
    Public nChannels As UShort
    Public nSamplesPerSec As UInteger
    Public nAvgBytesPerSec As UInteger
    Public nBlockAlign As UShort
    Public wBitsPerSample As UShort
    Public cbSize As UShort
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure WaveHdr
    Public lpData As IntPtr
    Public dwBufferLength As UInteger
    Public dwBytesRecorded As UInteger
    Public dwUser As IntPtr
    Public dwFlags As UInteger
    Public dwLoops As UInteger
    Public lpNext As IntPtr
    Public reserved As IntPtr
  End Structure

  Private Delegate Sub WaveOutProc(hwo As IntPtr, uMsg As UInteger, dwInstance As IntPtr, dwParam1 As IntPtr, dwParam2 As IntPtr)

  <DllImport("winmm.dll")>
  Private Shared Function waveOutOpen(ByRef hwo As IntPtr, deviceId As UInteger, ByRef format As WaveFormatEx, callback As WaveOutProc, instance As IntPtr, flags As UInteger) As UInteger
  End Function

  <DllImport("winmm.dll")>
  Private Shared Function waveOutPrepareHeader(hwo As IntPtr, header As IntPtr, size As UInteger) As UInteger
  End Function

  <DllImport("winmm.dll")>
  Private Shared Function waveOutUnprepareHeader(hwo As IntPtr, header As IntPtr, size As UInteger) As UInteger
  End Function

  <DllImport("winmm.dll")>
  Private Shared Function waveOutWrite(hwo As IntPtr, header As IntPtr, size As UInteger) As UInteger
  End Function

  <DllImport("winmm.dll")>
  Private Shared Function waveOutReset(hwo As IntPtr) As UInteger
  End Function

  <DllImport("winmm.dll")>
  Private Shared Function waveOutClose(hwo As IntPtr) As UInteger
  End Function

  Private ReadOnly m_callback As WaveOutProc = AddressOf OnWaveOut
  Private m_device As IntPtr
  Private m_data As IntPtr
  Private m_headers As IntPtr
  Private m_headerSize As Integer
  Private m_blockCount As Integer
  Private m_blockSamples As Integer
  Private m_current As Integer
  Private m_free As SemaphoreSlim
  Private m_closing As Boolean

  Public Function Open(sampleRate As Integer, channels As Integer, blockCount As Integer, blockSamples As Integer) As Boolean Implements Sound.IAudioOutput.Open

    m_blockCount = blockCount
    m_blockSamples = blockSamples
    m_free = New SemaphoreSlim(blockCount, blockCount)

    Dim format As New WaveFormatEx With {
      .wFormatTag = 1, ' WAVE_FORMAT_PCM
      .nChannels = CUShort(channels),
      .nSamplesPerSec = CUInt(sampleRate),
      .wBitsPerSample = 16,
      .nBlockAlign = CUShort(2 * channels),
      .nAvgBytesPerSec = CUInt(sampleRate * 2 * channels),
      .cbSize = 0}

    If waveOutOpen(m_device, WAVE_MAPPER, format, m_callback, IntPtr.Zero, CALLBACK_FUNCTION) <> 0 Then
      m_device = IntPtr.Zero
      Return False
    End If

    ' The driver keeps pointers to the headers and the audio, so they live in native memory
    Dim blockBytes = blockSamples * 2
    m_data = Marshal.AllocHGlobal(blockCount * blockBytes)
    Marshal.Copy(New Byte(blockCount * blockBytes - 1) {}, 0, m_data, blockCount * blockBytes)

    m_headerSize = Marshal.SizeOf(Of WaveHdr)()
    m_headers = Marshal.AllocHGlobal(blockCount * m_headerSize)
    Marshal.Copy(New Byte(blockCount * m_headerSize - 1) {}, 0, m_headers, blockCount * m_headerSize)
    For i = 0 To blockCount - 1
      Dim h As New WaveHdr With {.lpData = m_data + i * blockBytes, .dwBufferLength = CUInt(blockBytes)}
      Marshal.StructureToPtr(h, m_headers + i * m_headerSize, False)
    Next

    Return True

  End Function

  ' Runs on a system thread when the card has finished a block
  Private Sub OnWaveOut(hwo As IntPtr, uMsg As UInteger, dwInstance As IntPtr, dwParam1 As IntPtr, dwParam2 As IntPtr)
    If uMsg = WOM_DONE Then m_free.Release()
  End Sub

  Public Function Write(block As Short()) As Boolean Implements Sound.IAudioOutput.Write

    While Not m_free.Wait(50)
      If m_closing Then Return False
    End While
    If m_closing Then Return False

    Dim header = m_headers + m_current * m_headerSize
    If (Marshal.ReadInt32(header, OffsetFlags) And WHDR_PREPARED) <> 0 Then waveOutUnprepareHeader(m_device, header, CUInt(m_headerSize))

    Marshal.Copy(block, 0, m_data + m_current * m_blockSamples * 2, m_blockSamples)

    waveOutPrepareHeader(m_device, header, CUInt(m_headerSize))
    waveOutWrite(m_device, header, CUInt(m_headerSize))
    m_current = (m_current + 1) Mod m_blockCount
    Return True

  End Function

  Public Sub Dispose() Implements IDisposable.Dispose

    m_closing = True

    If m_device <> IntPtr.Zero Then
      waveOutReset(m_device)
      For i = 0 To m_blockCount - 1
        Dim header = m_headers + i * m_headerSize
        If (Marshal.ReadInt32(header, OffsetFlags) And WHDR_PREPARED) <> 0 Then waveOutUnprepareHeader(m_device, header, CUInt(m_headerSize))
      Next
      waveOutClose(m_device)
      m_device = IntPtr.Zero
    End If

    If m_headers <> IntPtr.Zero Then Marshal.FreeHGlobal(m_headers) : m_headers = IntPtr.Zero
    If m_data <> IntPtr.Zero Then Marshal.FreeHGlobal(m_data) : m_data = IntPtr.Zero

    GC.KeepAlive(m_callback)

  End Sub

End Class

' ===== Linux: ALSA ===========================================================================================

Friend NotInheritable Class AlsaAudioOutput
  Implements Sound.IAudioOutput

  Private Const SND_PCM_STREAM_PLAYBACK As Integer = 0
  Private Const SND_PCM_FORMAT_S16_LE As Integer = 2
  Private Const SND_PCM_ACCESS_RW_INTERLEAVED As Integer = 3

  <DllImport("libasound.so.2")>
  Private Shared Function snd_pcm_open(ByRef pcm As IntPtr, name As String, stream As Integer, mode As Integer) As Integer
  End Function

  <DllImport("libasound.so.2")>
  Private Shared Function snd_pcm_set_params(pcm As IntPtr, format As Integer, access As Integer, channels As UInteger, rate As UInteger, softResample As Integer, latency As UInteger) As Integer
  End Function

  <DllImport("libasound.so.2")>
  Private Shared Function snd_pcm_writei(pcm As IntPtr, buffer As IntPtr, frames As CULong) As CLong
  End Function

  <DllImport("libasound.so.2")>
  Private Shared Function snd_pcm_recover(pcm As IntPtr, err As Integer, silent As Integer) As Integer
  End Function

  <DllImport("libasound.so.2")>
  Private Shared Function snd_pcm_drop(pcm As IntPtr) As Integer
  End Function

  <DllImport("libasound.so.2")>
  Private Shared Function snd_pcm_close(pcm As IntPtr) As Integer
  End Function

  Private m_pcm As IntPtr
  Private m_channels As Integer
  Private m_closing As Boolean

  Public Function Open(sampleRate As Integer, channels As Integer, blockCount As Integer, blockSamples As Integer) As Boolean Implements Sound.IAudioOutput.Open

    If snd_pcm_open(m_pcm, "default", SND_PCM_STREAM_PLAYBACK, 0) < 0 Then
      m_pcm = IntPtr.Zero
      Return False
    End If

    m_channels = channels

    ' The latency is the whole queue: blockCount blocks of blockSamples / channels frames each
    Dim latency = CUInt(blockCount * CLng(blockSamples \ channels) * 1000000L \ sampleRate)
    If snd_pcm_set_params(m_pcm, SND_PCM_FORMAT_S16_LE, SND_PCM_ACCESS_RW_INTERLEAVED, CUInt(channels), CUInt(sampleRate), 1, latency) < 0 Then
      snd_pcm_close(m_pcm)
      m_pcm = IntPtr.Zero
      Return False
    End If

    Return True

  End Function

  Public Function Write(block As Short()) As Boolean Implements Sound.IAudioOutput.Write

    Dim frames = block.Length \ m_channels
    Dim done = 0
    Dim handle = GCHandle.Alloc(block, GCHandleType.Pinned)

    Try
      Dim start = handle.AddrOfPinnedObject()
      While done < frames
        If m_closing Then Return False

        Dim r = CInt(snd_pcm_writei(m_pcm, start + done * m_channels * 2, New CULong(CUInt(frames - done))).Value)
        If r < 0 Then
          ' An underrun or a suspended device: ALSA can usually recover, and the sound carries on
          If snd_pcm_recover(m_pcm, r, 1) < 0 Then Return False
        Else
          done += r
        End If
      End While
    Finally
      handle.Free()
    End Try

    Return True

  End Function

  Public Sub Dispose() Implements IDisposable.Dispose
    m_closing = True
    If m_pcm <> IntPtr.Zero Then
      snd_pcm_drop(m_pcm)
      snd_pcm_close(m_pcm)
      m_pcm = IntPtr.Zero
    End If
  End Sub

End Class
