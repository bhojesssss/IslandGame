using UnityEngine;

/// <summary>Small health bar above an enemy. Only visible for a few seconds after it gets hit.</summary>
public class WorldHealthBar : MonoBehaviour
{
    [SerializeField] Health health;
    [Tooltip("World-space canvas of the bar, disabled while the bar is hidden.")]
    [SerializeField] Canvas visual;
    [Tooltip("Full bar drawn over the empty frame (Image type Filled, horizontal).")]
    [SerializeField] UnityEngine.UI.Image fill;
    [SerializeField] float showTime = 3f;

    float hideAt;

    void Start()
    {
        health.Changed += OnChanged;
        SetVisible(false);
    }

    void OnDestroy()
    {
        if (health != null) health.Changed -= OnChanged;
    }

    void OnChanged()
    {
        hideAt = Time.time + showTime;
        fill.fillAmount = health.Normalized;
    }

    void Update() => SetVisible(Time.time < hideAt && !health.IsDead);

    void SetVisible(bool visible)
    {
        if (visual.enabled != visible) visual.enabled = visible;
    }
}
