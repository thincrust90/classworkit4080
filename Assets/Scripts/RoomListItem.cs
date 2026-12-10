using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Photon.Realtime;

public class RoomListItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI label;
    
    private string roomName;
    private Action<string> onClick;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke(roomName));
    }

    public void Setup(RoomInfo info, Action<string> onClickJoin)
    {
        roomName = info.Name;
        onClick = onClickJoin;

        bool isFull = info.PlayerCount >= info.MaxPlayers;
        label.text = isFull
            ? $"{info.Name}     {info.PlayerCount}/{info.MaxPlayers}    FULL"
            : $"{info.Name}     {info.PlayerCount}/{info.MaxPlayers}";
    
    GetComponent<Button>().interactable = !isFull;
    
    }
}
