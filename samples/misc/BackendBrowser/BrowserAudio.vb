Imports VbPixelGameEngine

' Sound in a web page: an IAudioEngine that gives the browser the files and lets the browser decode (WAV, MP3, Ogg, whatever it
' knows) and play them, so none of the software mixer, and no decoder library, is needed. Short sounds are decoded to memory and
' played with Web Audio; music is streamed by an audio element. Browsers start sound only after a click or a key press, so
' music begins at the first one.
'
' A program that wants sound in a page, with no other choice made, sets it as the fallback:
'
'   AudioBackend.Fallback = BrowserAudioEngine.Backend
Friend NotInheritable Class BrowserAudioEngine
  Implements IAudioEngine

  Public Shared ReadOnly Property Backend As New AudioBackend("Browser audio", Function() New BrowserAudioEngine)

  Public Function Open(settings As AudioSettings) As Boolean Implements IAudioEngine.Open
    Return True ' the browser decides the rate and the buffering
  End Function

  Public Function LoadSample(data As Byte()) As Integer Implements IAudioEngine.LoadSample
    Return BrowserInterop.LoadSample(data)
  End Function

  Public Function LoadMusic(data As Byte()) As Integer Implements IAudioEngine.LoadMusic
    Return BrowserInterop.LoadMusic(data)
  End Function

  Public Sub Play(id As Integer, looping As Boolean, volume As Single) Implements IAudioEngine.Play
    BrowserInterop.Play(id, looping, volume)
  End Sub

  Public Sub StopPlaying(id As Integer) Implements IAudioEngine.StopPlaying
    BrowserInterop.StopSound(id)
  End Sub

  Public Sub StopAll() Implements IAudioEngine.StopAll
    BrowserInterop.StopAllSounds()
  End Sub

  Public Sub Dispose() Implements IDisposable.Dispose
    BrowserInterop.StopAllSounds()
  End Sub

End Class
