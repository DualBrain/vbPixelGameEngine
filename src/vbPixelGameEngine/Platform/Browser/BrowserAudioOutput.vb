Imports VbPixelGameEngine

' Sound in a web page, mixed by the program: the software mixer (SoftwareAudioEngine) with an output that streams to Web Audio.
' A page has no sound thread, so the output is "pumped": the frame loop calls Sound.Pump, which mixes blocks for as long as
' the page is short of sound. Everything the engine does works as on the desktop (music from any decoder, such as a tracker
' module, switching songs while sound effects play, the user synth and filter), and the browser decodes nothing.
' Browsers start sound only after a click or a key press: until then the blocks queue up (a third of a second or so), and
' they play from the start at the first one.
'
'   AudioBackend.Fallback = BrowserAudioOutput.Backend
Public NotInheritable Class BrowserAudioOutput
  Implements IPumpedAudioOutput

  Public Shared ReadOnly Property Backend As New AudioBackend("Browser audio (software mixer)", Function() New SoftwareAudioEngine(New BrowserAudioOutput))

  Private m_rate As Integer
  Private m_channels As Integer
  Private m_target As Double

  Public Function Open(sampleRate As Integer, channels As Integer, blockCount As Integer, blockSamples As Integer) As Boolean Implements Sound.IAudioOutput.Open
    m_rate = sampleRate
    m_channels = channels
    m_target = blockCount * (blockSamples \ channels) / CDbl(sampleRate)
    BrowserInterop.AudioOpen(sampleRate, channels)
    Return True
  End Function

  Public Function WantsBlock() As Boolean Implements IPumpedAudioOutput.WantsBlock
    Return BrowserInterop.AudioQueued() < m_target
  End Function

  Public Function Write(block As Short()) As Boolean Implements Sound.IAudioOutput.Write
    Dim bytes(block.Length * 2 - 1) As Byte
    Buffer.BlockCopy(block, 0, bytes, 0, bytes.Length)
    BrowserInterop.AudioWrite(bytes)
    Return True
  End Function

  Public Sub Dispose() Implements IDisposable.Dispose
  End Sub

End Class
