using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// The ONE command pipeline for the game (Command pattern).
    /// Every shot — local player, AI, or (later) network — is a ShotCommand fed
    /// into GameManager.SubmitCommand. The core never knows where a command
    /// came from. This is the multiplayer seam: a NetworkPlayerController just
    /// submits ShotCommands received from the wire.
    /// </summary>
    [Serializable]
    public struct ShotCommand
    {
        public int puckId;
        public Vector3 direction; // XZ plane, normalized
        public float power;       // 0..1
        public float timestamp;   // Time.time when issued (for later net ordering)
        public int playerIndex;   // 0 = Player1, 1 = Player2

        public ShotCommand(int puckId, Vector3 direction, float power, float timestamp, int playerIndex)
        {
            this.puckId = puckId;
            this.direction = direction;
            this.power = power;
            this.timestamp = timestamp;
            this.playerIndex = playerIndex;
        }
    }

    /// <summary>
    /// Small FIFO for commands. GameManager drains it in FixedUpdate so all
    /// gameplay mutations happen on the fixed physics step (determinism).
    /// </summary>
    public class CommandQueue
    {
        readonly Queue<ShotCommand> _queue = new Queue<ShotCommand>();

        public int Count => _queue.Count;
        public void Enqueue(ShotCommand cmd) => _queue.Enqueue(cmd);
        public bool TryDequeue(out ShotCommand cmd)
        {
            if (_queue.Count == 0) { cmd = default; return false; }
            cmd = _queue.Dequeue();
            return true;
        }
        public void Clear() => _queue.Clear();
    }
}
