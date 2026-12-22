using UnityEngine;

/// <summary>Brings the main menu background to life: clouds drift by, stars twinkle and the crystal floats.</summary>
public class MenuBackdrop : MonoBehaviour
{
    [SerializeField] RectTransform[] clouds;
    [SerializeField] float cloudSpeed = 14f;
    [Tooltip("A cloud that drifts past this x position comes back on the other side.")]
    [SerializeField] float wrapX = 1200f;
    [SerializeField] CanvasGroup[] stars;
    [SerializeField] RectTransform crystal;
    [SerializeField] float bobHeight = 10f;

    Vector2 crystalStart;

    void Awake() => crystalStart = crystal.anchoredPosition;

    void Update()
    {
        for (int i = 0; i < clouds.Length; i++)
        {
            var position = clouds[i].anchoredPosition;
            position.x += cloudSpeed * (1f + i * 0.35f) * Time.deltaTime; // each cloud has its own speed
            if (position.x > wrapX) position.x = -wrapX;
            clouds[i].anchoredPosition = position;
        }

        for (int i = 0; i < stars.Length; i++)
            stars[i].alpha = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 0.9f + i * 1.7f));

        crystal.anchoredPosition = crystalStart + Vector2.up * (Mathf.Sin(Time.time * 2f) * bobHeight);
    }
}
