' A small base class for the parts of a game (a title screen, the game itself, a pause menu, game over...), after the one in olcPixelGameEngine 3.
' There is no manager: the program keeps its modes (a Dictionary of them by state does well), asks the current one to update
' and switches when it names another state. See docs/Extensions.md.

''' <summary>
''' One part of a game. Each mode knows the data all the modes share (<typeparamref name="TData"/>, usually a class holding the engine and
''' whatever else the parts pass between them) and the state it is (<typeparamref name="TState"/>, usually an enum). Each frame
''' <see cref="OnUpdate"/> does the mode's work and returns the state the game should be in next: its own to stay, another to switch.
''' </summary>
''' <example>
''' <code>
''' Enum Screen
'''   Title
'''   Play
''' End Enum
'''
''' Class TitleMode
'''   Inherits GameMode(Of GameData, Screen)
'''   Public Sub New(data As GameData)
'''     MyBase.New(data, Screen.Title)
'''   End Sub
'''   Public Overrides Function OnUpdate(elapsedTime As Single) As Screen
'''     Return If(Data.Engine.GetKey(PixelGameEngine.Key.ENTER).Pressed, Screen.Play, Stay())
'''   End Function
''' End Class
'''
''' ' in the program: keep the modes, switch when one asks to
''' Dim modes As New Dictionary(Of Screen, GameMode(Of GameData, Screen)) From {{Screen.Title, New TitleMode(data)}, {Screen.Play, New PlayMode(data)}}
''' For Each m In modes.Values : m.OnCreate() : Next
''' Dim current = Screen.Title
''' modes(current).OnEnterMode(current)
''' ' every frame:
''' Dim [next] = modes(current).OnUpdate(elapsedTime)
''' If Not [next].Equals(current) Then
'''   modes(current).OnExitMode([next])
'''   modes([next]).OnEnterMode(current)
'''   current = [next]
''' End If
''' </code>
''' </example>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public MustInherit Class GameMode(Of TData, TState)

  Private ReadOnly m_data As TData
  Private ReadOnly m_state As TState

  ''' <param name="data">What every mode of the game shares.</param>
  ''' <param name="state">The state this mode is: what <see cref="OnUpdate"/> returns to stay in it.</param>
  Protected Sub New(data As TData, state As TState)
    m_data = data
    m_state = state
  End Sub

  ''' <summary>What every mode of the game shares.</summary>
  Public ReadOnly Property Data As TData
    Get
      Return m_data
    End Get
  End Property

  ''' <summary>The state this mode is.</summary>
  Public ReadOnly Property State As TState
    Get
      Return m_state
    End Get
  End Property

  ''' <summary>This mode's own state, for <see cref="OnUpdate"/> to return when it has nothing to switch to.</summary>
  Protected Function Stay() As TState
    Return m_state
  End Function

  ''' <summary>Called once, by the program, when every mode has been made (for loading what the mode needs).</summary>
  Public Overridable Sub OnCreate()
  End Sub

  ''' <summary>Called when the game switches into this mode, with the state it came from (this mode's own state for the first one).</summary>
  Public Overridable Sub OnEnterMode(previous As TState)
  End Sub

  ''' <summary>Called when the game switches out of this mode, with the state it goes to.</summary>
  Public Overridable Sub OnExitMode(nextState As TState)
  End Sub

  ''' <summary>Does a frame of this mode's work (updating and drawing). Returns the state the game should be in from the next frame on.</summary>
  Public MustOverride Function OnUpdate(elapsedTime As Single) As TState

End Class
