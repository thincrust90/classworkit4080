using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;

public class RoomSceneManager : MonoBehaviourPunCallbacks
{
    [Header("Text")]
    [SerializeField] private TextMeshProUGUI textRoomName;
    [SerializeField] private TextMeshProUGUI textPlayerList;
    [SerializeField] private TextMeshProUGUI textStartHint;

    [Header("Buttons")]
    [SerializeField] private Button buttonStartGame;
    [SerializeField] private Button buttonReady;
    [SerializeField] private TextMeshProUGUI textReadyButton;

    [Header("Scenes")]
    [SerializeField] private string gameSceneName = "GameScene";

    private const string ReadyKey = "Ready";
    private bool isStarting;

    private void Start()
    {
        if (PhotonNetwork.CurrentRoom == null)
        {
            SceneManager.LoadScene("LobbyScene");
            return;
        }
        RefreshRoomUI();

        if (PhotonNetwork.InRoom) SetLocalReady(false);
    }

    public override void OnJoinedRoom()
    {
        SetLocalReady(false);
        RefreshRoomUI();
    }

    public override void OnPlayerEnteredRoom(Player newPlayer) => RefreshRoomUI();

    public override void OnPlayerLeftRoom(Player otherPlayer) => RefreshRoomUI();

    public override void OnMasterClientSwitched(Player newMasterClient) => RefreshRoomUI();

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        if (changedProps.ContainsKey(ReadyKey))
            RefreshRoomUI();
    }

    private void RefreshRoomUI()
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (room == null) return;
        textRoomName.text = $"Room: {room.Name}     ({room.PlayerCount}/{room.MaxPlayers})";

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Players:");
        foreach (Player player in PhotonNetwork.PlayerList)
        {
            string line = player.NickName;
            if (player.IsMasterClient) line += " (Host)";
            if (player.IsLocal)        line += " (You)";
            line += IsReady(player) ? " - Ready" :  " - Not Ready";
            sb.AppendLine(line);
        }

        textPlayerList.text = sb.ToString();

        textReadyButton.text = IsReady(PhotonNetwork.LocalPlayer) ? "Not Ready" : "Ready";

        UpdateStartButton(room);
    }

    private void UpdateStartButton(Room room)
    {
        bool isHost         = PhotonNetwork.IsMasterClient;
        bool isFull         = room.PlayerCount == room.MaxPlayers;
        bool allReady       = AllPlayersReady();

        buttonStartGame.interactable = isHost && isFull && allReady && !isStarting;

        if (!isFull)        textStartHint.text = "Waiting for opponent...";
        else if (!allReady) textStartHint.text = "Waiting for both players to ready up...";
        else if (!isHost)   textStartHint.text = "Waiting for the Host to start...";
        else                textStartHint.text = "Everyone is ready.";
    }

    public void OnClickReady()
    {
        SetLocalReady(!IsReady(PhotonNetwork.LocalPlayer));
    }

    private void SetLocalReady(bool ready)
    {
        PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { ReadyKey, ready } } );
    }

    private bool IsReady(Player player)
    {
        return player.CustomProperties.TryGetValue(ReadyKey, out object value) && (bool)value;
    }

    private bool AllPlayersReady()
    {
        foreach (Player player in PhotonNetwork.PlayerList)
            if (!IsReady(player)) return false;
        return true;
    }

    public void OnClickStartGame()
    {
        if (!PhotonNetwork.IsMasterClient || isStarting) return;
        isStarting = true;
        buttonStartGame.interactable = false;

        PhotonNetwork.CurrentRoom.IsOpen = false;
        PhotonNetwork.CurrentRoom.IsVisible = false;

        PhotonNetwork.LoadLevel(gameSceneName);
    }

    public void OnClickLeaveRoom()
    {
        PhotonNetwork.LeaveRoom(false);
    }

    public override void OnLeftRoom()
    {
        SceneManager.LoadScene("LobbyScene");
    }
}