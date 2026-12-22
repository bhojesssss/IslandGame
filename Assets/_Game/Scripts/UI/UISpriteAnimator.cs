using UnityEngine;
using UnityEngine.UI;

/// <summary>Plays a looping sprite animation on a UI Image (the characters on the main menu).</summary>
[RequireComponent(typeof(Image))]
public class UISpriteAnimator : MonoBehaviour
{
    [SerializeField] Sprite[] frames;
    [SerializeField] float framesPerSecond = 8f;

    Image image;

    void Awake() => image = GetComponent<Image>();

    void Update()
    {
        if (frames.Length > 0)
            image.sprite = frames[(int)(Time.unscaledTime * framesPerSecond) % frames.Length];
    }
}
