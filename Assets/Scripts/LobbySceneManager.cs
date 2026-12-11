using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Photon.Pun;
using Photon.Realtime;
using TMPro;

public class LobbySceneManager : MonoBehaviourPunCallbacks
{
    [Header("Inputs")]
    [SerializeField] private TMP_InputField inputPlayerName;
    [SerializeField] private TMP_InputField inputRoomName;
    
    [Header("Buttons")]
    [SerializeField] private Button createButton;
    [SerializeField] private Button joinButton;
    [SerializeField] private Button quickMatchButton;
    
    [Header("Room List")]
    [SerializeField] private Transform roomListContent;
    [SerializeField] private RoomListItem roomListItemPrefab;
    [SerializeField] private TextMeshProUGUI emptyListText;

    [Header("Feedback")]
    [SerializeField] private TextMeshProUGUI statusText;

    private const int MaxPlayersPerRoom = 2;
    private const string NameKey = "PlayerName";
    
    private readonly Dictionary<string, RoomInfo> cachedRooms = new Dictionary<string, RoomInfo>();
    
    
    private void Start()
    {
        if (!PhotonNetwork.IsConnected)
        {
            SceneManager.LoadScene("StartScene");
            return;
        }

        inputPlayerName.text = PlayerPrefs.GetString(NameKey, "");
        SetButtonsInteractable(false);
        SetStatus("Joining Lobby");
        RedrawRoomList();
        
        if (PhotonNetwork.NetworkClientState == ClientState.ConnectedToMasterServer) PhotonNetwork.JoinLobby();
        else if (PhotonNetwork.NetworkClientState == ClientState.JoinedLobby) OnJoinedLobby();
    }

    public override void OnConnectedToMaster()
    {
        PhotonNetwork.JoinLobby();
    }

    public override void OnJoinedLobby()
    {
        cachedRooms.Clear();
        RedrawRoomList();
        SetButtonsInteractable(true);
        SetStatus("In lobby. Create room, join one, or quick match");
    }

    public override void OnLeftLobby()
    {
        cachedRooms.Clear();
        RedrawRoomList();
    }

    public void OnClickCreateRoom()
    {
        if (!ApplyNickname()) return;
        string roomName = inputRoomName.text.Trim();
        if (string.IsNullOrEmpty(roomName))
        {
            SetStatus("Type a room name first.");
            return;
        }
        
        SetButtonsInteractable(false);
        SetStatus($"Creating room {roomName}");
        PhotonNetwork.CreateRoom(roomName, new RoomOptions { MaxPlayers = MaxPlayersPerRoom, PlayerTtl = 20000});
    }
    
    public void OnClickJoinRoom()
    {
        JoinRoomByName(inputRoomName.text.Trim());
    }
    
    public void OnClickQuickMatch()
    {
        if (!ApplyNickname()) return;
        SetButtonsInteractable(false);
        SetStatus("Looking for an opponent...");
        PhotonNetwork.JoinRandomOrCreateRoom(roomOptions: new RoomOptions { MaxPlayers = MaxPlayersPerRoom, PlayerTtl = 20000});
    }
    
    public void JoinRoomByName(string roomName)
    {
        if (!ApplyNickname()) return;
        if (string.IsNullOrEmpty(roomName)) { SetStatus("Type a room name or click a room in the list."); return; }

        SetButtonsInteractable(false);
        SetStatus($"Joining \"{roomName}\"...");
        PhotonNetwork.JoinRoom(roomName);
    }
    
    private bool ApplyNickname()
    {
        string playerName = inputPlayerName.text.Trim();
        if (string.IsNullOrEmpty(playerName))
        {
            SetStatus("Enter a player name first.");
            return false;
        }
        PhotonNetwork.LocalPlayer.NickName = playerName;
        PlayerPrefs.SetString(NameKey, playerName);
        return true;
    }
    
    public override void OnJoinedRoom()
    {
        SceneManager.LoadScene("RoomScene");
    }
    
    public override void OnCreateRoomFailed(short returnCode, string message) => ShowFailure("Couldn't create room", returnCode, message);
    public override void OnJoinRoomFailed(short returnCode, string message)   => ShowFailure("Couldn't join room", returnCode, message);
    public override void OnJoinRandomFailed(short returnCode, string message) => ShowFailure("Quick Match failed", returnCode, message);
    
    
    private void ShowFailure(string what, short code, string photonMessage)
    {
        string reason;
        switch (code)
        {
            case ErrorCode.GameIdAlreadyExists: reason = "that name is already taken."; break;
            case ErrorCode.GameFull:            reason = "the room is full (1v1 only)."; break;
            case ErrorCode.GameClosed:          reason = "that match has already started."; break;
            case ErrorCode.GameDoesNotExist:    reason = "no room with that name exists."; break;
            default:                            reason = photonMessage; break;
        }
        SetStatus($"{what}: {reason}", isError: true);
        SetButtonsInteractable(true);
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        SetStatus("Disconnected: " + cause, isError: true);
        SetButtonsInteractable(false);
    }
    
    public override void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        foreach (RoomInfo info in roomList)
        {
            if (info.RemovedFromList || !info.IsOpen || !info.IsVisible)
                cachedRooms.Remove(info.Name);
            else
                cachedRooms[info.Name] = info;
        }
        RedrawRoomList();
    }
    
    private void RedrawRoomList()
    {
        foreach (Transform child in roomListContent)
            Destroy(child.gameObject);

        foreach (RoomInfo info in cachedRooms.Values)
        {
            RoomListItem item = Instantiate(roomListItemPrefab, roomListContent);
            item.Setup(info, JoinRoomByName);
        }

        if (emptyListText != null)
            emptyListText.gameObject.SetActive(cachedRooms.Count == 0);
    }
    
    private void SetButtonsInteractable(bool on)
    {
        createButton.interactable = on;
        joinButton.interactable = on;
        quickMatchButton.interactable = on;
    }
    
    private void SetStatus(string message, bool isError = false)
    {
        statusText.text = message;
        statusText.color = isError ? new Color(1f, 0.45f, 0.4f) : Color.white;
    }
    
    
    
}
