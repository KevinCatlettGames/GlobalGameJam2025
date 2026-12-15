using FMODUnity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LobbyManager : NetworkBehaviour
{
    #region Singleton

    public static LobbyManager instance;

    #endregion

    #region Game Mode Settings

    public PlayerInputManager playerInputManager;
    public GameObject playerInput;

    public int connectedDevices;


    [Header("Game Mode Settings")]

    [Tooltip("If enabled, maps will be selected randomly instead of loading a fixed scene.")]
    [SerializeField] private bool loadRandomLevel = true;

    [Tooltip("Scene name used when random loading is disabled.")]
    [SerializeField] private string plateLevel = "Lvl_Teller";

    [Tooltip("Scene name used when random loading is disabled.")]
    [SerializeField] private string tutorialLevel = "Lvl_Tutorial";

    [Tooltip("Reference to score tracking ScriptableObject.")]
    [SerializeField] private SO_Scores scores;

    [Tooltip("Available game modes.")]
    [SerializeField] private GameModeSO[] gameModes;

    [Tooltip("All available map configurations.")]
    [SerializeField] private MapSettingsSO[] mapSettings;

    [Tooltip("Available spells/weapons.")]
    [SerializeField] private SO_Spell[] spells;

    [SerializeField] private bool alwaysActivateTutorialOnInit = false; 
    public bool AlwaysActivateTutorialOnInit { get { return alwaysActivateTutorialOnInit; } }

    public LoadoutSelection.LoadOutType selectedLoadoutType = LoadoutSelection.LoadOutType.IndividualRandom;
    public int selectedLeftSpellIndex = 0;
    public int selectedRightSpellIndex = 0;

    [SerializeField] GameObject uiParent;
    public GameModeSO[] GameModes { get => gameModes; set => gameModes = value; }
    public MapSettingsSO[] MapSettings { get => mapSettings; set => mapSettings = value; }
    public SO_Spell[] Spells { get => spells; set => spells = value; }

    [Tooltip("Currently selected game mode.")]
    [SerializeField] private GameManager.GameModeType selectedGameMode = GameManager.GameModeType.Standard;

    public List<LobbyPlayerInput> allLobbyPlayerInputs = new List<LobbyPlayerInput>();

    public bool canAddNewDevices = true; 

    public GameManager.GameModeType SelectedGameMode
    {
        get => selectedGameMode;
        set => ChangeSelectedGameModeClientRpc(value);
    }

    public NetworkVariable<int> winsNeeded = new NetworkVariable<int>(5);
    public NetworkVariable<bool> playEndless = new NetworkVariable<bool>(false);

    [Tooltip("Number of rounds already played.")]
    public int playedRounds;

    public bool playTutorial = true; 

    [Tooltip("UI panel for match settings.")]
    [SerializeField] public GameObject matchSettingsSelection;
    public GameObject _MatchSettingsSelection { get => matchSettingsSelection; set => matchSettingsSelection = value; }

    public LobbyPlayerInput lobbyInput;

    public UnityEvent OnLeavingLobby;
    public bool isDemoLobby; 
    public bool IsDemoLobby { get {  return isDemoLobby; } }
    [SerializeField] DisableOnFullVersion[] allLobbyDisableOnFullVersions;
    [SerializeField] UninteractableOnDemo[] allUninteractableOnDemos;
    private const GameManager.GameModeType GameModeConst = GameManager.GameModeType.Standard;
    private const LoadoutSelection.LoadOutType LoadOutTypeConst = LoadoutSelection.LoadOutType.IndividualRandom;
    private const int LeftSpellIndexConst = 0;
    private const int RightSpellIndexConst = 0;
    private const int WinsNeededConst = 5;
    private const bool PlayTutorialConst = true;
    private const bool PlayEndlessConst = false;
    
    #endregion

    #region Player Settings

    [Header("Player Settings")]

    [Tooltip("Maximum number of local players allowed.")]
    [SerializeField] private int maxLocalPlayers = 4;

    [Tooltip("Minimum players required to start a match.")]
    [SerializeField] private int minPlayers = 1;

    [Tooltip("Available player skins.")]
    [SerializeField] private SkinSO[] possibleSkins;

    public SkinSO[] PossibleSkins { get => possibleSkins; set => possibleSkins = value; }

    #endregion

    #region Network Players

    [Header("Network Players")]

    public NetworkList<PlayerLobbyState> players = new();

    [Tooltip("True if all players are ready.")]
    public bool allPlayersReady;

    public UnityEvent<int, bool> OnReadyStateUpdated;
    public UnityEvent OnAllPlayersLoadedIn;

    #endregion

    #region UI Elements

    [Header("UI Elements")]

    [Tooltip("Empty player slot placeholders.")]
    public GameObject[] emptyPlayerContainers;

    [Tooltip("Active player UI containers.")]
    public GameObject[] playerContainers;

    [Tooltip("Team selection UI elements per player.")]
    public GameObject[] teamSelections;

    [Tooltip("Team indicator images.")]
    public Image[] teamIndicators;

    [Tooltip("Weapon toggle buttons.")]
    public Toggle[] weaponToggles;

    [Tooltip("Map enable/disable toggles.")]
    public Toggle[] mapUsageToggles;

    [Tooltip("Map event toggles.")]
    public Toggle[] mapEventToggles;

    [Tooltip("Round sliders for each map.")]
    public Slider[] mapRoundsSliders;

    [Tooltip("Start game button.")]
    [SerializeField] private Button startButton;
    [SerializeField] private GameObject waitingForHost;

    [Tooltip("Image component of start button.")]
    [SerializeField] private Image startButtonImage;

    [Tooltip("Texts displayed on start button.")]
    [SerializeField] private TextMeshProUGUI[] startButtonTexts;

    [Tooltip("Button color when enabled.")]
    [SerializeField] private Color startButtonColorWhenEnabled;

    [SerializeField] private Color[] teamColors;
    public Color[] TeamColors { get { return teamColors; } }

    [SerializeField] Toggle playTutorialToggle;

    #endregion

    #region Audio

    public GameObject lobbyPlayer; 

    [Header("Audio Emitters")]

    [Tooltip("Played when starting the game.")]
    [SerializeField] private StudioEventEmitter playerStartEmitter;

    [Tooltip("Played on UI button click.")]
    [SerializeField] private StudioEventEmitter buttonOnClickEmitter;

    #endregion

    private void Awake()
    {
        if (instance == null)
            instance = this;
        else
            Destroy(gameObject);

        if (selectedGameMode == GameManager.GameModeType.Tutorial)
            selectedGameMode = GameManager.GameModeType.Standard;

        if (GameObject.FindWithTag("OnlineMatchmakingUI"))
            GameObject.FindWithTag("OnlineMatchmakingUI").SetActive(false);

        if (!SteamIntegration.instance.IsFullVersion)
            isDemoLobby = true;
    }

    private void Start()
    {
        scores.ResetKills();
        scores.ResetWins();
        selectedLoadoutType = LoadoutSelection.LoadOutType.IndividualRandom;
        selectedLeftSpellIndex = 0;
        selectedRightSpellIndex = 0;

        foreach (PlayerLobbyState player in players)
            playerContainers[player.PlayerIndex].SetActive(true);

        if (IsServer && TransportSwitcher.Instance.isUsingRelay)
        {
            NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnectedCallback;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnectedCallback;
        }

        ChangeStartButtonState(false);

        if (!TransportSwitcher.Instance.isUsingRelay)
        {
            foreach (var device in InputSystem.devices)
            {
                PlayerInput playerInput = playerInputManager.JoinPlayer(playerIndex: -1, controlScheme: null, pairWithDevice: device);
            }
        }
        else if (IsServer)
        {
            GameObject player = Instantiate(lobbyPlayer);
            player.GetComponent<NetworkObject>().SpawnAsPlayerObject(0, true);
            GameLobby.instance.ChangeServerLockState(GameLobby.instance.currentServerIsPrivate, false);
        }

        //if (alwaysActivateTutorialOnInit)
        //{
        //    playTutorial = true;
        //    playTutorialToggle.isOn = true;
        //}
        //else
        //{
        //    bool playedTutorial = false;
        //    playedTutorial = PlayerPrefs.GetInt("PlayedTutorial") == 0 ? playedTutorial = false : playedTutorial = true;
        //    if (playedTutorial)
        //    {
        //        playTutorial = false;
        //        playTutorialToggle.isOn = false;
        //    }
        //    else
        //    {
        //        playTutorial = true;
        //        playTutorialToggle.isOn = true;
        //    }
        //}
    }

    private void OnEnable()
    {
        InputSystem.onDeviceChange += OnDeviceChange;

        if (TransportSwitcher.Instance.isUsingRelay)
            if (players != null)
                players.OnListChanged += OnPlayersListChanged;

        foreach (MapSettingsSO mapSetting in mapSettings)
        {
            mapSetting.PlayMap = true;
            mapSetting.PlayWithMapEvent = true;
            mapSetting.MapRounds = 3;
            mapSetting.PlayedThisLoop = false;
        }

        foreach (SO_Spell spell in spells)
            spell.CanUse = true;
    }

    void OnClientConnectedCallback(ulong clientID)
    {
        if (!IsServer) return;
        if(SteamIntegration.instance.IsFullVersion)
        {
            isDemoLobby = false;
        }

        CheckIfShouldSwitchToDemoLobbyClientRpc();
        ChangeSelectedGameModeServerRpc();
    }

    void OnClientDisconnectedCallback(ulong clientID)
    {
        //Debug.Log("Client disconnected with cliendID: " + clientID);
    }

    private void OnDisable()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;
        if (players != null)
            players.OnListChanged -= OnPlayersListChanged;

        LobbyManager.instance = null;
    }

    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (SceneManager.GetActiveScene().buildIndex != 0) return;
        if (!canAddNewDevices) return;

        switch (change)
        {
            case InputDeviceChange.Added:
                if (TryReconnectDeviceToOrphanedPlayer(device))
                {
                    return;
                }

                if (!IsDeviceAlreadyPaired(device))
                {
                    playerInputManager.JoinPlayer(playerIndex: -1, controlScheme: null, pairWithDevice: device);
                }
                break;

            case InputDeviceChange.Disconnected:
                HandleDeviceDisconnected(device);
                break;
        }
    }

    private bool TryReconnectDeviceToOrphanedPlayer(InputDevice device)
    {
        foreach (var player in PlayerInput.all)
        {
            if (player.devices.Count == 0 || IsPlayerDisconnected(player))
            {
                if (player.user.valid)
                {
                    player.user.UnpairDevices();
                }

                player.SwitchCurrentControlScheme(device);

                Debug.Log($"Reconnected device {device.name} to existing Player {player.playerIndex}");
                return true;
            }
        }
        return false;
    }

    private bool IsPlayerDisconnected(PlayerInput player)
    {
        foreach (var d in player.devices)
        {
            if (d.added) return false;
        }
        return true;
    }

    private bool IsDeviceAlreadyPaired(InputDevice device)
    {
        foreach (var player in PlayerInput.all)
        {
            foreach (var pairedDevice in player.devices)
            {
                if (pairedDevice == device) return true;
            }
        }
        return false;
    }

    private void HandleDeviceDisconnected(InputDevice device)
    {
        foreach (var player in PlayerInput.all)
        {
            if (player.devices.Contains(device))
            {
                if (player.user.valid)
                    player.user.UnpairDevices();

                Debug.Log($"Player {player.playerIndex} controller lost power/disconnected.");
                return;
            }
        }
    }

    private void OnDestroy()
    {

        OnLeavingLobby?.Invoke();

        if (TransportSwitcher.Instance.isUsingRelay)
            players.OnListChanged -= OnPlayersListChanged;

        if (IsServer && TransportSwitcher.Instance.isUsingRelay && NetworkManager.Singleton)
            NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
    }
    private void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
    {
        if (sceneName != "UI_Lobby" && sceneName != "UI_MainMenu")
            Invoke(nameof(InvokeEvent), 2f);
    }
    private void InvokeEvent()
    {
        OnAllPlayersLoadedIn?.Invoke();
    }

    private void OnPlayersListChanged(NetworkListEvent<PlayerLobbyState> changeEvent)
    {
        UpdatePlayerUI();
    }

    public struct PlayerLobbyState : INetworkSerializable, IEquatable<PlayerLobbyState>
    {
        public int PlayerIndex;
        public ulong ClientIndex;
        public bool IsReady;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref PlayerIndex);
            serializer.SerializeValue(ref ClientIndex);
            serializer.SerializeValue(ref IsReady);
        }

        public bool Equals(PlayerLobbyState other)
        {
            return PlayerIndex == other.PlayerIndex && ClientIndex == other.ClientIndex && IsReady == other.IsReady;
        }
    }

    public void SetReady(int playerIndex, bool value)
    {
        int index = -1;

        for (int i = 0; i < players.Count; i++)
        {
            if (players[i].PlayerIndex == playerIndex)
            {
                index = i;
                break;
            }
        }
        if (index == -1)
        {
            int zero = 0;
            players.Add(new PlayerLobbyState {PlayerIndex = playerIndex, ClientIndex = (ulong)zero, IsReady = false });

            CheckAllReady();
            UpdatePlayerUI();
            return;
        }

        var player = players[index];


        var skinChange = playerContainers[index].GetComponent<PlayerContainerSkinChange>();
        TeamSelection teamSelection = teamSelections[index].GetComponent<TeamSelection>();

        if(value)
        {
            player.IsReady = true;
            players[index] = player;

            OnReadyStateUpdated?.Invoke(playerIndex, true);
            CheckAllReady();
            UpdatePlayerUI();
        }
        else
        {
            player.IsReady = false;
            players[index] = player;


            OnReadyStateUpdated?.Invoke(playerIndex, false);
            CheckAllReady();
            UpdatePlayerUI();
        }
    }

    public void RemovePlayer(int playerIndex)
    {
        if (!TransportSwitcher.Instance.isUsingRelay)
        {
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].PlayerIndex == playerIndex)
                {
                    var state = players[i];
                    state.IsReady = false;
                    players[i] = state;

                    OnReadyStateUpdated?.Invoke(playerIndex, false);
                    return;
                }
            }
        }
        else
        {
            RemovePlayerServerRpc(playerIndex);
        }
    }

    [ServerRpc(RequireOwnership = false)]
    void RemovePlayerServerRpc(int playerIndex)
    {
        Debug.Log("In remove");
        PlayerLobbyState playerToRemove = new PlayerLobbyState();

        for (int i = 0; i < players.Count; i++)
        {
            if (players[i].PlayerIndex == playerIndex)
            {
                Debug.Log("Found player");
                var state = players[i];
                state.IsReady = false;
                players[i] = state;
                playerToRemove = players[i];
                OnReadyStateUpdated?.Invoke(playerIndex, false);
                break;
            }
        }

        if (playerToRemove.PlayerIndex == playerIndex)
        {
            Debug.Log("Found player to remove");
            players.Remove(playerToRemove);
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void ToggleReadyServerRpc(int playerIndex, ulong clientIndex, bool state, ulong steamID)
    {
        int index = -1;

        for (int i = 0; i < players.Count; i++)
        {
            if (players[i].PlayerIndex == playerIndex)
            {
                index = i;
                break;
            }
        }

        if (index == -1)
        {
            players.Add(new PlayerLobbyState {PlayerIndex = playerIndex, ClientIndex = clientIndex, IsReady = false });
          
            LobbyPlayerValues.Instance.AddNewPlayerValueServerRpc(playerIndex, possibleSkins[playerIndex].Index, false, steamID);           
            index = players.Count - 1;
        }
        else
        {
            var player = players[index];
            var skinChange = playerContainers[index].GetComponent<PlayerContainerSkinChange>();
            TeamSelection teamSelection = teamSelections[index].GetComponent<TeamSelection>();

            if ((!player.IsReady && !skinChange.currentlyOnLocked) || player.IsReady)
            {
                player.IsReady = state;
                players[index] = player;
                InvokeOnReadyStateUpdatedClientRpc(playerIndex, state);
            }
        }

        CheckAllReady();
    }

    [ClientRpc]
    private void InvokeOnReadyStateUpdatedClientRpc(int playerIndex, bool state)
    {
        OnReadyStateUpdated?.Invoke(playerIndex, state);
    }

    public void CheckAllReady()
    {
        if (players.Count == 0)
        {
            allPlayersReady = false;
            ChangeStartButtonState(false);
            return;
        }

        for (int i = 0; i < players.Count; i++) 
        {
            if(!players[i].IsReady && playerContainers[i].GetComponent<PlayerContainerManager>().occupied)
            {
                allPlayersReady = false;
                ChangeStartButtonState(false);
                return;
            }
        }

        int occupiedContainers = 0;
        foreach(GameObject container in playerContainers)
        {
            if(container.GetComponent<PlayerContainerManager>().occupied)
            {
                occupiedContainers++;
            }
        }
        if(occupiedContainers <= 0)
        {
            allPlayersReady = false;
            ChangeStartButtonState(false);
            return;
        }

        allPlayersReady = players.Count >= minPlayers;

        if (TransportSwitcher.Instance.isUsingRelay &&
                   NetworkManager.Singleton.ConnectedClients.Count > players.Count)
        {
            allPlayersReady = false;
        }

        ChangeStartButtonState(allPlayersReady);
    }

    public void UpdatePlayerUI()
    {
        foreach (GameObject container in playerContainers)
            container.SetActive(false);

        foreach (var player in players)
        {
            int index = (int)player.PlayerIndex;
            if (index >= 0 && index < playerContainers.Length)
            {
                if (playerContainers[index].GetComponent<PlayerContainerManager>().occupied)
                {
                    emptyPlayerContainers[index].SetActive(false);
                    playerContainers[index].SetActive(true);
                }
            }
        }
    }

    public void UpdatePlayerUIAndOccupiedState()
    {
        foreach (GameObject container in playerContainers)
            container.SetActive(false);

        foreach (var player in players)
        {
            int index = (int)player.PlayerIndex;
            if (index >= 0 && index < playerContainers.Length)
            {
                playerContainers[index].GetComponent<PlayerContainerManager>().occupied = true;
                emptyPlayerContainers[index].SetActive(false);
                playerContainers[index].SetActive(true);
            }
        }
    }

    public async Task LoadGameScene()
    {
        HandleLobbyContinueServerRpc();

        if(TransportSwitcher.Instance.isUsingRelay)
            await Task.Delay(1000);

        if(playTutorial)
        {
            if (MenuTransitionHandler.Instance && SceneManager.GetActiveScene().buildIndex == 0)
            {
                MenuTransitionHandler.Instance.OnFadeComplete += LoadTutorial;
                MenuTransitionHandler.Instance.TriggerFade();
            }
            else
            {
                LoadTutorial();
            }            
            return;
        }

        if (loadRandomLevel && SteamIntegration.instance.IsFullVersion && !isDemoLobby)
        {
#if !UNITY_SWITCH
            SteamJoinHandler.instance.ClearRichPresence();
            if (TransportSwitcher.Instance && TransportSwitcher.Instance.isUsingRelay)
            {
                if (IsServer)
                {
                    await GameLobby.instance.ChangeServerLockState(true, true);
                }
            }
#endif
            MapRotationSystem.Instance.CheckForMapSwitch(MapRotationSystem.Instance.MaxRounds);
            return;
        }
        else
        {
#if !UNITY_SWITCH
            SteamJoinHandler.instance.ClearRichPresence();
            if (TransportSwitcher.Instance && TransportSwitcher.Instance.isUsingRelay)
            {
                if (IsServer)
                {
                    await GameLobby.instance.ChangeServerLockState(true, true);
                }
            }
#endif
            LoadDemo();
        }
    }

    public void LoadDemo()
    {
        Debug.Log("In LoadDemo");
        if (MenuTransitionHandler.Instance)
        {
            MenuTransitionHandler.Instance.OnFadeComplete += LoadPlateMap;
            MenuTransitionHandler.Instance.TriggerFade();
        }
    }

    public void ShowLoadingScreenForClients()
    {
        ShowLoadingScreenForClientsClientRpc();
    }

    [ClientRpc]
    private void ShowLoadingScreenForClientsClientRpc()
    {
        if (IsServer) return; 

        if (MenuTransitionHandler.Instance)
        {
            MenuTransitionHandler.Instance.TriggerFade();
        }
    }

    public void LoadPlateMap()
    {
        if (MenuTransitionHandler.Instance)
            MenuTransitionHandler.Instance.OnFadeComplete -= LoadPlateMap;

        NetworkManager.Singleton.SceneManager.LoadScene(
                   plateLevel,
                   LoadSceneMode.Single
               );
    }

    void LoadTutorial()
    {
        if (MenuTransitionHandler.Instance)
            MenuTransitionHandler.Instance.OnFadeComplete -= LoadTutorial;
        //Debug.Log("Loading tutorial");
        PlayerPrefs.SetInt("PlayedTutorial", 1);
        SaveManager.Save();
        NetworkManager.Singleton.SceneManager.LoadScene(
                   tutorialLevel,
                   LoadSceneMode.Single
               );
    }

    [ServerRpc(RequireOwnership = false)]
    void HandleLobbyContinueServerRpc()
    {
        HandleLobbyContinueClientRpc();
    }

    [ClientRpc]
    void HandleLobbyContinueClientRpc()
    {
        PlayStartSFXClientRpc();
        uiParent.SetActive(false);
        GetComponent<PlayerInputManager>().enabled = false;

        if (!IsServer && MenuTransitionHandler.Instance)
            MenuTransitionHandler.Instance.TriggerFade();
    }

    private void ChangeStartButtonState(bool enable)
    {
        foreach (TextMeshProUGUI text in startButtonTexts)
            text.color = enable ? Color.white : Color.gray;

        startButton.gameObject.SetActive(enable);
        startButtonImage.color = enable ? startButtonColorWhenEnabled : Color.gray;
        startButton.interactable = enable;

        if(TransportSwitcher.Instance && TransportSwitcher.Instance.isUsingRelay)
        {
            ToggleWaitingForHostTextServerRpc(enable);
        }
    }

    [ServerRpc(RequireOwnership = false)]
    void ToggleWaitingForHostTextServerRpc(bool value)
    {
        ToggleWaitingForHostTextClientRpc(value);
    }

    [ClientRpc]
    void ToggleWaitingForHostTextClientRpc(bool value)
    {
        if (IsHost || IsServer) return;
        waitingForHost.SetActive(value);
    }

    [ServerRpc(RequireOwnership = false)]
    public void ChangeSelectedGameModeServerRpc()
    {
        ChangeSelectedGameModeClientRpc(selectedGameMode);
    }

    [ClientRpc]
    private void ChangeSelectedGameModeClientRpc(GameManager.GameModeType gameModeType)
    {
        GameModeSO selectedSO = gameModes[0];

        foreach (GameModeSO so in gameModes)
        {
            if (so.GameModeType == gameModeType)
            {
                selectedSO = so;
                break;
            }
        }

        selectedGameMode = gameModeType;

        foreach (GameObject teamSelection in teamSelections)
        {
            teamSelection.SetActive(
                gameModeType == GameManager.GameModeType.Team
            );
        }

        foreach (GameObject skin in LobbyManager.instance.playerContainers)
        {
            skin.GetComponent<PlayerContainerSkinChange>().UpdateBlur();
        }
    }

    [ClientRpc]
    private void PlayStartSFXClientRpc()
    {
        playerStartEmitter.Play();
    }

    public void ToggleUsageOfPlateMap(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[0].PlayMap = toggle;
        mapEventToggles[0].interactable = toggle;
        mapRoundsSliders[0].interactable = toggle;
        HandleMapUsageToggleActiveState();
    }

    public void TogglePlateMapEvent(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[0].PlayWithMapEvent = toggle;
    }

    public void SetPlateMapRounds()
    {
        buttonOnClickEmitter.Play();
        mapSettings[0].MapRounds = (int)mapRoundsSliders[0].value;
    }

    public void ToggleUsageOfPotMap(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[1].PlayMap = toggle;
        mapEventToggles[1].interactable = toggle;
        mapRoundsSliders[1].interactable = toggle;
        HandleMapUsageToggleActiveState();
    }

    public void TogglePotMapEvent(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[1].PlayWithMapEvent = toggle;
    }

    public void SetPotMapRounds()
    {
        buttonOnClickEmitter.Play();
        mapSettings[1].MapRounds = (int)mapRoundsSliders[1].value;
    }

    public void ToggleUsageOfBucketMap(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[2].PlayMap = toggle;
        mapEventToggles[2].interactable = toggle;
        mapRoundsSliders[2].interactable = toggle;
        HandleMapUsageToggleActiveState();
    }

    public void ToggleBucketMapEvent(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[2].PlayWithMapEvent = toggle;
    }

    public void SetBucketMapRounds()
    {
        buttonOnClickEmitter.Play();
        mapSettings[2].MapRounds = (int)mapRoundsSliders[2].value;
    }

    public void ToggleUsageOfTunaMap(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[3].PlayMap = toggle;
        mapEventToggles[3].interactable = toggle;
        mapRoundsSliders[3].interactable = toggle;
        HandleMapUsageToggleActiveState();
    }

    public void ToggleTunaMapEvent(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[3].PlayWithMapEvent = toggle;
    }

    public void SetTunaMapRounds()
    {
        buttonOnClickEmitter.Play();
        mapSettings[3].MapRounds = (int)mapRoundsSliders[3].value;
    }

    public void ToggleUsageOfIceBucketMap(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[4].PlayMap = toggle;
        mapEventToggles[4].interactable = toggle;
        mapRoundsSliders[4].interactable = toggle;
        HandleMapUsageToggleActiveState();
    }

    public void ToggleIceBucketMapEvent(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[4].PlayWithMapEvent = toggle;
    }

    public void SetIceBucketMapRounds()
    {
        buttonOnClickEmitter.Play();
        mapSettings[4].MapRounds = (int)mapRoundsSliders[4].value;
    }

    public void ToggleUsageOfLeafMap(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[5].PlayMap = toggle;
        mapEventToggles[5].interactable = toggle;
        mapRoundsSliders[5].interactable = toggle;
        HandleMapUsageToggleActiveState();
    }

    public void ToggleLeafMapEvent(bool toggle)
    {
        buttonOnClickEmitter.Play();
        mapSettings[5].PlayWithMapEvent = toggle;
    }

    public void SetLeafMapRounds()
    {
        buttonOnClickEmitter.Play();
        mapSettings[5].MapRounds = (int)mapRoundsSliders[5].value;
    }

    private void HandleMapUsageToggleActiveState()
    {
        if (SteamIntegration.instance && !SteamIntegration.instance.IsFullVersion || isDemoLobby) return;

        int disabledCount = 0;

        foreach (MapSettingsSO mapSetting in mapSettings)
        {
            if (!mapSetting.PlayMap)
                disabledCount++;
        }

        bool lockActive = disabledCount > 4;

        foreach (Toggle toggle in mapUsageToggles)
        {
            if (toggle.isOn)
                toggle.interactable = !lockActive;
            else
                toggle.interactable = true;
        }
    }

    public void ToggleSpellUsage(int spellID)
    {
        spells[spellID].CanUse = !spells[spellID].CanUse;

        int activeCount = 0;

        foreach (Toggle toggle in weaponToggles)
        {
            if(SteamIntegration.instance && SteamIntegration.instance.IsFullVersion && !isDemoLobby || !SteamIntegration.instance)
            {
                if (toggle.isOn)
                    activeCount++;
            }
            else if(SteamIntegration.instance && !SteamIntegration.instance.IsFullVersion || isDemoLobby)
            {
                if (toggle.isOn && !toggle.GetComponent<UninteractableOnDemo>())
                    activeCount++;
            }
        }

        bool lockActive = activeCount < 2;

        foreach (Toggle toggle in weaponToggles)
        {
            if (SteamIntegration.instance && SteamIntegration.instance.IsFullVersion && !isDemoLobby || !SteamIntegration.instance)
            {
                if (toggle.isOn)
                    toggle.interactable = !lockActive;
                else
                    toggle.interactable = true;
            }
            else if (SteamIntegration.instance && !SteamIntegration.instance.IsFullVersion || isDemoLobby)
            {
                if (toggle.isOn && !toggle.GetComponent<UninteractableOnDemo>())
                    toggle.interactable = !lockActive;
                else if(!toggle.isOn && !toggle.GetComponent<UninteractableOnDemo>())
                    toggle.interactable = true;
            }
        }
    }

    public void SetWinsNeeded(float value)
    {   
        SetWinsNeededServerRpc((int)value);
    }

    [ServerRpc(RequireOwnership = false)]
    void SetWinsNeededServerRpc(int value)
    {
        SetWinsNeededClientRpc(value);
    }

    [ClientRpc]
    void SetWinsNeededClientRpc(int value)
    {
        winsNeeded.Value = value;
        MatchSettingsSelection.Instance.ApplyLoadoutConditionalNavigation();
    }

    public void ToggleEndless(bool toggle)
    {
       ToggleEndlessServerRpc(toggle);
    }

    public void TogglePlayTutorial(bool toggle)
    {
        playTutorial = toggle;
    }

    public void SwitchPlayTutorialState()
    {
        playTutorial = !playTutorial;
        playTutorialToggle.isOn = !playTutorialToggle.isOn;
    }

    [ServerRpc(RequireOwnership = false)]
    void ToggleEndlessServerRpc(bool toggle)
    {
        ToggleEndlessClientRpc(toggle);
    }
    [ClientRpc]
    void ToggleEndlessClientRpc(bool toggle)
    {
        playEndless.Value = toggle;
    }


    [ServerRpc(RequireOwnership = false)]
    public void UpdateTeamServerRpc(int playerIndex, bool increment)
    {
        UpdateTeamClientRpc(playerIndex, increment);
    }

    [ClientRpc]
    public void UpdateTeamClientRpc(int playerIndex, bool increment)
    {
        playerContainers[playerIndex]
       .GetComponentInChildren<TeamSelection>()
       .ChangeTeam(increment);
    }

    [ClientRpc]
    private void CheckIfShouldSwitchToDemoLobbyClientRpc()
    {
        if(isDemoLobby)
        {
            SwitchToDemoLobbyServerRpc();
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void SwitchToDemoLobbyServerRpc()
    {
        if(!isDemoLobby)
        {
            isDemoLobby = true;
            ResetToDefaultSettings();
            foreach (DisableOnFullVersion donFv in allLobbyDisableOnFullVersions)
                donFv.gameObject.SetActive(true);
            foreach (UninteractableOnDemo uOD in allUninteractableOnDemos)
            {
                if(uOD.gameObject.activeSelf)
                    uOD.Evaluate();
            }
        }
    }

    public void ResetToDefaultSettings()
    {
        selectedGameMode = GameModeConst;
        selectedLoadoutType = LoadOutTypeConst;
        selectedLeftSpellIndex = LeftSpellIndexConst;
        selectedRightSpellIndex = RightSpellIndexConst;
        winsNeeded.Value = WinsNeededConst;
        playTutorial = PlayTutorialConst;
        playEndless.Value = PlayEndlessConst;
        foreach (SO_Spell spell in Spells)
            spell.CanUse = true;
        foreach(MapSettingsSO mapSettings in MapSettings)
        {
            if (SteamIntegration.instance && !SteamIntegration.instance.IsFullVersion || isDemoLobby)
            {
                if (mapSettings.MapID == 0)
                {
                    mapSettings.PlayMap = true;
                    mapSettings.PlayWithMapEvent = true;
                    mapSettings.MapRounds = 3;
                }
                else
                {
                    mapSettings.PlayMap = false;
                    mapSettings.PlayWithMapEvent = false;
                    mapSettings.MapRounds = 3;
                }
            }
            else if(SteamIntegration.instance && SteamIntegration.instance.IsFullVersion && !isDemoLobby)
            {
                mapSettings.PlayMap = true;
                mapSettings.PlayWithMapEvent = true;
                mapSettings.MapRounds = 3;
            }
        }
    }
}