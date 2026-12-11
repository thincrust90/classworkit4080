using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;

[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviourPunCallbacks
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float stopDistance = 0.15f;

    [Header("Click To Move / Aiming")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private GameObject clickMarkerPrefab;

    [Header("Combat")]
    [SerializeField] private string bulletPrefabName = "PhotonBullet";
    [SerializeField] private float fireCooldown = 0.3f;
    [SerializeField] private float bulletSpawnHeight = 1f;
    [SerializeField] private float bulletSpawnForward = 0.9f;
    [SerializeField] private float knockbackSpeed = 7f;
    [SerializeField] private float knockbackDuration = 0.15f;

    [Header("Health")]
    [SerializeField] private int maxHp = 100;
    [SerializeField] private HealthBar healthBar;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip hurtClip;

    public int hp;
    private int shownHp;

    private const string HpKey = "hp";

    private Rigidbody rb;
    private Camera cam;
    private ControlScheme scheme;
    private GameSceneManager gameManager;

    private Vector3 moveDirection;
    private Vector3? clickTarget;
    private GameObject clickMarker;

    private float nextFireTime;
    private float knockbackUntil;

    [Header("Spawn Shield")]
    [SerializeField] private float spawnShieldDuration = 2f;
    [SerializeField] private float blinkInterval = 0.12f;
    private float spawnTime;
    private bool IsShielded => Time.time < spawnTime + spawnShieldDuration;
    private bool isDead;
    private Renderer bodyRenderer;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        gameManager = FindFirstObjectByType<GameSceneManager>();

        spawnTime = Time.time;
        bodyRenderer = GetComponentInChildren<Renderer>();
        SetAwayVisual(photonView.Owner.IsInactive);

        int startHp = maxHp;
        if (GameSceneManager.JustRejoined &&
            photonView.Owner.CustomProperties.TryGetValue(HpKey, out object savedHp))
        {
            startHp = (int)savedHp;
        }
        hp = startHp;
        shownHp = startHp;
        if (healthBar != null) healthBar.SetHealth(hp, maxHp);

        if (!photonView.IsMine)
        {
            rb.isKinematic = true;
            return;
        }

        if (!GameSceneManager.JustRejoined)
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { HpKey, maxHp } });

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        cam = Camera.main;
        scheme = ControlSettings.Load();

        MobaCamera mobaCam = cam != null ? cam.GetComponent<MobaCamera>() : null;
        if (mobaCam != null) mobaCam.SetTarget(transform);

        if (clickMarkerPrefab != null)
        {
            clickMarker = Instantiate(clickMarkerPrefab);
            clickMarker.SetActive(false);
        }

        UpdateControlsHint();
    }

    private void Update()
    {
        UpdateShieldBlink();

        if (!photonView.IsMine || isDead) return;

        if (gameManager != null && (gameManager.IsTyping || !gameManager.CanAct))
        {
            moveDirection = Vector3.zero;
            clickTarget = null;
            HideMarker();
            return;
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.tabKey.wasPressedThisFrame)
            ToggleScheme();

        if (scheme == ControlScheme.WASD) ReadWASD(kb);
        else                              ReadClickToMove();

        ReadFire();
    }

    private void ReadWASD(Keyboard kb)
    {
        Vector3 input = Vector3.zero;
        if (kb != null)
        {
            if (kb.wKey.isPressed) input.z += 1f;
            if (kb.sKey.isPressed) input.z -= 1f;
            if (kb.dKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed) input.x -= 1f;
        }
        moveDirection = input.normalized;
    }

    private void ReadClickToMove()
    {
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.wasPressedThisFrame && TryGetMouseGroundPoint(out Vector3 point))
        {
            clickTarget = point;
            ShowMarker(point);
        }

        if (clickTarget.HasValue)
        {
            Vector3 toTarget = clickTarget.Value - transform.position;
            toTarget.y = 0f;

            if (toTarget.magnitude <= stopDistance)
            {
                clickTarget = null;
                HideMarker();
                moveDirection = Vector3.zero;
            }
            else moveDirection = toTarget.normalized;
        }
        else moveDirection = Vector3.zero;
    }

    private bool TryGetMouseGroundPoint(out Vector3 point)
    {
        point = Vector3.zero;
        Mouse mouse = Mouse.current;
        if (mouse == null || cam == null) return false;

        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 200f, groundMask))
        {
            point = hit.point;
            return true;
        }
        return false;
    }

    private void ReadFire()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        if (Time.time < nextFireTime) return;
        nextFireTime = Time.time + fireCooldown;

        Vector3 aim = transform.forward;
        if (TryGetMouseGroundPoint(out Vector3 target))
        {
            Vector3 toMouse = target - transform.position;
            toMouse.y = 0f;
            if (toMouse.sqrMagnitude > 0.01f) aim = toMouse.normalized;
        }

        Vector3 spawnPos = transform.position + Vector3.up * bulletSpawnHeight + aim * bulletSpawnForward;
        object[] data = { aim, photonView.ViewID };
        PhotonNetwork.Instantiate(bulletPrefabName, spawnPos, Quaternion.LookRotation(aim), 0, data);
    }

    private void FixedUpdate()
    {
        if (!photonView.IsMine || isDead) return;
        if (Time.time < knockbackUntil) return;

        Vector3 velocity = moveDirection * moveSpeed;
        velocity.y = rb.linearVelocity.y;
        rb.linearVelocity = velocity;

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            Quaternion facing = Quaternion.LookRotation(moveDirection, Vector3.up);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, facing, turnSpeed * Time.fixedDeltaTime));
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!photonView.IsMine || isDead) return;

        Bullet bullet = collision.collider.GetComponentInParent<Bullet>();
        if (bullet == null || bullet.IsMine || bullet.HasHit) return;

        bullet.ConsumeLocally();

        if (IsShielded) return;

        hp = Mathf.Max(0, hp - bullet.Damage);

        PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { HpKey, hp } });

        if (audioSource != null && hurtClip != null)
            audioSource.PlayOneShot(hurtClip);

        rb.linearVelocity = new Vector3(bullet.Direction.x, 0f, bullet.Direction.z) * knockbackSpeed;
        knockbackUntil = Time.time + knockbackDuration;

        if (gameManager != null)
        {
            string attacker = PlayerColors.ColoredName(bullet.photonView.Owner);
            string victim   = PlayerColors.ColoredName(photonView.Owner);
            gameManager.CallRpcSendMessageToAll($"{attacker} hit {victim}  (-{bullet.Damage})");

            if (hp <= 0)
                gameManager.CallRpcElimination($"{attacker} eliminated {victim}!");
        }

        if (hp <= 0) Die(bullet.photonView.Owner.ActorNumber);
    }

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        if (targetPlayer != photonView.Owner) return;
        if (!changedProps.ContainsKey(HpKey)) return;

        int newHp = (int)changedProps[HpKey];

        bool tookDamage = newHp < shownHp;
        shownHp = newHp;
        hp = newHp;

        if (healthBar != null)
        {
            healthBar.SetHealth(hp, maxHp);
            if (tookDamage) healthBar.Flash();
        }
    }

    public void SetAwayVisual(bool away)
    {
        if (bodyRenderer == null) return;
        bodyRenderer.material.color = away ? new Color(0.45f, 0.45f, 0.45f) : PlayerColors.For(photonView.Owner);
    }

    private void UpdateShieldBlink()
    {
        if (bodyRenderer == null) return;
        bodyRenderer.enabled = !IsShielded || Mathf.FloorToInt((Time.time - spawnTime) / blinkInterval) % 2 == 0;
    }

    private void Die(int killerActor)
    {
        if (isDead) return;
        isDead = true;
        HideMarker();

        if (gameManager != null) gameManager.CallRpcLocalPlayerDead(killerActor);

        PhotonNetwork.Destroy(gameObject);
    }

    private void ToggleScheme()
    {
        scheme = scheme == ControlScheme.WASD ? ControlScheme.ClickToMove : ControlScheme.WASD;
        ControlSettings.Save(scheme);

        clickTarget = null;
        HideMarker();
        moveDirection = Vector3.zero;

        UpdateControlsHint();
    }

    private void UpdateControlsHint()
    {
        if (gameManager != null)
            gameManager.SetControlsHint($"Controls: {ControlSettings.Describe(scheme)}   (Tab to switch)   |   Left-click: shoot");
    }

    private void ShowMarker(Vector3 point)
    {
        if (clickMarker == null) return;
        clickMarker.transform.position = point + Vector3.up * 0.02f;
        clickMarker.SetActive(true);
    }

    private void HideMarker()
    {
        if (clickMarker != null) clickMarker.SetActive(false);
    }

    private void OnDestroy()
    {
        if (clickMarker != null) Destroy(clickMarker);
    }
}