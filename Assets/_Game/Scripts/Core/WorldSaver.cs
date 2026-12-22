using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// <summary>
/// Collects the state of the player and the island into a SaveData, and puts it back after the scene has loaded.
/// Every object placed on the map gets an id made of its type and starting position, e.g. "EnemyAI@31.50,20.00".
/// Runs after all other scripts, so their Start() can't overwrite the loaded state.
/// </summary>
[DefaultExecutionOrder(1000)]
public class WorldSaver : MonoBehaviour
{
    [Header("Used to put dropped loot back on the ground")]
    [SerializeField] Consumable goldPrefab;
    [SerializeField] Consumable healthPotionPrefab;
    [SerializeField] Consumable manaPotionPrefab;

    // Objects that disappear during play. Their entry stays here, so a destroyed one is recognised as removed.
    readonly Dictionary<string, MonoBehaviour> removable = new();
    readonly Dictionary<string, TreasureChest> chests = new();
    readonly Dictionary<string, RunePuzzle> puzzles = new();
    readonly Dictionary<string, Gate> gates = new();
    readonly Dictionary<string, ClueNote> clues = new();

    void Awake()
    {
        Register<EnemyAI, MonoBehaviour>(removable);
        Register<Breakable, MonoBehaviour>(removable);
        Register<Consumable, MonoBehaviour>(removable);
        Register<TreasureChest, TreasureChest>(chests);
        Register<RunePuzzle, RunePuzzle>(puzzles);
        Register<Gate, Gate>(gates);
        Register<ClueNote, ClueNote>(clues);
    }

    void Start()
    {
        if (!SaveSystem.LoadRequested) return;
        SaveSystem.LoadRequested = false;

        var data = SaveSystem.Read();
        if (data != null) Restore(data);
        GameUI.Instance?.ShowToast(data != null ? "Game dimuat. Selamat melanjutkan petualangan!" : "Save tidak bisa dibaca. Memulai game baru.");
    }

    static void Register<T, TValue>(Dictionary<string, TValue> objects) where T : TValue where TValue : MonoBehaviour
    {
        foreach (var item in FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            Vector2 p = item.transform.position;
            string id = string.Format(CultureInfo.InvariantCulture, "{0}@{1:0.00},{2:0.00}", item.GetType().Name, p.x, p.y);
            if (!objects.TryAdd(id, item)) Debug.LogWarning($"Two objects share the save id {id}; only one will be saved.", item);
        }
    }

    // ---------- Save ----------

    public SaveData Capture()
    {
        var player = PlayerController.Instance;
        var game = GameManager.Instance;
        var data = new SaveData
        {
            playTime = game.PlayTime,
            enemiesDefeated = game.EnemiesDefeated,
            player = new SaveData.PlayerState
            {
                position = player.transform.position,
                health = player.Health.Current,
                mana = player.Mana.Current,
                upgradeLevels = player.Stats.CaptureLevels()
            },
            solvedPuzzles = puzzles.Where(p => p.Value.IsSolved).Select(p => p.Key).ToList(),
            openGates = gates.Where(g => g.Value.IsOpen).Select(g => g.Key).ToList(),
            readClues = ClueNote.Journal.Select(note => clues.First(c => c.Value == note).Key).ToList(),
            mapFog = FindFirstObjectByType<Minimap>().CaptureFog()
        };
        player.Inventory.Capture(data.player);

        foreach (var (id, item) in removable)
        {
            if (item == null || item is EnemyAI { IsDead: true }) data.removed.Add(id);
            else if (item is EnemyAI enemy)
                data.enemies.Add(new SaveData.EnemyState { id = id, position = enemy.transform.position, health = enemy.HealthLeft });
        }

        foreach (var (id, chest) in chests)
        {
            var state = chest.Capture();
            state.id = id;
            data.chests.Add(state);
        }

        // Items that weren't on the map at the start were dropped by enemies or props.
        foreach (var item in FindObjectsByType<Consumable>(FindObjectsSortMode.None))
            if (!removable.ContainsValue(item))
                data.loot.Add(new SaveData.LootState { kind = KindOf(item), amount = item.Amount, position = item.transform.position });
        return data;
    }

    static SaveData.LootState.Kind KindOf(Consumable item) => item switch
    {
        HealthPotion => SaveData.LootState.Kind.HealthPotion,
        ManaPotion => SaveData.LootState.Kind.ManaPotion,
        _ => SaveData.LootState.Kind.Gold
    };

    // ---------- Load ----------

    // Ids that no longer exist (the map was changed after saving) are skipped.
    void Restore(SaveData data)
    {
        foreach (string id in data.removed)
        {
            if (!removable.TryGetValue(id, out var item)) continue;
            item.gameObject.SetActive(false); // Destroy only happens at the end of the frame
            Destroy(item.gameObject);
        }
        foreach (var state in data.enemies)
            if (removable.TryGetValue(state.id, out var item) && item is EnemyAI enemy) enemy.Restore(state.position, state.health);
        foreach (var state in data.chests)
            if (chests.TryGetValue(state.id, out var chest)) chest.Restore(state);
        foreach (string id in data.solvedPuzzles)
            if (puzzles.TryGetValue(id, out var puzzle)) puzzle.RestoreSolved();
        foreach (string id in data.openGates)
            if (gates.TryGetValue(id, out var gate)) gate.RestoreOpen();
        foreach (string id in data.readClues)
            if (clues.TryGetValue(id, out var clue)) clue.RestoreRead();

        foreach (var loot in data.loot)
        {
            var prefab = loot.kind switch
            {
                SaveData.LootState.Kind.HealthPotion => healthPotionPrefab,
                SaveData.LootState.Kind.ManaPotion => manaPotionPrefab,
                _ => goldPrefab
            };
            Instantiate(prefab, loot.position, Quaternion.identity).SetAmount(loot.amount);
        }

        // The portal goes first: otherwise it would light up with its sound and message when the crystals come back.
        if (data.player.crystals >= GameManager.Instance.RequiredCrystals)
            foreach (var portal in FindObjectsByType<Portal>(FindObjectsSortMode.None)) portal.RestoreActive();

        var player = PlayerController.Instance;
        player.Teleport(data.player.position);
        player.Stats.RestoreLevels(data.player.upgradeLevels); // raises max HP and mana, so before the current values
        player.Health.SetCurrent(data.player.health);
        player.Mana.SetCurrent(data.player.mana);
        player.Inventory.Restore(data.player);

        GameManager.Instance.RestoreProgress(data.playTime, data.enemiesDefeated);
        FindFirstObjectByType<Minimap>().RestoreFog(data.mapFog);
        CameraFollow.SnapToTarget();
    }
}
