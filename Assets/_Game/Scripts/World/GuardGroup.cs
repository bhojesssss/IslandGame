using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Fires onAllDefeated once every enemy in the list has been killed.
/// Used to unlock a chest that is protected by guards.
/// </summary>
public class GuardGroup : MonoBehaviour
{
    [SerializeField] EnemyAI[] guards;
    [TextArea(1, 3)]
    [SerializeField] string defeatedMessage = "Para penjaga telah dikalahkan!";
    [SerializeField] UnityEvent onAllDefeated;

    public UnityEvent OnAllDefeated => onAllDefeated;

    void Start()
    {
        foreach (var guard in guards)
        {
            if (guard != null) guard.Killed += OnGuardKilled;
        }
    }

    void OnGuardKilled(EnemyAI guard)
    {
        guard.Killed -= OnGuardKilled;
        // Guards that were already dead when the game was saved are gone (null) after loading.
        foreach (var other in guards)
            if (other != null && !other.IsDead) return;

        if (!string.IsNullOrEmpty(defeatedMessage)) GameUI.Instance?.ShowToast(defeatedMessage);
        onAllDefeated.Invoke();
    }
}
