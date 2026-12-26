using UnityEngine;

/// <summary>
/// Red potion: heals right away when the player is hurt. At full health it goes into the bag, to be drunk later with key 1.
/// </summary>
public class HealthPotion : Potion
{
    public override PotionType Type => PotionType.Health;
    protected override string Label => "Potion Darah";
    protected override Color TextColor => FloatingText.HealColor;

    static bool IsHurt(PlayerController player) => !player.Inventory.IsFull(PotionType.Health);

    protected override bool CanCollect(PlayerController player) => IsHurt(player) || base.CanCollect(player);

    protected override void OnCollected(PlayerController player)
    {
        if (IsHurt(player)) player.Inventory.Drink(Type);
        else base.OnCollected(player);
    }
}
