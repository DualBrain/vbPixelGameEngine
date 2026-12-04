Imports System.IO
Imports System.Text

'=============================================================
' Resource Packs - Allows you to store files in one large 
' scrambled file - Thanks MaGetzUb for debugging a null char in std:stringstream bug
'
' File layout (identical to olcPixelGameEngine 1.24, little-endian):
'   Int32  index length (bytes)
'   Byte() scrambled index: Int32 file count, then per file
'          Int32 path length, path bytes, Int32 size, Int32 offset
'   Byte() the files' data, back to back
'
' Note: 1.24 writes an index length that is 4 bytes too long, which overwrites the first
' 4 bytes of the first file's data. This implementation writes the correct length, so its
' packs load in 1.24 and packs written by 1.24 load here (only the clobbered bytes differ).
Public Class ResourcePack
  Implements IDisposable

  Private Structure ResourceFile
    Public Size As Integer
    Public Offset As Integer
  End Structure

  Private m_baseFile As FileStream
  Private ReadOnly m_mapFiles As New Dictionary(Of String, ResourceFile)

  Public Sub New()
  End Sub

  Public Function AddFile(filename As String) As Boolean

    Dim file = MakePosix(filename)

    If IO.File.Exists(file) Then
      Dim fileInfo = New IO.FileInfo(file)
      If fileInfo.Length > Integer.MaxValue Then Return False
      Dim e = New ResourceFile() With {.Size = CInt(fileInfo.Length),
                                       .Offset = 0} ' Unknown at this stage
      m_mapFiles(file) = e
      Return True
    End If

    Return False

  End Function

  ''' <summary>Loads a pack, replacing any pack already loaded. Returns False if the file is missing, unreadable, or is not a valid pack for this key.</summary>
  Public Function LoadPack(filename As String, key As String) As Boolean

    Close()

    Try

      ' Open the resource file
      m_baseFile = New IO.FileStream(filename, IO.FileMode.Open, IO.FileAccess.Read, IO.FileShare.ReadWrite)
      Dim fileLength = m_baseFile.Length

      ' 1) Read Scrambled index
      Dim sizeBytes(3) As Byte
      m_baseFile.ReadExactly(sizeBytes, 0, 4)
      Dim indexSize = BitConverter.ToInt32(sizeBytes, 0)
      If indexSize < 4 OrElse indexSize > fileLength - 4 Then Return Failed()

      Dim buffer(indexSize - 1) As Byte
      m_baseFile.ReadExactly(buffer, 0, indexSize)

      Using decoded = New MemoryStream(Scramble(buffer, key))
        Using reader = New BinaryReader(decoded)

          ' 2) Read Map (every value is validated, so a wrong key or a corrupt pack fails cleanly)
          Dim mapEntries = reader.ReadInt32()
          If mapEntries < 0 OrElse mapEntries > decoded.Length \ 12 Then Return Failed()

          For i = 0 To mapEntries - 1

            Dim pathSize = reader.ReadInt32()
            If pathSize < 0 OrElse pathSize > decoded.Length - decoded.Position Then Return Failed()
            Dim useFileName = Encoding.UTF8.GetString(reader.ReadBytes(pathSize))

            Dim e = New ResourceFile() With {.Size = reader.ReadInt32(),
                                             .Offset = reader.ReadInt32()}
            If e.Size < 0 OrElse e.Offset < 0 OrElse CLng(e.Offset) + e.Size > fileLength Then Return Failed()
            m_mapFiles(useFileName) = e

          Next

        End Using
      End Using

      ' Don't close base file! we will provide a stream
      ' pointer when the file is requested
      Return True

    Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is ArgumentException
      Return Failed()
    End Try

  End Function

  ''' <summary>Writes every added file to a pack. Returns False if the pack can't be written or an added file has changed or gone missing.</summary>
  Public Function SavePack(filename As String, key As String) As Boolean

    ' Work out the layout up front: [index length][index][data...]
    Dim names = m_mapFiles.Keys.ToList()
    Dim pathBytes = names.Select(Function(n) Encoding.UTF8.GetBytes(n)).ToList()

    Dim indexLength As Long = 4
    For Each p In pathBytes
      indexLength += 4 + p.Length + 8
    Next

    Dim offset As Long = 4 + indexLength
    Dim offsets As New List(Of Integer)
    For Each n In names
      offsets.Add(CInt(Math.Min(offset, Integer.MaxValue)))
      offset += m_mapFiles(n).Size
    Next
    If offset > Integer.MaxValue Then Return False ' Offsets are 32-bit in the pack format

    ' Build and scramble the index
    Dim index As Byte()
    Using ms = New MemoryStream()
      Using writer = New BinaryWriter(ms)
        writer.Write(names.Count)
        For i = 0 To names.Count - 1
          writer.Write(pathBytes(i).Length)
          writer.Write(pathBytes(i))
          writer.Write(m_mapFiles(names(i)).Size)
          writer.Write(offsets(i))
        Next
      End Using
      index = Scramble(ms.ToArray(), key)
    End Using

    Try

      ' Create/Overwrite the resource file
      Using ofs = New FileStream(filename, FileMode.Create, FileAccess.Write)

        ofs.Write(BitConverter.GetBytes(index.Length), 0, 4)
        ofs.Write(index, 0, index.Length)

        ' Write the individual data
        For Each n In names
          Dim before = ofs.Position
          Using src = New FileStream(n, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            src.CopyTo(ofs)
          End Using
          If ofs.Position - before <> m_mapFiles(n).Size Then Throw New IOException($"'{n}' changed size since it was added.")
        Next

      End Using

    Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
      Try
        IO.File.Delete(filename) ' Don't leave a half-written pack behind
      Catch
      End Try
      Return False
    End Try

    ' The map now carries the real offsets
    For i = 0 To names.Count - 1
      Dim e = m_mapFiles(names(i))
      e.Offset = offsets(i)
      m_mapFiles(names(i)) = e
    Next

    Return True

  End Function

  Public Function GetFileBuffer(filename As String) As ResourceBuffer
    If m_baseFile Is Nothing Then Throw New InvalidOperationException("No resource pack has been loaded.")
    Dim e = m_mapFiles(MakePosix(filename))
    Return New ResourceBuffer(m_baseFile, e.Offset, e.Size)
  End Function

  Public Function Loaded() As Boolean
    Return m_baseFile IsNot Nothing
  End Function

  ''' <summary>Closes the loaded pack (if any) and forgets all files.</summary>
  Public Sub Close()
    If m_baseFile IsNot Nothing Then
      m_baseFile.Dispose()
      m_baseFile = Nothing
    End If
    m_mapFiles.Clear()
  End Sub

  Public Sub Dispose() Implements IDisposable.Dispose
    Close()
  End Sub

  Private Function Failed() As Boolean
    Close()
    Return False
  End Function

  Private Shared Function Scramble(data As Byte(), key As String) As Byte()
    If String.IsNullOrEmpty(key) Then Return data
    Dim keyBytes = Encoding.UTF8.GetBytes(key)
    Dim result(data.Length - 1) As Byte
    For i = 0 To data.Length - 1
      result(i) = data(i) Xor keyBytes(i Mod keyBytes.Length)
    Next
    Return result
  End Function

  Private Shared Function MakePosix(path As String) As String
    Return path.Replace("\"c, "/"c)
  End Function

End Class
