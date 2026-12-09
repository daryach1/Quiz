namespace HogwartsQuiz.Models
{
    public enum GameSessionState
    {
        None,
        CreatingRoom,
        WaitingForPlayers,
        StartingGame,
        RoundActive,
        RoundFinished,
        GameFinished
    }
}
