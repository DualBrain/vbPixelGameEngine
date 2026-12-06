Imports System.IO

' The pieces that make up sound playback, in the same spirit as IPlatform and IRenderer for the picture: Sound (the
' extension, with the olcPGEX_Sound names) talks to an IAudioEngine, which plays it. The built-in engine is a software
' mixer (SoftwareAudioEngine) with two plug-in points of its own, IAudioOutput (the sound card) and IAudioDecoder (a file
' format). A program that wants sound played some other way (OpenAL, SDL, a web browser's own audio, a game console)
' makes its own IAudioEngine and wraps it in an AudioBackend.

''' <summary>How the audio engine should be opened. An engine may treat these as hints.</summary>
Public NotInheritable Class AudioSettings

  ''' <summary>Samples per second of the mixed sound.</summary>
  Public Property SampleRate As Integer = 44100

  ''' <summary>1 for mono, 2 for stereo.</summary>
  Public Property Channels As Integer = 1

  ''' <summary>How many blocks of mixed sound may be queued at the sound card (a software mixer's latency).</summary>
  Public Property Blocks As Integer = 8

  ''' <summary>How many values (all channels together) a block holds.</summary>
  Public Property BlockSamples As Integer = 512

End Class

''' <summary>
''' Plays sound for <see cref="Sound"/>. Implement it to replace how sound is made: the built-in
''' <see cref="SoftwareAudioEngine"/> mixes in software; another engine might hand everything to a library or to the
''' platform, which then does its own decoding and mixing. Sounds are identified by the ids the engine hands out (1 or more).
''' </summary>
Public Interface IAudioEngine
  Inherits IDisposable

  ''' <summary>Opens the engine. Returns False if sound cannot be played here.</summary>
  Function Open(settings As AudioSettings) As Boolean

  ''' <summary>Loads a short sound held in memory, kept ready to play at once. Returns its id, or -1 if it cannot be used.</summary>
  Function LoadSample(data As Byte()) As Integer

  ''' <summary>Loads a long sound such as music, which the engine may stream instead of decoding all of it. Returns its id, or -1 if it cannot be used.</summary>
  Function LoadMusic(data As Byte()) As Integer

  ''' <summary>Starts playing a loaded sound; the same one can play several times at once. Volume is 0 to 1 (more amplifies).</summary>
  Sub Play(id As Integer, looping As Boolean, volume As Single)

  ''' <summary>Stops the first playing instance of a sound.</summary>
  Sub StopPlaying(id As Integer)

  ''' <summary>Stops everything.</summary>
  Sub StopAll()

End Interface

''' <summary>
''' An optional extra for engines that mix in software: the olcPGEX_Sound hooks for sound of your own. Sound uses it when the
''' engine implements it.
''' </summary>
Public Interface IUserSound

  ''' <summary>A function asked for each sample of your own sound: (channel, time in seconds, time per sample). It runs on the audio thread and is added to what is playing.</summary>
  Sub SetUserSynthFunction(func As Func(Of Integer, Single, Single, Single))

  ''' <summary>A function that may change each mixed sample: (channel, time in seconds, the mixed sample). It returns the sample to play.</summary>
  Sub SetUserFilterFunction(func As Func(Of Integer, Single, Single, Single))

  ''' <summary>Mixes one sample for one channel; the original's public mixer call.</summary>
  Function GetMixerOutput(channel As Integer, globalTime As Single, timeStep As Single) As Single

End Interface

''' <summary>
''' Optional: an engine that can hold everything it is playing where it is and carry on from there. <see cref="Sound.Paused"/>
''' uses it when the engine implements it.
''' </summary>
Public Interface IPausableAudioEngine
  Inherits IAudioEngine

  ''' <summary>True while playing is on hold: nothing moves forward and nothing is heard (sound already queued to the device plays out first, a fraction of a second).</summary>
  Property Paused As Boolean

End Interface

''' <summary>
''' Optional: an engine that applies an overall volume to everything it mixes, and keeps loud mixes from clipping harshly.
''' <see cref="Sound.MasterVolume"/> and <see cref="Sound.SoftLimit"/> use it when the engine implements it.
''' </summary>
Public Interface IMasterMixer
  Inherits IAudioEngine

  ''' <summary>The overall volume: 0 is silence, 1 (the default) leaves the mix as it is, more amplifies.</summary>
  Property MasterVolume As Single

  ''' <summary>True (the default): peaks above about 0.8 are bent smoothly toward the limit instead of being cut off. False: the mix is cut off at the limit.</summary>
  Property SoftLimit As Boolean

End Interface

''' <summary>
''' An <see cref="Sound.IAudioOutput"/> for a system where a program has no thread of its own to feed the sound with (a web page
''' is one): <see cref="SoftwareAudioEngine"/> then makes no thread and mixes when the program calls <see cref="Sound.Pump"/>,
''' as often as it can (once per frame), for as long as the output wants more. <c>Write</c> must not wait.
''' </summary>
Public Interface IPumpedAudioOutput
  Inherits Sound.IAudioOutput

  '''<summary>True while the output has room for another block.</summary>
  Function WantsBlock() As Boolean

End Interface

''' <summary>An <see cref="IAudioEngine"/> that mixes only when it is asked to, with <see cref="Sound.Pump"/>.</summary>
Public Interface IPumpedAudioEngine
  Inherits IAudioEngine

  Sub Pump()

End Interface

''' <summary>Decoded sound that is read a piece at a time, so that long sounds need no memory for the whole.</summary>
Public Interface IAudioSource
  Inherits IDisposable

  ReadOnly Property SampleRate As Integer

  ReadOnly Property Channels As Integer

  ''' <summary>Reads up to <paramref name="count"/> values (one per channel for each frame, between -1 and 1; go a little over and they are clipped) into the buffer. Returns how many, or 0 at the end.</summary>
  Function Read(buffer As Single(), offset As Integer, count As Integer) As Integer

  ''' <summary>Goes back to the start so that the sound can loop. Returns False if that is not possible.</summary>
  Function Rewind() As Boolean

End Interface

''' <summary>
''' Turns a file format into sound. Add one with <see cref="Sound.AddDecoder"/> and <see cref="SoftwareAudioEngine"/> can then
''' play that format; WAV is built in. A decoder that needs a library belongs in the game's own project, not here.
''' </summary>
Public Interface IAudioDecoder

  ''' <summary>Opens a file the decoder understands; returns Nothing if it is not that format. The stream is at its start. The source owns the stream from here and disposes it with itself.</summary>
  Function Open(data As Stream) As IAudioSource

End Interface

''' <summary>
''' A named way of making an <see cref="IAudioEngine"/>, like <see cref="Backend"/> for the picture. Choose one with
''' <c>Sound.InitialiseAudio(backend)</c>; with none chosen, <see cref="[Default]"/> is used. To plug in another engine make your
''' own: <c>New AudioBackend(name, Function() New MyEngine)</c>.
''' </summary>
Public NotInheritable Class AudioBackend

  Private ReadOnly m_factory As Func(Of IAudioEngine)

  Public Sub New(name As String, factory As Func(Of IAudioEngine))
    ArgumentNullException.ThrowIfNull(name)
    ArgumentNullException.ThrowIfNull(factory)
    Me.Name = name
    m_factory = factory
  End Sub

  Public ReadOnly Property Name As String

  Public Function CreateEngine() As IAudioEngine
    Return m_factory()
  End Function

  Public Overrides Function ToString() As String
    Return Name
  End Function

  ''' <summary>The software mixer, playing through the sound card of this system: waveOut on Windows, ALSA on Linux.</summary>
  Public Shared ReadOnly Property Software As New AudioBackend("Software mixer", Function() New SoftwareAudioEngine)

  ''' <summary>The built-in engines that can run on this operating system, best first.</summary>
  Public Shared ReadOnly Property Available As IReadOnlyList(Of AudioBackend)
    Get
      If OperatingSystem.IsWindows() OrElse OperatingSystem.IsLinux() Then Return {Software}
      If OperatingSystem.IsBrowser() Then Return {BrowserAudioOutput.Backend}
      Return Array.Empty(Of AudioBackend)()
    End Get
  End Property

  ''' <summary>The engine a program gets on a system with no built-in one (a web browser, for one) when it chose none. Nothing by default.</summary>
  Public Shared Property Fallback As AudioBackend

  ''' <summary>The engine used when none is chosen: the first of <see cref="Available"/>, otherwise <see cref="Fallback"/> (Nothing unless set).</summary>
  Public Shared ReadOnly Property [Default] As AudioBackend
    Get
      Dim list = Available
      Return If(list.Count > 0, list(0), Fallback)
    End Get
  End Property

End Class
