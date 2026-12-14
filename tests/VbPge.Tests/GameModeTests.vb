Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' GameMode: a mode with shared data, a state, and the enter, exit and update calls a program makes around switching.
Friend Module GameModeTests

  Private Enum Screen
    Title
    Play
    Over
  End Enum

  Private NotInheritable Class Shared1
    Public ReadOnly Log As New List(Of String)
    Public Score As Integer
  End Class

  Private NotInheritable Class TitleMode
    Inherits GameMode(Of Shared1, Screen)
    Public Sub New(data As Shared1)
      MyBase.New(data, Screen.Title)
    End Sub
    Public Overrides Sub OnCreate()
      Data.Log.Add("create title")
    End Sub
    Public Overrides Sub OnEnterMode(previous As Screen)
      Data.Log.Add("enter title from " & previous.ToString())
    End Sub
    Public Overrides Sub OnExitMode(nextState As Screen)
      Data.Log.Add("exit title to " & nextState.ToString())
    End Sub
    Public Overrides Function OnUpdate(elapsedTime As Single) As Screen
      Data.Score += 1
      Return If(Data.Score >= 3, Screen.Play, Stay())
    End Function
  End Class

  Private NotInheritable Class PlayMode
    Inherits GameMode(Of Shared1, Screen)
    Public Sub New(data As Shared1)
      MyBase.New(data, Screen.Play)
    End Sub
    Public Overrides Sub OnEnterMode(previous As Screen)
      Data.Log.Add("enter play from " & previous.ToString())
    End Sub
    Public Overrides Function OnUpdate(elapsedTime As Single) As Screen
      Return Screen.Over
    End Function
  End Class

  Private NotInheritable Class OverMode
    Inherits GameMode(Of Shared1, Screen)
    Public Sub New(data As Shared1)
      MyBase.New(data, Screen.Over)
    End Sub
    Public Overrides Function OnUpdate(elapsedTime As Single) As Screen
      Return Stay()
    End Function
  End Class

  Friend Sub Run()
    Dim data As New Shared1
    Dim modes As New Dictionary(Of Screen, GameMode(Of Shared1, Screen)) From {
      {Screen.Title, New TitleMode(data)}, {Screen.Play, New PlayMode(data)}, {Screen.Over, New OverMode(data)}}
    For Each m In modes.Values
      m.OnCreate()
    Next

    Check("game mode: a mode knows its state and shares the data", modes(Screen.Play).State = Screen.Play AndAlso ReferenceEquals(modes(Screen.Play).Data, data))

    ' The program's own few lines: enter, update, switch when asked
    Dim current = Screen.Title
    modes(current).OnEnterMode(current)
    Dim visited As New List(Of Screen) From {current}
    For frame = 1 To 6
      Dim [next] = modes(current).OnUpdate(0.016F)
      If [next] <> current Then
        modes(current).OnExitMode([next])
        modes([next]).OnEnterMode(current)
        current = [next]
        visited.Add(current)
      End If
    Next

    Check("game mode: a mode stays until it names another state", String.Join(",", visited) = "Title,Play,Over" AndAlso data.Score = 3)
    Check("game mode: create, enter and exit are called in order", String.Join("|", data.Log) = "create title|enter title from Title|exit title to Play|enter play from Title")
    Check("game mode: a mode that stays keeps returning its own state", modes(Screen.Over).OnUpdate(0.016F) = Screen.Over)
  End Sub

End Module
