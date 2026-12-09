namespace SlingPuck
{
    /// <summary>
    /// Every player — local human, AI, or (later) network — implements this.
    /// Controllers never touch physics or game state directly; they only issue
    /// ShotCommands into GameManager.SubmitCommand. The core decides whether a
    /// command is legal and applies it on the fixed timestep.
    /// </summary>
    public interface IPlayerController
    {
        int PlayerIndex { get; }
        PlayerSide Side { get; }
        bool IsHuman { get; }

        /// <summary>Called once when a match starts. seed drives the AI's RNG (deterministic).</summary>
        void Initialize(GameManager gameManager, int seed);

        /// <summary>Called every frame while the match runs. Controllers decide here; they must not read Input devices directly except LocalPlayerController via SlingController.</summary>
        void Tick(float deltaTime);

        void OnRoundStarted();
        void OnRoundEnded();
    }
}
