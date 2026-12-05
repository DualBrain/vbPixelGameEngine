Imports System.IO
Imports NLayer
Imports VbPixelGameEngine

' MP3 for Sound, through NLayer: a library written entirely in managed code, so it compiles into the program (native AOT
' included) and brings no extra files. The engine itself has no MP3 support; a game that wants it adds a decoder like this one.
'
'   Sound.AddDecoder(New Mp3Decoder)
'   Dim music = Sound.LoadMusic("music.mp3")
Friend NotInheritable Class Mp3Decoder
  Implements IAudioDecoder

  Public Function Open(data As Stream) As IAudioSource Implements IAudioDecoder.Open
    Try
      Return New Mp3Source(data)
    Catch ex As Exception
      ' Whatever the reason (not an MP3, damaged), it is not a file this decoder can play
      data.Dispose()
      Return Nothing
    End Try
  End Function

  Private NotInheritable Class Mp3Source
    Implements IAudioSource

    Private ReadOnly m_stream As Stream
    Private ReadOnly m_file As MpegFile

    Public Sub New(data As Stream)
      m_stream = data
      m_file = New MpegFile(data)
    End Sub

    Public ReadOnly Property SampleRate As Integer Implements IAudioSource.SampleRate
      Get
        Return m_file.SampleRate
      End Get
    End Property

    Public ReadOnly Property Channels As Integer Implements IAudioSource.Channels
      Get
        Return m_file.Channels
      End Get
    End Property

    Public Function Read(buffer As Single(), offset As Integer, count As Integer) As Integer Implements IAudioSource.Read
      Return m_file.ReadSamples(buffer, offset, count)
    End Function

    Public Function Rewind() As Boolean Implements IAudioSource.Rewind
      If Not m_file.CanSeek Then Return False
      m_file.Position = 0
      Return True
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
      m_file.Dispose()
      m_stream.Dispose()
    End Sub

  End Class

End Class
