using System;
using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// Game phases — the GameManager finite state machine (see ARCHITECTURE.md).
    /// Paused remembers the previous phase so resume returns to it.
    /// </summary>
    public enum GamePhase
    {
        Menu,
        Countdown,
        Playing,
        RoundEnd,
        MatchEnd,
        Paused
    }

    /// <summary>Which end of the board a player owns. Player1 = -X end, Player2 = +X end.</summary>
    public enum PlayerSide
    {
        Player1 = 0,
        Player2 = 1
    }

    /// <summary>
    /// One puck's state, snapshot-friendly (plain data, no MonoBehaviour refs).
    /// This is what a future network layer would replicate.
    /// </summary>
    [Serializable]
    public struct PuckSnapshot
    {
        public int id;
        public Vector3 position;
        public Vector3 velocity;
        public int homeSide;   // 0 = Player1, 1 = Player2 (initial colour/side)
        public int lastShotBy; // player index of the last shot, -1 = none
    }

    /// <summary>
    /// Single source of truth for the whole match, held by GameManager.
    /// Serializable / snapshot-friendly so a future network transport can sync it
    /// (server-authoritative: state snapshots + ShotCommands, see ARCHITECTURE.md).
    /// </summary>
    [Serializable]
    public class GameStateSnapshot
    {
        public GamePhase phase;
        public int roundNumber;
        public int[] roundWins = new int[2];
        public int[] pucksOnHalf = new int[2];
        public float roundTimeLeft;
        public bool overtime;
        public bool suddenDeath;
        public PuckSnapshot[] pucks = new PuckSnapshot[0];
    }

    /// <summary>
    /// Central event bus (C# events). The core publishes state changes; UI, audio
    /// and effects only listen — they never drive the game. A future network layer
    /// subscribes to these same events to replicate state.
    /// Call GameEvents.Clear() when a match/scene is torn down so stale
    /// subscriptions from a previous run cannot fire.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<GamePhase> PhaseChanged;
        public static event Action<int, int, int> ScoreChanged; // side, roundsWon, pucksLeft
        public static event Action<float> TimerChanged;         // seconds left (whole seconds only)
        public static event Action<int> CountdownChanged;       // 3, 2, 1, 0 = GO
        public static event Action<ShotCommand> ShotFired;
        public static event Action<Vector3, PlayerSide> GateCrossed; // gate pos, side entered
        public static event Action<Vector3, float> PuckImpacted;     // pos, impact strength 0..1
        public static event Action<PlayerSide> RoundWon;
        public static event Action<PlayerSide> MatchWon;
        public static event Action<PlayerSide> PuckRespawned;
        public static event Action<bool> OvertimeChanged;       // true = overtime started

        public static void RaisePhaseChanged(GamePhase p) => PhaseChanged?.Invoke(p);
        public static void RaiseScoreChanged(int side, int roundsWon, int pucksLeft) => ScoreChanged?.Invoke(side, roundsWon, pucksLeft);
        public static void RaiseTimerChanged(float t) => TimerChanged?.Invoke(t);
        public static void RaiseCountdownChanged(int v) => CountdownChanged?.Invoke(v);
        public static void RaiseShotFired(ShotCommand c) => ShotFired?.Invoke(c);
        public static void RaiseGateCrossed(Vector3 pos, PlayerSide entered) => GateCrossed?.Invoke(pos, entered);
        public static void RaisePuckImpacted(Vector3 pos, float strength) => PuckImpacted?.Invoke(pos, strength);
        public static void RaiseRoundWon(PlayerSide s) => RoundWon?.Invoke(s);
        public static void RaiseMatchWon(PlayerSide s) => MatchWon?.Invoke(s);
        public static void RaisePuckRespawned(PlayerSide s) => PuckRespawned?.Invoke(s);
        public static void RaiseOvertimeChanged(bool on) => OvertimeChanged?.Invoke(on);

        public static void Clear()
        {
            PhaseChanged = null;
            ScoreChanged = null;
            TimerChanged = null;
            CountdownChanged = null;
            ShotFired = null;
            GateCrossed = null;
            PuckImpacted = null;
            RoundWon = null;
            MatchWon = null;
            PuckRespawned = null;
            OvertimeChanged = null;
        }
    }
}
