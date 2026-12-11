using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    [SerializeField] private Image fillImage;
    [SerializeField] private Image flashImage;
    [SerializeField] private float flashDuration = 0.25f;

    [Header("Colors")]
    [SerializeField] private Color fullColor = new Color(0.30f, 0.85f, 0.30f);
    [SerializeField] private Color midColor  = new Color(1.00f, 0.85f, 0.20f);
    [SerializeField] private Color lowColor  = new Color(0.90f, 0.20f, 0.20f);

    private Camera cam;
    private Coroutine flashRoutine;

    private void Start()
    {
        cam = Camera.main;
        SetFlashAlpha(0f);
    }

    private void LateUpdate()
    {
        if (cam != null) transform.rotation = cam.transform.rotation;
    }

    public void SetHealth(int current, int max)
    {
        float percent = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        fillImage.fillAmount = percent;

        fillImage.color = percent > 0.5f
            ? Color.Lerp(midColor, fullColor, (percent - 0.5f) * 2f)
            : Color.Lerp(lowColor, midColor, percent * 2f);
    }

    public void Flash()
    {
        if (flashImage == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        float t = 0f;
        while (t < flashDuration)
        {
            t += Time.deltaTime;
            SetFlashAlpha(Mathf.Lerp(0.8f, 0f, t / flashDuration));
            yield return null;
        }
        SetFlashAlpha(0f);
    }

    private void SetFlashAlpha(float a)
    {
        if (flashImage == null) return;
        Color c = flashImage.color;
        c.a = a;
        flashImage.color = c;
    }
}