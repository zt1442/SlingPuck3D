using UnityEngine;
using UnityEngine.UI;

namespace SlingPuck
{
    /// <summary>
    /// All UI. Event-driven: every label updates from a GameEvents subscription
    /// — there is NO Update() polling here. Buttons call GameManager methods.
    /// Panel visibility follows GamePhase.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Panels (wired by SceneBuilder)")]
        public GameObject menuPanel;
        public GameObject hudPanel;
        public GameObject pausePanel;
        public GameObject roundEndPanel;
        public GameObject matchEndPanel;
        public GameObject howToPanel;
        public GameObject overtimeBanner;

        [Header("Menu")]
        public Button vsAiButton;
        public Button twoPlayerButton;
        public Button easyButton;
        public Button normalButton;
        public Button hardButton;
        public Button startButton;
        public Button howToButton;
        public Button howToCloseButton;

        [Header("HUD")]
        public Text p1PucksText;
        public Text p2PucksText;
        public Text scoreText;
        public Text timerText;
        public Text roundText;
        public Text countdownText;
        public Image powerFill;
        public Button pauseButton;

        [Header("End screens")]
        public Text roundEndText;
        public Text matchEndText;
        public Button playAgainButton;
        public Button menuButton;
        public Button resumeButton;
        public Button restartButton;
        public Button quitButton;

        [Header("Pause")]
        public Button muteButton;
        public Text muteButtonText;

