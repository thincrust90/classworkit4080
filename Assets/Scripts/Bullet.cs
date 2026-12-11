using UnityEngine;
using Photon.Pun;

public class Bullet : MonoBehaviourPun, IPunInstantiateMagicCallback
{
    [SerializeField] private float speed = 18f;
    [SerializeField] private float lifetime = 2f;
    [SerializeField] private int damage = 10;

    public int Damage => damage;
    public bool IsMine => photonView.IsMine;
    public Vector3 Direction { get; private set; }

    private Rigidbody rb;
    private Collider col;
    private float timer;
    private bool finished;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        rb.useGravity = false;
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        object[] data = info.photonView.InstantiationData;
        Direction = (Vector3)data[0];
        int shooterViewId = (int)data[1];

        PhotonView shooter = PhotonView.Find(shooterViewId);
        if (shooter != null)
            foreach (Collider c in shooter.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(col, c);

        Renderer rend = GetComponentInChildren<Renderer>();
        if (rend != null) rend.material.color = PlayerColors.For(info.Sender);

        if (photonView.IsMine)
        {
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = Direction * speed;
        }
        else
        {
            rb.isKinematic = true;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            float lag = Mathf.Max(0f, (float)(PhotonNetwork.Time - info.SentServerTime));
            transform.position += Direction * speed * lag;
        }

        timer = lifetime;
    }

    private void FixedUpdate()
    {
        if (!photonView.IsMine && !finished)
            rb.MovePosition(rb.position + Direction * speed * Time.fixedDeltaTime);
    }

    private void Update()
    {
        if (!photonView.IsMine) return;

        timer -= Time.deltaTime;
        if (timer <= 0f) DestroyBullet();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (photonView.IsMine) DestroyBullet();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!photonView.IsMine || finished) return;

        Lemon lemon = other.GetComponentInParent<Lemon>();
        if (lemon == null) return;

        lemon.RequestCollect();
        DestroyBullet();
    }

    private void DestroyBullet()
    {
        if (finished) return;
        finished = true;
        PhotonNetwork.Destroy(gameObject);
    }

    public void ConsumeLocally()
    {
        finished = true;
        col.enabled = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    public bool HasHit => finished;
}