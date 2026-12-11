using UnityEngine;
using Photon.Pun;
using TMPro;

public class ConnectionInfoUI : MonoBehaviour
{
    [SerializeField]
    private TextMeshProUGUI infoText;

    [SerializeField]
    private float refreshEvery = 0.5f;

    private float timer;

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = refreshEvery;
        
        if (!PhotonNetwork.IsConnected)
        {
            infoText.text = "Status: Offline";
            return;
        }
        
        infoText.text = $"Status: {PhotonNetwork.NetworkClientState}\n" +
                        $"Region: {PhotonNetwork.CloudRegion}\n" +
                        $"Ping: {PhotonNetwork.GetPing()}ms";
    }
}