        public GameMode SelectedMode { get; private set; } = GameMode.VsAI;
        public int SelectedDifficulty { get; private set; } = 1;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("UIManager: duplicate instance on " + name + " — disabling. Exactly one UIManager must be placed in the scene.");
                enabled = false;
                return;
            }
            Instance = this;
        }

        void Start()
        {
            vsAiButton.onClick.AddListener(() => { SelectMode(GameMode.VsAI); AudioManager.Instance?.PlayClick(); });
            twoPlayerButton.onClick.AddListener(() => { SelectMode(GameMode.Local2P); AudioManager.Instance?.PlayClick(); });
            easyButton.onClick.AddListener(() => { SelectDifficulty(0); AudioManager.Instance?.PlayClick(); });
            normalButton.onClick.AddListener(() => { SelectDifficulty(1); AudioManager.Instance?.PlayClick(); });
            hardButton.onClick.AddListener(() => { SelectDifficulty(2); AudioManager.Instance?.PlayClick(); });
            startButton.onClick.AddListener(() => { AudioManager.Instance?.PlayClick(); GameManager.Instance.StartMatch(SelectedMode, SelectedDifficulty); });
            howToButton.onClick.AddListener(() => { howToPanel.SetActive(true); AudioManager.Instance?.PlayClick(); });
            howToCloseButton.onClick.AddListener(() => { howToPanel.SetActive(false); AudioManager.Instance?.PlayClick(); });
            pauseButton.onClick.AddListener(() => { AudioManager.Instance?.PlayClick(); GameManager.Instance.TogglePause(); });
            resumeButton.onClick.AddListener(() => { AudioManager.Instance?.PlayClick(); GameManager.Instance.TogglePause(); });
            restartButton.onClick.AddListener(() => { AudioManager.Instance?.PlayClick(); GameManager.Instance.StartMatch(SelectedMode, SelectedDifficulty); });
            quitButton.onClick.AddListener(() => { AudioManager.Instance?.PlayClick(); GameManager.Instance.QuitToMenu(); });
            playAgainButton.onClick.AddListener(() => { AudioManager.Instance?.PlayClick(); GameManager.Instance.StartMatch(SelectedMode, SelectedDifficulty); });
            menuButton.onClick.AddListener(() => { AudioManager.Instance?.PlayClick(); GameManager.Instance.QuitToMenu(); });
            if (muteButton != null)
                muteButton.onClick.AddListener(() =>
                {
                    var am = AudioManager.Instance;
                    if (am == null) return;
                    am.SetMuted(!am.IsMuted);
                    am.PlayClick();
                    RefreshMuteLabel();
                });
            RefreshMuteLabel();

            SelectMode(GameMode.VsAI);
            SelectDifficulty(1);
            ShowPanel(GamePhase.Menu);
        }

        void OnEnable()
        {
            GameEvents.PhaseChanged += OnPhaseChanged;
            GameEvents.ScoreChanged += OnScoreChanged;
            GameEvents.TimerChanged += OnTimerChanged;
            GameEvents.CountdownChanged += OnCountdownChanged;
            GameEvents.RoundWon += OnRoundWon;
            GameEvents.MatchWon += OnMatchWon;
            GameEvents.OvertimeChanged += OnOvertimeChanged;
        }

        void OnDisable()
        {
            GameEvents.PhaseChanged -= OnPhaseChanged;
            GameEvents.ScoreChanged -= OnScoreChanged;
            GameEvents.TimerChanged -= OnTimerChanged;
            GameEvents.CountdownChanged -= OnCountdownChanged;
            GameEvents.RoundWon -= OnRoundWon;
            GameEvents.MatchWon -= OnMatchWon;
            GameEvents.OvertimeChanged -= OnOvertimeChanged;
        }

        // ------------------------------------------------------------------
        // Event handlers
        // ------------------------------------------------------------------

        void OnPhaseChanged(GamePhase phase) => ShowPanel(phase);

        void OnScoreChanged(int side, int roundsWon, int pucksLeft)
        {
            if (side == 0) p1PucksText.text = "Pucks: " + pucksLeft;
            else p2PucksText.text = "Pucks: " + pucksLeft;
            var gm = GameManager.Instance;
            if (gm != null)
            {
                scoreText.text = gm.RoundWins[0] + "  -  " + gm.RoundWins[1];
                roundText.text = "Round " + gm.RoundNumber;
            }
        }

        void OnTimerChanged(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            timerText.text = string.Format("{0}:{1:00}", s / 60, s % 60);
        }

        void OnCountdownChanged(int value)
        {
            if (countdownText == null) return;
            if (value > 0) { countdownText.text = value.ToString(); countdownText.gameObject.SetActive(true); }
            else if (value == 0) { countdownText.text = "GO!"; countdownText.gameObject.SetActive(true); }
            else countdownText.gameObject.SetActive(false);
        }

        void OnRoundWon(PlayerSide winner)
        {
            roundEndText.text = (winner == PlayerSide.Player1 ? "Player 1" : "Player 2") + " wins Round " + GameManager.Instance.RoundNumber + "!";
        }

        void OnMatchWon(PlayerSide winner)
        {
            matchEndText.text = (winner == PlayerSide.Player1 ? "Player 1" : "Player 2") + " wins the match!";
        }

        void OnOvertimeChanged(bool on)
        {
            if (overtimeBanner != null) overtimeBanner.SetActive(on);
            if (on) timerText.color = new Color(0.85f, 0.15f, 0.1f);
            else timerText.color = Color.white;
        }

        // ------------------------------------------------------------------
        // Presentation API (called by input, not by gameplay logic)
        // ------------------------------------------------------------------

        /// <summary>Sync the pause menu's mute label with the persisted mute state.</summary>
        public void RefreshMuteLabel()
        {
            if (muteButtonText == null) return;
            var am = AudioManager.Instance;
            muteButtonText.text = am != null && am.IsMuted ? "SOUND: OFF" : "SOUND: ON";
        }

        public void SetPower(float power)
        {
            if (powerFill != null) powerFill.fillAmount = Mathf.Clamp01(power);
        }

        void ShowPanel(GamePhase phase)
        {
            if (menuPanel == null) return; // not wired yet (editor staging)
            menuPanel.SetActive(phase == GamePhase.Menu);
            hudPanel.SetActive(phase != GamePhase.Menu);
            pausePanel.SetActive(phase == GamePhase.Paused);
            roundEndPanel.SetActive(phase == GamePhase.RoundEnd);
            matchEndPanel.SetActive(phase == GamePhase.MatchEnd);
            if (phase == GamePhase.Playing) countdownText.gameObject.SetActive(false);
            if (phase == GamePhase.Menu) { overtimeBanner.SetActive(false); SetPower(0f); }
        }

        void SelectMode(GameMode mode)
        {
            SelectedMode = mode;
            SetButtonSelected(vsAiButton, mode == GameMode.VsAI);
            SetButtonSelected(twoPlayerButton, mode == GameMode.Local2P);
            bool showDiff = mode == GameMode.VsAI;
            easyButton.gameObject.SetActive(showDiff);
            normalButton.gameObject.SetActive(showDiff);
            hardButton.gameObject.SetActive(showDiff);
        }

        void SelectDifficulty(int index)
        {
            SelectedDifficulty = index;
            SetButtonSelected(easyButton, index == 0);
            SetButtonSelected(normalButton, index == 1);
            SetButtonSelected(hardButton, index == 2);
        }

        /// <summary>Selected mode / difficulty state (production polish):
        /// the Button Image colour IS the state — gold background + black
        /// label when selected, dark background + white label when not.
        /// The old version only tinted ColorBlock.normalColor, which
        /// multiplies the Image colour: ButtonDark * gold is a dark brown
        /// ~indistinguishable from ButtonDark * white, so the selection was
        /// invisible in every menu screenshot.</summary>
        static void SetButtonSelected(Button button, bool selected)
        {
            if (button == null) return;
            var img = button.GetComponent<Image>();
            if (img != null)
                img.color = selected ? new Color(0.95f, 0.75f, 0.25f) : new Color(0.20f, 0.22f, 0.30f);
            var label = button.GetComponentInChildren<Text>();
            if (label != null) label.color = selected ? Color.black : Color.white;
            // Neutral tint from here on — the Image colour carries the
            // state, so the ColorBlock must not multiply it further.
            var colors = button.colors;
            colors.normalColor = Color.white;
            button.colors = colors;
        }
    }
}
