using UnityEngine;
using Photon.Pun;
using Photon.Realtime;

[RequireComponent(typeof(PhotonView))]
public class Lemon : MonoBehaviourPun
{
    [Header("Drop animation (local only, same on every client)")]
    [SerializeField] private Transform model;
    [SerializeField] private float dropHeight = 3.5f;
    [SerializeField] private float dropTime = 0.5f;
    [SerializeField] private float restHeight = 0.25f;
    [SerializeField] private float spinSpeed = 60f;

    [Header("Anti-cheat")]
    [Tooltip("Master rejects a claim if the collecting player is further away than this")]
    [SerializeField] private float maxCollectDistance = 30f;

    private float spawnTime;
    private bool requested;
    private bool awarded;

    private void Start()
    {
        spawnTime = Time.time;
        if (model != null) model.localPosition = Vector3.up * dropHeight;
    }

    private void Update()
    {
        if (model == null) return;

        float t = Mathf.Clamp01((Time.time - spawnTime) / dropTime);
        float eased = t * t;
        model.localPosition = Vector3.up * Mathf.Lerp(dropHeight, restHeight, eased);
        model.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
    }

    public void RequestCollect()
    {
        if (requested) return;
        requested = true;

        HideLocally();

        photonView.RPC(nameof(RpcRequestCollect), RpcTarget.MasterClient);
    }

    private void HideLocally()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
    }

    [PunRPC]
    private void RpcRequestCollect(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        if (awarded) return;

        if (!CollectorIsInRange(info.Sender)) return;

        awarded = true;

        GameSceneManager gm = FindFirstObjectByType<GameSceneManager>();
        if (gm != null) gm.MasterAddLemons(info.Sender, 1);

        PhotonNetwork.Destroy(gameObject);
    }

    private bool CollectorIsInRange(Player collector)
    {
        foreach (PlayerController pc in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            if (pc.photonView.Owner != collector) continue;
            return Vector3.Distance(pc.transform.position, transform.position) <= maxCollectDistance;
        }

        return true;
    }
}