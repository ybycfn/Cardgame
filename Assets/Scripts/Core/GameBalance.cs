using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CardGame.Core
{
    [Serializable]
    public sealed class PlayerConfig
    {
        public int heroMaxHp, campHeal, deckMax, upgradeAtk, upgradeHp, unlockTotal;
        public string[] startingDeck;
    }

    [Serializable]
    public sealed class BattleConfig
    {
        public int handMax, openingDraw, drawPerTurn, energyBase, energyMax;
        public int battleFuseCost, fuseKwLimit, terrainRounds, suddenDeathRound, catalystBonus;
        public int lavaDamage, thornsDamage, holyHeal, rebornHp, battlecryDamage, deathrattleDraw;
        public bool battleFuseNeedsCatalyst, battleFuseInheritsKws;
    }

    [Serializable]
    public sealed class CardConfig
    {
        public CardDef[] entries;
        public int[] rewardWeights, eliteRewardWeights, chestRewardWeights;
        public int rewardChoices;
    }

    [Serializable]
    public sealed class EnemyConfig
    {
        public CardDef[] units;
        public EncounterDef[] encounters;
    }

    [Serializable]
    public sealed class EventConfig
    {
        public EventDef[] entries;
    }

    public sealed class GameBalance
    {
        public const string ResourceFolder = "Balance";
        public const string AssetFolder = "Assets/Resources/" + ResourceFolder;
        public const string PlayerFile = "Player", BattleFile = "Battle", CardsFile = "Cards";
        public const string EnemiesFile = "Enemies", EventsFile = "Events";

        private static GameBalance _current;
        public static GameBalance Current => _current ?? (_current = Load());

        public PlayerConfig Player { get; }
        public BattleConfig Battle { get; }
        public CardConfig Cards { get; }
        public EnemyConfig Enemies { get; }
        public EventConfig Events { get; }
        public IReadOnlyDictionary<string, CardDef> CardsById { get; }
        public IReadOnlyDictionary<string, CardDef> EnemiesById { get; }
        public IReadOnlyDictionary<string, EncounterDef> EncountersById { get; }
        public IReadOnlyList<string> CardOrder { get; }

        public GameBalance(PlayerConfig player, BattleConfig battle, CardConfig cards, EnemyConfig enemies, EventConfig events)
        {
            Player = player;
            Battle = battle;
            Cards = cards;
            Enemies = enemies;
            Events = events;
            CardsById = cards.entries.ToDictionary(card => card.id, StringComparer.Ordinal);
            EnemiesById = enemies.units.ToDictionary(unit => unit.id, StringComparer.Ordinal);
            EncountersById = enemies.encounters.ToDictionary(encounter => encounter.id, StringComparer.Ordinal);
            CardOrder = Array.AsReadOnly(cards.entries.Select(card => card.id).ToArray());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Invalidate() => _current = null;

        private static GameBalance Load() => new GameBalance(
            Read<PlayerConfig>(PlayerFile), Read<BattleConfig>(BattleFile), Read<CardConfig>(CardsFile),
            Read<EnemyConfig>(EnemiesFile), Read<EventConfig>(EventsFile));

        private static T Read<T>(string file) where T : class
        {
            string path = ResourceFolder + "/" + file;
            TextAsset asset = Resources.Load<TextAsset>(path);
            if (!asset) throw new InvalidOperationException("找不到数值配置 " + path + ".json");
            return JsonUtility.FromJson<T>(asset.text)
                ?? throw new InvalidOperationException("无法读取数值配置 " + path + ".json");
        }
    }
}
