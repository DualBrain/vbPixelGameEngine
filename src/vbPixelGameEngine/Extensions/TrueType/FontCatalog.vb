' A list of the TrueType fonts installed on the machine (family, style, file), part of the TrueType extension.
' It reads only each file's table directory and 'name' table, so scanning a few hundred fonts is quick.
' Only fonts the renderer can draw are listed: .ttf files with TrueType outlines (glyf), not .otf/CFF or .ttc collections.

Imports System.IO
Imports System.Text

Namespace Global.VbPixelGameEngine.TrueType

  ''' <summary>One face of an installed font.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public NotInheritable Class FontFace

    Public ReadOnly Property Family As String
    ''' <summary>The style as the font names it: Regular, Italic, Bold, Bold Italic, Semibold ...</summary>
    Public ReadOnly Property Style As String
    ''' <summary>The .ttf file.</summary>
    Public ReadOnly Property Path As String

    Public Sub New(family As String, style As String, path As String)
      Me.Family = family : Me.Style = style : Me.Path = path
    End Sub

    Public Overrides Function ToString() As String
      Return Family & " " & Style
    End Function

  End Class

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public NotInheritable Class FontCatalog

    Private Sub New()
    End Sub

    ''' <summary>The folders fonts live in on this system.</summary>
    Public Shared Function FontFolders() As List(Of String)
      Dim list As New List(Of String)
      If OperatingSystem.IsWindows() Then
        list.Add(Environment.GetFolderPath(Environment.SpecialFolder.Fonts))
        list.Add(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"))
      ElseIf OperatingSystem.IsMacOS() Then
        list.Add("/System/Library/Fonts")
        list.Add("/Library/Fonts")
        list.Add(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Fonts"))
      Else
        list.Add("/usr/share/fonts")
        list.Add("/usr/local/share/fonts")
        list.Add(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".fonts"))
        list.Add(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "fonts"))
      End If
      Return list.Where(Function(d) Directory.Exists(d)).ToList()
    End Function

    ''' <summary>The usable fonts installed on this system, by family and style.</summary>
    Public Shared Function Scan() As List(Of FontFace)
      Dim faces As New List(Of FontFace)
      For Each folder In FontFolders()
        Dim files As IEnumerable(Of String)
        Try
          files = Directory.EnumerateFiles(folder, "*.ttf", SearchOption.AllDirectories)
        Catch ex As IOException
          Continue For
        Catch ex As UnauthorizedAccessException
          Continue For
        End Try
        For Each f In files
          Dim face = ReadFace(f)
          If face IsNot Nothing AndAlso Not faces.Any(Function(x) String.Equals(x.Family, face.Family, StringComparison.OrdinalIgnoreCase) AndAlso
                                                                  String.Equals(x.Style, face.Style, StringComparison.OrdinalIgnoreCase)) Then faces.Add(face)
        Next
      Next
      Return faces.OrderBy(Function(x) x.Family, StringComparer.OrdinalIgnoreCase).ThenBy(Function(x) StyleRank(x.Style)).ThenBy(Function(x) x.Style).ToList()
    End Function

    ''' <summary>Regular first, then Italic, Bold, Bold Italic, as the Windows font box lists them.</summary>
    Private Shared Function StyleRank(style As String) As Integer
      Select Case style.ToLowerInvariant()
        Case "regular", "normal", "book", "roman" : Return 0
        Case "italic", "oblique" : Return 1
        Case "bold" : Return 2
        Case "bold italic", "bold oblique" : Return 3
        Case Else : Return 4
      End Select
    End Function

    Private Shared Function U16(b As Byte(), o As Integer) As Integer
      Return (CInt(b(o)) << 8) Or b(o + 1)
    End Function

    Private Shared Function U32(b As Byte(), o As Integer) As Long
      Return (CLng(b(o)) << 24) Or (CLng(b(o + 1)) << 16) Or (CLng(b(o + 2)) << 8) Or b(o + 3)
    End Function

    ''' <summary>Reads a file's names; Nothing when it is not a TrueType-outline font or cannot be read.</summary>
    Public Shared Function ReadFace(path As String) As FontFace
      Try
        Using fs As New FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
          If fs.Length < 12 Then Return Nothing
          Dim head(11) As Byte
          fs.ReadExactly(head, 0, 12)
          Dim version = U32(head, 0)
          If version <> &H10000 AndAlso version <> &H74727565 Then Return Nothing   ' 0x00010000 or 'true'; not 'OTTO' (CFF) or 'ttcf' (collection)
          Dim count = U16(head, 4)
          Dim dir(count * 16 - 1) As Byte
          fs.ReadExactly(dir, 0, dir.Length)
          Dim nameOffset = -1L, nameLength = 0L
          Dim hasGlyf = False
          Dim cmapOffset = -1L
          For i = 0 To count - 1
            Dim tag = Encoding.ASCII.GetString(dir, i * 16, 4)
            If tag = "name" Then nameOffset = U32(dir, i * 16 + 8) : nameLength = U32(dir, i * 16 + 12)
            If tag = "glyf" Then hasGlyf = True
            If tag = "cmap" Then cmapOffset = U32(dir, i * 16 + 8)
          Next
          If nameOffset < 0 OrElse Not hasGlyf OrElse nameLength < 6 OrElse nameLength > 1000000 Then Return Nothing
          If Not HasUnicodeCmap(fs, cmapOffset) Then Return Nothing        ' symbol fonts (Wingdings ...) cannot show text
          Dim names(CInt(nameLength) - 1) As Byte
          fs.Position = nameOffset
          fs.ReadExactly(names, 0, names.Length)
          Dim family = NameString(names, 16)
          If family.Length = 0 Then family = NameString(names, 1)
          Dim style = NameString(names, 17)
          If style.Length = 0 Then style = NameString(names, 2)
          If family.Length = 0 Then Return Nothing
          Return New FontFace(family, If(style.Length > 0, style, "Regular"), path)
        End Using
      Catch ex As IOException
        Return Nothing
      Catch ex As UnauthorizedAccessException
        Return Nothing
      Catch ex As ArgumentException
        Return Nothing
      End Try
    End Function

    ''' <summary>True when the font's character map has a Unicode table, which the renderer needs.</summary>
    Private Shared Function HasUnicodeCmap(fs As FileStream, offset As Long) As Boolean
      If offset < 0 OrElse offset + 4 > fs.Length Then Return False
      Dim head(3) As Byte
      fs.Position = offset
      fs.ReadExactly(head, 0, 4)
      Dim n = U16(head, 2)
      If n = 0 OrElse n > 64 OrElse offset + 4 + n * 8 > fs.Length Then Return False
      Dim recs(n * 8 - 1) As Byte
      fs.ReadExactly(recs, 0, recs.Length)
      For i = 0 To n - 1
        Dim platform = U16(recs, i * 8)
        Dim encoding = U16(recs, i * 8 + 2)
        If platform = 0 OrElse (platform = 3 AndAlso (encoding = 1 OrElse encoding = 10)) Then Return True
      Next
      Return False
    End Function

    ''' <summary>A name by its id, preferring the Windows (UTF-16) records, then Mac Roman, in the name table's bytes.</summary>
    Private Shared Function NameString(table As Byte(), id As Integer) As String
      Dim count = U16(table, 2)
      Dim stringsAt = U16(table, 4)
      Dim best As String = ""
      For i = 0 To count - 1
        Dim r = 6 + i * 12
        If r + 12 > table.Length Then Exit For
        If U16(table, r + 6) <> id Then Continue For
        Dim platform = U16(table, r)
        Dim length = U16(table, r + 8)
        Dim offset = stringsAt + U16(table, r + 10)
        If offset + length > table.Length Then Continue For
        If platform = 3 OrElse platform = 0 Then
          Return Encoding.BigEndianUnicode.GetString(table, offset, length)
        ElseIf platform = 1 AndAlso best.Length = 0 Then
          best = Encoding.Latin1.GetString(table, offset, length)
        End If
      Next
      Return best
    End Function

  End Class

End Namespace
