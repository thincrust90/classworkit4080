using UnityEngine;
using Photon.Pun;

public class LemonSpawner : MonoBehaviour
{
    [SerializeField] private string lemonPrefabName = "Lemon";
    [SerializeField] private Transform[] trees;
    [SerializeField] private float spawnInterval = 2f;
    [SerializeField] private int maxLemons = 6;
    [SerializeField] private float dropRadius = 1.8f;

    private float nextSpawnTime;
    private GameSceneManager gameManager;

    private void Start()
    {
        gameManager = FindFirstObjectByType<GameSceneManager>();
        nextSpawnTime = Time.time + 1f;
    }

    private void Update()
    {
        if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.InRoom) return;
        if (gameManager != null && !gameManager.LemonsActive) return;
        if (trees == null || trees.Length == 0) return;
        if (Time.time < nextSpawnTime) return;

        nextSpawnTime = Time.time + spawnInterval;

        if (FindObjectsByType<Lemon>(FindObjectsSortMode.None).Length >= maxLemons) return;

        Transform tree = trees[Random.Range(0, trees.Length)];
        Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(0.8f, dropRadius);
        Vector3 pos = new Vector3(tree.position.x + offset.x, tree.position.y, tree.position.z + offset.y);

        PhotonNetwork.InstantiateRoomObject(lemonPrefabName, pos, Quaternion.identity);
    }
}