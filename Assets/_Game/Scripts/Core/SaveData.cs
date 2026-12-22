using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything written to the save file. World objects are identified by their type and starting position,
/// see WorldSaver.
/// </summary>
[Serializable]
public class SaveData
{
    public float playTime;
    public int enemiesDefeated;

    public PlayerState player = new();

    /// <summary>Killed enemies, broken props and collected items that were placed on the map.</summary>
    public List<string> removed = new();
    public List<EnemyState> enemies = new();
    public List<LootState> loot = new();
    public List<ChestState> chests = new();
    public List<string> solvedPuzzles = new();
    public List<string> openGates = new();
    /// <summary>In the order they were read, so the journal keeps its order.</summary>
    public List<string> readClues = new();
    /// <summary>Opacity of every minimap fog pixel, as base64.</summary>
    public string mapFog;

    [Serializable]
    public class PlayerState
    {
        public Vector2 position;
        public float health, mana;
        public int[] upgradeLevels;
        public int gold, totalGold, crystals, healthPotions, manaPotions;
    }

    [Serializable]
    public class EnemyState
    {
        public string id;
        public Vector2 position;
        public float health;
    }

    /// <summary>An item dropped by an enemy or prop that hasn't been picked up yet.</summary>
    [Serializable]
    public class LootState
    {
        public enum Kind { Gold, HealthPotion, ManaPotion }
        public Kind kind;
        public int amount;
        public Vector2 position;
    }

    [Serializable]
    public class ChestState
    {
        public string id;
        public bool opened, locked, revealed, dug;
    }
}
