using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;

public class StartSceneManager : MonoBehaviourPunCallbacks
{
    public void OnClickStart()
    {
        PhotonNetwork.AutomaticallySyncScene = true;
        PhotonNetwork.ConnectUsingSettings();
        print("Start Clicked");
    }

    public override void OnConnectedToMaster()
    {
        print("Connected To Master");
        SceneManager.LoadScene("LobbyScene");
    }

    public void Awake()
    {
        Screen.SetResolution(960,540, FullScreenMode.Windowed);
    }
}
