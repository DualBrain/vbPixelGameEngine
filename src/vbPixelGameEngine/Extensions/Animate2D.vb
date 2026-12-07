' Port of olcUTIL_Animate2D v1.01: animated sprites from sequences of frames.



''' <summary>
''' Animated sprites (a port of olcUTIL_Animate2D). A <see cref="Frame"/> is a part of a picture; a <see cref="FrameSequence"/> is frames
''' played in order at a speed and in a <see cref="Style"/>; an <see cref="Animation(Of TState)"/> is a set of sequences, one for each
''' state a thing can be in (an enum of your own: Idle, Walking, Jumping...); and an <see cref="AnimationState"/> is the small token each
''' animated thing carries, saying which state it is in and how far through it is.
''' </summary>
''' <example>
''' <code>
''' Enum Pose : Idle : Walk : End Enum
'''
''' Dim sheet As New Renderable() : sheet.Load("hero.png")
''' Dim walk As New Animate2D.FrameSequence(0.1F, Animate2D.Style.Repeat)
''' walk.AddFrame(New Animate2D.Frame(sheet, New Vi2d(0, 0), New Vi2d(16, 16)))
''' walk.AddFrame(New Animate2D.Frame(sheet, New Vi2d(16, 0), New Vi2d(16, 16)))
'''
''' Dim hero As New Animate2D.Animation(Of Pose)
''' hero.AddState(Pose.Walk, walk)
'''
''' Dim state As New Animate2D.AnimationState   ' one for each animated thing
''' hero.ChangeState(state, Pose.Walk)
''' ' every frame:
''' hero.UpdateState(state, elapsedTime)
''' Dim frame = hero.GetFrame(state)
''' DrawPartialDecal(pos, frame.SourceImage.Decal(), frame.SourcePosition, frame.SourceSize)
''' </code>
''' </example>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class Animate2D

  Private Sub New()
  End Sub

  ''' <summary>How the frames of a sequence are gone through as time passes.</summary>
  Public Enum Style As Byte
    ''' <summary>Cycle through them, then start again.</summary>
    Repeat
    ''' <summary>Play once and stay on the last frame.</summary>
    OneShot
    ''' <summary>Go forward through them, then backward, and so on.</summary>
    PingPong
    ''' <summary>Cycle through them backward.</summary>
    Reverse
  End Enum

  ''' <summary>
  ''' One frame of an animation: a rectangle of a picture. Meant to be left alone once made. A frame with no picture is allowed, for an
  ''' animation that is applied to several pictures laid out alike (the program then looks the picture up itself).
  ''' </summary>
  Public NotInheritable Class Frame

    Private ReadOnly m_source As Renderable
    Private ReadOnly m_position As Vi2d
    Private ReadOnly m_size As Vi2d

    ''' <summary>A frame of the whole picture.</summary>
    Public Sub New(source As Renderable)
      Me.New(source, New Vi2d(0, 0), New Vi2d(0, 0))
    End Sub

    ''' <summary>A frame of a rectangle of the picture. A width of 0 means the whole picture.</summary>
    Public Sub New(source As Renderable, position As Vi2d, size As Vi2d)
      m_source = source
      m_position = position
      m_size = size
      If source IsNot Nothing AndAlso m_size.x = 0 Then m_size = source.Sprite().Size
    End Sub

    ''' <summary>The picture, or Nothing for a frame with none.</summary>
    Public ReadOnly Property SourceImage As Renderable
      Get
        Return m_source
      End Get
    End Property

    ''' <summary>The top left corner of the frame in the picture.</summary>
    Public ReadOnly Property SourcePosition As Vi2d
      Get
        Return m_position
      End Get
    End Property

    ''' <summary>The size of the frame.</summary>
    Public ReadOnly Property SourceSize As Vi2d
      Get
        Return m_size
      End Get
    End Property

  End Class

  ''' <summary>Frames played one after the other, each for the same time, in a <see cref="Style"/>.</summary>
  Public NotInheritable Class FrameSequence

    Private ReadOnly m_style As Style
    Private ReadOnly m_frames As New List(Of Frame)
    Private m_frameDuration As Single
    Private m_frameRate As Single

    ''' <summary>Makes a sequence whose frames each last a time, in seconds (0.1 by default), played in a style (<see cref="Style.Repeat"/> by default).</summary>
    Public Sub New(Optional frameDuration As Single = 0.1F, Optional style As Style = Style.Repeat)
      SetFrameDuration(frameDuration)
      m_style = style
    End Sub

    ''' <summary>How long each frame lasts, in seconds.</summary>
    Public Sub SetFrameDuration(Optional frameDuration As Single = 0.1F)
      m_frameDuration = frameDuration
      m_frameRate = 1.0F / frameDuration
    End Sub

    ''' <summary>The number of frames.</summary>
    Public ReadOnly Property Count As Integer
      Get
        Return m_frames.Count
      End Get
    End Property

    ''' <summary>Adds a frame to the end.</summary>
    Public Sub AddFrame(frame As Frame)
      m_frames.Add(frame)
    End Sub

    ''' <summary>The frame to show a time (in seconds) into the sequence.</summary>
    Public Function GetFrame(time As Single) As Frame
      If m_frames.Count = 0 Then Throw New InvalidOperationException("The sequence has no frames.")
      Return m_frames(ConvertTimeToFrame(time))
    End Function

    ''' <summary>True when the time is at the end of the sequence (within a hundredth of a second of all its frames having been shown).</summary>
    Public Function Complete(time As Single) As Boolean
      Return Math.Abs(time - (m_frames.Count * m_frameDuration)) < 0.01F
    End Function

    Private Function ConvertTimeToFrame(time As Single) As Integer
      Dim count = m_frames.Count
      Dim steps = CLng(Math.Max(Math.Floor(time * m_frameRate), 0.0F))

      Select Case m_style
        Case Style.Repeat
          Return CInt(steps Mod count)

        Case Style.OneShot
          Return CInt(Math.Min(steps, count - 1L))

        Case Style.PingPong
          Dim frame = steps Mod (count * 2L - 1L)
          Return CInt(If(frame >= count, count - frame Mod count - 1L, frame))

        Case Style.Reverse
          Return CInt((count - 1L) - (steps Mod count))
      End Select

      Return 0
    End Function

  End Class

  ''' <summary>
  ''' The small token that goes with each animated thing: which state it is in, how long it has been there and whether that state has
  ''' finished. It is only changed through <see cref="Animation(Of TState)"/>, so pass it on as it is (it is a structure: keep it in a variable or field).
  ''' </summary>
  Public Structure AnimationState
    Friend Index As Integer
    Friend Time As Single
    Friend IsComplete As Boolean

    ''' <summary>True when the state it is in has played through (see <see cref="FrameSequence.Complete"/>).</summary>
    Public ReadOnly Property Complete As Boolean
      Get
        Return IsComplete
      End Get
    End Property
  End Structure

  ''' <summary>A set of frame sequences, one for each state (a value of an enum of your own), that changes <see cref="AnimationState"/> tokens.</summary>
  Public NotInheritable Class Animation(Of TState)

    Private ReadOnly m_sequences As New List(Of FrameSequence)
    Private ReadOnly m_stateIndices As New Dictionary(Of TState, Integer)

    ''' <summary>Adds the sequence that plays in a state (replacing the one it had).</summary>
    Public Sub AddState(stateName As TState, sequence As FrameSequence)
      m_sequences.Add(sequence)
      m_stateIndices(stateName) = m_sequences.Count - 1
    End Sub

    ''' <summary>Puts a token into a state, from the start of it. True if that was a change; the state it is already in is left running.</summary>
    ''' <exception cref="KeyNotFoundException">There is no such state (see <see cref="AddState"/>).</exception>
    Public Function ChangeState(ByRef state As AnimationState, stateName As TState) As Boolean
      Dim index = m_stateIndices(stateName)
      If state.Index <> index Then
        state.Time = 0.0F
        state.Index = index
        state.IsComplete = False
        Return True
      End If
      Return False
    End Function

    ''' <summary>Moves a token on by the time that has passed (seconds).</summary>
    Public Sub UpdateState(ByRef state As AnimationState, elapsedTime As Single)
      state.Time += elapsedTime
      state.IsComplete = m_sequences(state.Index).Complete(state.Time)
    End Sub

    ''' <summary>The frame to show for a token.</summary>
    Public Function GetFrame(state As AnimationState) As Frame
      Return m_sequences(state.Index).GetFrame(state.Time)
    End Function

  End Class

End Class
