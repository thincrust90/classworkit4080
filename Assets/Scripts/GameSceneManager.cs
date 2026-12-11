using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;

public class GameSceneManager : MonoBehaviourPunCallbacks
{
    [Header("Spawning")]
    [SerializeField] private string playerPrefabName = "Player";
    [SerializeField] private Transform[] spawnPoints;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI controlsHintText;
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("Message Feed")]
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private int maxMessages = 10;
    [SerializeField] private float messageLifetime = 8f;
    [SerializeField] private float fadeTime = 1.5f;

    [Header("Elimination Banner")]
    [SerializeField] private CanvasGroup eliminationPanel;
    [SerializeField] private TextMeshProUGUI eliminationText;
    [SerializeField] private float eliminationShowTime = 3f;

    [Header("Chat")]
    [SerializeField] private TMP_InputField chatInput;

    [Header("Player State")]
    [SerializeField] private TextMeshProUGUI aliveCountText;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private TextMeshProUGUI gameOverText;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip gameOverClip;

    [Header("Game Loop")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private string roomSceneName = "RoomScene";

    private const string WinKeyPrefix = "wins_";

    [Header("Lemons")]
    [SerializeField] private TextMeshProUGUI lemonCountText;

    public const string LemonsKey = "lemons";

    private readonly Dictionary<int, int> lemonTally = new Dictionary<int, int>();

    [Header("Round Timer")]
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI countdownText;
    [SerializeField] private float roundLength = 60f;
    [SerializeField] private float countdownLength = 3f;
    [SerializeField] private float loadBuffer = 1f;
    [SerializeField] private float roundEndDelay = 3f;
    [SerializeField] private float matchEndDelay = 5f;
    [SerializeField] private int winsNeeded = 2;
    [SerializeField] private float respawnDelay = 3f;

    private const string RoundStartKey = "rStart";
    private const string SuddenDeathKey = "sd";

    public enum RoundPhase { Waiting, Countdown, Playing, SuddenDeath, Over }
    public RoundPhase Phase { get; private set; } = RoundPhase.Waiting;

    public bool CanAct => Phase == RoundPhase.Playing || Phase == RoundPhase.SuddenDeath;

    public bool LemonsActive => Phase == RoundPhase.Playing && PhotonNetwork.InRoom;

    private bool roundEnding;
    private bool suddenDeathRequested;

    public Dictionary<Player, bool> alivePlayerMap = new Dictionary<Player, bool>();
    private bool gameOver;

    private readonly Dictionary<Player, float> awayUntil = new Dictionary<Player, float>();
    private bool reconnecting;
    private bool leavingOnPurpose;

    public static float RejoinedAt { get; private set; } = -999f;
    public static bool JustRejoined => Time.time - RejoinedAt < 3f;

    private struct FeedLine
    {
        public string text;
        public float time;
    }

    private readonly List<FeedLine> feed = new List<FeedLine>();
    private static readonly Regex ColorAlphaTag = new Regex("<color=#([0-9A-Fa-f]{6})[0-9A-Fa-f]{2}>");
    private Coroutine eliminationRoutine;
    private int submitFrame = -1;

    public bool IsTyping => chatInput != null && chatInput.isFocused;

    private void Start()
    {
        if (PhotonNetwork.CurrentRoom == null)
        {
            SceneManager.LoadScene("LobbyScene");
            return;
        }

        statusText.text = "";
        messageText.text = "";
        HideEliminationInstant();
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        if (chatInput != null)
            chatInput.onSubmit.AddListener(OnChatSubmit);

        InitAlivePlayerMap();
        UpdateScore();

        if (PhotonNetwork.IsMasterClient && !PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(RoundStartKey))
            MasterStartRound();
        UpdateLemonUI();

        SpawnLocalPlayer();
    }

    private void InitAlivePlayerMap()
    {
        alivePlayerMap.Clear();
        awayUntil.Clear();
        foreach (Player player in PhotonNetwork.PlayerList)
        {
            alivePlayerMap[player] = true;
            if (player.IsInactive) MarkAway(player);
        }
        UpdateAliveCount();
    }

    private void SpawnLocalPlayer()
    {
        int index = Array.IndexOf(PhotonNetwork.PlayerList, PhotonNetwork.LocalPlayer);
        Transform spawn = spawnPoints[Mathf.Clamp(index, 0, spawnPoints.Length - 1)];
        PhotonNetwork.Instantiate(playerPrefabName, spawn.position, spawn.rotation);
    }

    public void SetControlsHint(string text)
    {
        if (controlsHintText != null) controlsHintText.text = text;
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;

        if (chatInput != null && kb != null && !chatInput.isFocused &&
            (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) &&
            Time.frameCount != submitFrame)
        {
            chatInput.ActivateInputField();
        }

        if (kb != null && kb.f9Key.wasPressedThisFrame && PhotonNetwork.InRoom && !IsTyping)
        {
            statusText.text = "Simulating connection loss...";
            PhotonNetwork.NetworkingClient.SimulateConnectionLoss(true);
        }

        UpdateFeedFade();
        UpdateAwayCountdown();
        UpdateRoundState();
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        if (newPlayer.HasRejoined && awayUntil.ContainsKey(newPlayer))
        {
            awayUntil.Remove(newPlayer);
            SetPlayerAwayVisual(newPlayer, false);
            statusText.text = $"{newPlayer.NickName} reconnected!";
        }

        if (!alivePlayerMap.ContainsKey(newPlayer))
            alivePlayerMap[newPlayer] = true;

        UpdateAliveCount();
        UpdateLemonUI();
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        if (otherPlayer.IsInactive)
        {
            MarkAway(otherPlayer);
            UpdateAliveCount();
            return;
        }

        awayUntil.Remove(otherPlayer);
        alivePlayerMap.Remove(otherPlayer);
        statusText.text = $"{otherPlayer.NickName} left the match.";
        UpdateAliveCount();

        if (PhotonNetwork.IsMasterClient)
            CheckGameOver();
    }

    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        if (PhotonNetwork.IsMasterClient) CheckGameOver();
    }

    public bool CheckGameOver()
    {
        if (!PhotonNetwork.IsMasterClient || gameOver || roundEnding) return gameOver || roundEnding;

        Debug.Log($"CheckGameOver: {alivePlayerMap.Count} player(s) in the match");
        if (alivePlayerMap.Count >= 2) return false;

        Player lastPlayer = null;
        foreach (Player p in alivePlayerMap.Keys) lastPlayer = p;

        string winner = lastPlayer != null ? PlayerColors.ColoredName(lastPlayer) : "Nobody";
        photonView.RPC(nameof(RpcGameOver), RpcTarget.All, winner);
        StartCoroutine(MasterForfeitToRoom());
        return true;
    }

    private IEnumerator MasterForfeitToRoom()
    {
        yield return new WaitForSeconds(roundEndDelay);
        ReturnToRoom();
    }

    public void CallRpcLocalPlayerDead(int killerActor)
    {
        photonView.RPC(nameof(RpcLocalPlayerDead), RpcTarget.MasterClient, killerActor);

        StartCoroutine(RespawnAfterDelay());
    }

    [PunRPC]
    private void RpcLocalPlayerDead(int killerActor, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        if (alivePlayerMap.ContainsKey(info.Sender))
            alivePlayerMap[info.Sender] = false;
        photonView.RPC(nameof(RpcPlayerEliminated), RpcTarget.Others, info.Sender.ActorNumber);
        UpdateAliveCount();

        Player killer = killerActor != info.Sender.ActorNumber ? PhotonNetwork.CurrentRoom.GetPlayer(killerActor) : null;
        if (killer != null)
        {
            if (Phase == RoundPhase.SuddenDeath)
            {
                MasterEndRound(killer, "won sudden death");
            }
            else if (Phase == RoundPhase.Playing)
            {
                MasterAddLemons(killer, 1);
                CallRpcSendMessageToAll($"{PlayerColors.ColoredName(killer)} gets +1 lemon for the elimination");
            }
        }

        CheckGameOver();
    }

    [PunRPC]
    private void RpcPlayerEliminated(int actorNumber)
    {
        Player player = PhotonNetwork.CurrentRoom.GetPlayer(actorNumber);
        if (player != null && alivePlayerMap.ContainsKey(player))
            alivePlayerMap[player] = false;
        UpdateAliveCount();
    }

    private IEnumerator RespawnAfterDelay()
    {
        float respawnAt = Time.time + respawnDelay;
        while (Time.time < respawnAt)
        {
            statusText.text = $"Respawning in {Mathf.CeilToInt(respawnAt - Time.time)}...";
            yield return null;
        }
        statusText.text = "";

        if (Phase == RoundPhase.Over || !PhotonNetwork.InRoom) yield break;

        SpawnLocalPlayer();
        photonView.RPC(nameof(RpcPlayerRespawned), RpcTarget.All);
    }

    [PunRPC]
    private void RpcPlayerRespawned(PhotonMessageInfo info)
    {
        if (alivePlayerMap.ContainsKey(info.Sender))
            alivePlayerMap[info.Sender] = true;
        UpdateAliveCount();
    }

    private void MasterStartRound()
    {
        MasterResetLemons();
        double goLive = PhotonNetwork.Time + loadBuffer + countdownLength;
        PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { RoundStartKey, goLive }, { SuddenDeathKey, false } });
    }

    private void UpdateRoundState()
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (room == null || Phase == RoundPhase.Over) return;

        if (!room.CustomProperties.TryGetValue(RoundStartKey, out object startValue))
        {
            Phase = RoundPhase.Waiting;
            SetTimerTexts("", "Waiting...");
            return;
        }

        double goLive = (double)startValue;
        double now = PhotonNetwork.Time;
        bool suddenDeath = room.CustomProperties.TryGetValue(SuddenDeathKey, out object sdValue) && sdValue is bool sd && sd;

        if (suddenDeath)
        {
            Phase = RoundPhase.SuddenDeath;
            SetTimerTexts("SUDDEN DEATH - no lemons, first elimination wins!", "");
            return;
        }

        if (now < goLive)
        {
            Phase = RoundPhase.Countdown;
            SetTimerTexts(FormatTime(roundLength), Mathf.CeilToInt((float)(goLive - now)).ToString());
            return;
        }

        double remaining = goLive + roundLength - now;
        if (remaining > 0)
        {
            Phase = RoundPhase.Playing;
            SetTimerTexts(FormatTime((float)remaining), now - goLive < 1.0 ? "GO!" : "");
            return;
        }

        SetTimerTexts(FormatTime(0f), "");
        if (PhotonNetwork.IsMasterClient && !roundEnding && !suddenDeathRequested)
            MasterResolveTimeUp();
    }

    private void MasterResolveTimeUp()
    {
        if (PhotonNetwork.PlayerList.Length < 2) return;

        Player best = null;
        int bestCount = -1;
        bool tie = false;
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            int count = MasterLemonCount(p);
            if (count > bestCount) { best = p; bestCount = count; tie = false; }
            else if (count == bestCount) tie = true;
        }

        if (tie)
        {
            suddenDeathRequested = true;
            MasterDestroyAllLemons();
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { SuddenDeathKey, true } });
            CallRpcElimination("SUDDEN DEATH!");
        }
        else
        {
            MasterEndRound(best, $"most lemons ({bestCount})");
        }
    }

    private int MasterLemonCount(Player p)
    {
        return lemonTally.TryGetValue(p.ActorNumber, out int count) ? count : GetLemons(p);
    }

    private void SetTimerTexts(string timer, string countdown)
    {
        if (timerText != null) timerText.text = timer;
        if (countdownText != null) countdownText.text = countdown;
    }

    private static string FormatTime(float seconds)
    {
        int total = Mathf.CeilToInt(seconds);
        return $"{total / 60}:{total % 60:00}";
    }

    private void MasterEndRound(Player winner, string reason)
    {
        if (roundEnding || winner == null) return;
        roundEnding = true;

        int winsAfter = GetWins(winner) + 1;
        AddWin(winner);
        bool matchOver = winsAfter >= winsNeeded;

        photonView.RPC(nameof(RpcRoundOver), RpcTarget.All, PlayerColors.ColoredName(winner), reason, matchOver);
        StartCoroutine(MasterNextRound(matchOver));
    }

    [PunRPC]
    private void RpcRoundOver(string winnerName, string reason, bool matchOver)
    {
        Phase = RoundPhase.Over;
        SetTimerTexts("", "");

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            gameOverText.text = matchOver
                ? $"{winnerName} wins the match!"
                : $"{winnerName} wins the round!\n<size=60%>{reason}</size>";
        }

        if (audioSource != null && gameOverClip != null)
            audioSource.PlayOneShot(gameOverClip);
    }

    private IEnumerator MasterNextRound(bool matchOver)
    {
        yield return new WaitForSeconds(matchOver ? matchEndDelay : roundEndDelay);

        if (matchOver)
        {
            ReturnToRoom();
            yield break;
        }

        MasterClearRoundProps();

        PhotonNetwork.DestroyAll();

        photonView.RPC(nameof(RpcReloadGame), RpcTarget.AllViaServer);
    }

    [PunRPC]
    private void RpcReloadGame()
    {
        PhotonNetwork.LoadLevel(SceneManager.GetActiveScene().name);
    }

    private void MasterClearRoundProps()
    {
        PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { RoundStartKey, null }, { SuddenDeathKey, null } });
    }

    private void ReturnToRoom()
    {
        Room room = PhotonNetwork.CurrentRoom;

        Hashtable clearWins = new Hashtable();
        foreach (object key in room.CustomProperties.Keys)
            if (key is string k && k.StartsWith(WinKeyPrefix))
                clearWins[k] = null;
        if (clearWins.Count > 0) room.SetCustomProperties(clearWins);

        room.IsOpen = true;
        room.IsVisible = true;

        MasterClearRoundProps();

        PhotonNetwork.DestroyAll();
        PhotonNetwork.LoadLevel(roomSceneName);
    }

    private void AddWin(Player winner)
    {
        string key = WinKeyPrefix + winner.ActorNumber;
        int wins = GetWins(winner) + 1;
        PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { key, wins } });
    }

    private int GetWins(Player player)
    {
        if (PhotonNetwork.CurrentRoom == null) return 0;
        return PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(WinKeyPrefix + player.ActorNumber, out object w)
            ? (int)w : 0;
    }

    public override void OnRoomPropertiesUpdate(Hashtable changedProps)
    {
        UpdateScore();
    }

    private void UpdateScore()
    {
        if (scoreText == null || PhotonNetwork.CurrentRoom == null) return;

        List<string> parts = new List<string>();
        foreach (Player p in PhotonNetwork.PlayerList)
            parts.Add($"{PlayerColors.ColoredName(p)} {GetWins(p)}");
        scoreText.text = string.Join("   -   ", parts);
    }

    [PunRPC]
    private void RpcGameOver(string winnerName)
    {
        if (gameOver) return;
        gameOver = true;
        Phase = RoundPhase.Over;
        Debug.Log("Game Over!");

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            gameOverText.text = $"Game Over\n{winnerName} wins!";
        }

        if (audioSource != null && gameOverClip != null)
            audioSource.PlayOneShot(gameOverClip);
    }

    private void UpdateAliveCount()
    {
        if (aliveCountText == null) return;

        int alive = 0;
        foreach (bool isAlive in alivePlayerMap.Values)
            if (isAlive) alive++;

        string text = $"Players alive: {alive}/{alivePlayerMap.Count}";
        if (awayUntil.Count > 0) text += $"  ({awayUntil.Count} reconnecting)";
        aliveCountText.text = text;
    }

    private void MarkAway(Player player)
    {
        float ttlSeconds = PhotonNetwork.CurrentRoom.PlayerTtl / 1000f;
        awayUntil[player] = Time.time + ttlSeconds;
        SetPlayerAwayVisual(player, true);
    }

    private void UpdateAwayCountdown()
    {
        if (awayUntil.Count == 0) return;

        StringBuilder sb = new StringBuilder();
        foreach (KeyValuePair<Player, float> entry in awayUntil)
        {
            int secondsLeft = Mathf.Max(0, Mathf.CeilToInt(entry.Value - Time.time));
            sb.AppendLine($"{entry.Key.NickName} lost connection - {secondsLeft}s to reconnect...");
        }
        statusText.text = sb.ToString();
    }

    private void SetPlayerAwayVisual(Player player, bool away)
    {
        foreach (PlayerController pc in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            if (pc.photonView.Owner == player)
                pc.SetAwayVisual(away);
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        if (cause == DisconnectCause.DisconnectByClientLogic) return;

        PhotonNetwork.NetworkingClient.SimulateConnectionLoss(false);

        if (reconnecting) { GiveUpReconnecting(); return; }
        reconnecting = true;

        statusText.text = $"Connection lost ({cause}). Reconnecting...";
        Debug.Log("Disconnected: " + cause + " - trying ReconnectAndRejoin");

        if (!PhotonNetwork.ReconnectAndRejoin())
            GiveUpReconnecting();
    }

    public override void OnJoinedRoom()
    {
        if (!reconnecting) return;
        reconnecting = false;
        RejoinedAt = Time.time;

        InitAlivePlayerMap();
        statusText.text = "Reconnected!";
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        if (reconnecting) GiveUpReconnecting();
    }

    private void GiveUpReconnecting()
    {
        reconnecting = false;
        statusText.text = "Couldn't rejoin the match.";
        SceneManager.LoadScene("StartScene");
    }

    public void MasterAddLemons(Player player, int amount)
    {
        if (!PhotonNetwork.IsMasterClient || player == null) return;

        if (!lemonTally.ContainsKey(player.ActorNumber))
            lemonTally[player.ActorNumber] = GetLemons(player);

        lemonTally[player.ActorNumber] += amount;

        player.SetCustomProperties(new Hashtable { { LemonsKey, lemonTally[player.ActorNumber] } });
    }

    private void MasterResetLemons()
    {
        lemonTally.Clear();
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            lemonTally[p.ActorNumber] = 0;
            p.SetCustomProperties(new Hashtable { { LemonsKey, 0 } });
        }
    }

    private void MasterDestroyAllLemons()
    {
        foreach (Lemon lemon in FindObjectsByType<Lemon>(FindObjectsSortMode.None))
            PhotonNetwork.Destroy(lemon.gameObject);
    }

    public static int GetLemons(Player player)
    {
        return player != null && player.CustomProperties.TryGetValue(LemonsKey, out object v) ? (int)v : 0;
    }

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        if (changedProps.ContainsKey(LemonsKey)) UpdateLemonUI();
    }

    private void UpdateLemonUI()
    {
        if (lemonCountText == null || PhotonNetwork.CurrentRoom == null) return;

        List<string> parts = new List<string>();
        foreach (Player p in PhotonNetwork.PlayerList)
            parts.Add($"{PlayerColors.ColoredName(p)} {GetLemons(p)}");
        lemonCountText.text = "Lemons:  " + string.Join("   -   ", parts);
    }

    public void CallRpcSendMessageToAll(string message)
    {
        photonView.RPC(nameof(RpcSendMessage), RpcTarget.All, message);
    }

    [PunRPC]
    private void RpcSendMessage(string message)
    {
        AddFeedLine(message);
    }

    private void OnChatSubmit(string text)
    {
        submitFrame = Time.frameCount;
        chatInput.text = "";
        chatInput.DeactivateInputField();

        text = text.Trim();
        if (text.Length == 0) return;

        photonView.RPC(nameof(RpcChatMessage), RpcTarget.All, text);
    }

    [PunRPC]
    private void RpcChatMessage(string text, PhotonMessageInfo info)
    {
        AddFeedLine($"{PlayerColors.ColoredName(info.Sender)}: <noparse>{text}</noparse>");
    }

    public void CallRpcElimination(string message)
    {
        photonView.RPC(nameof(RpcShowElimination), RpcTarget.All, message);
    }

    [PunRPC]
    private void RpcShowElimination(string message)
    {
        if (eliminationPanel == null) return;
        eliminationText.text = message;
        if (eliminationRoutine != null) StopCoroutine(eliminationRoutine);
        eliminationRoutine = StartCoroutine(EliminationRoutine());
    }

    private IEnumerator EliminationRoutine()
    {
        eliminationPanel.alpha = 1f;
        yield return new WaitForSeconds(eliminationShowTime);

        float t = 0f;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            eliminationPanel.alpha = 1f - t / 0.5f;
            yield return null;
        }
        HideEliminationInstant();
    }

    private void HideEliminationInstant()
    {
        if (eliminationPanel == null) return;
        eliminationPanel.alpha = 0f;
        eliminationPanel.blocksRaycasts = false;
    }

    private void AddFeedLine(string text)
    {
        feed.Add(new FeedLine { text = text, time = Time.time });
        if (feed.Count > maxMessages) feed.RemoveAt(0);
        RedrawFeed();
    }

    private void UpdateFeedFade()
    {
        if (feed.Count == 0) return;
        feed.RemoveAll(line => Time.time - line.time > messageLifetime);
        RedrawFeed();
    }

    private void RedrawFeed()
    {
        StringBuilder sb = new StringBuilder();
        string baseHex = ColorUtility.ToHtmlStringRGB(messageText.color);
        foreach (FeedLine line in feed)
        {
            float age = Time.time - line.time;
            float alpha = Mathf.Clamp01((messageLifetime - age) / fadeTime);
            string a = Mathf.RoundToInt(alpha * 255f).ToString("X2");
            string faded = ColorAlphaTag.Replace(line.text, m => $"<color=#{m.Groups[1].Value}{a}>");
            sb.Append($"<color=#{baseHex}{a}>").Append(faded).AppendLine("</color>");
        }
        messageText.text = sb.ToString();
    }

    public void OnClickLeaveMatch()
    {
        leavingOnPurpose = true;

        PhotonNetwork.LeaveRoom(false);
    }

    public override void OnLeftRoom()
    {
        if (!leavingOnPurpose) return;
        SceneManager.LoadScene("LobbyScene");
    }
}