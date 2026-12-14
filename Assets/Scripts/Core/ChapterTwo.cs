using System;
using System.Linq;
using UnityEngine;

namespace CardGame.Core
{
    public enum RegistryChoice { Unset, CopyNames, WarmFire }

    [Serializable]
    public sealed class ChapterTwo
    {
        public const string Entry = "c2_start";
        public const string Camp = "c2_camp";
        public const string Registry = "c2_registry";
        public const string Lamp = "c2_lamp";
        public const string Gate = "c2_gate";

        public MapNode[] nodes;
        public EncounterDef[] encounters;
        public int holdLane, holdRounds, holdRequired, registryHeal;
        public int firstCurse, delayedCurse, curseInterval, phaseThreshold;
        public int baseCurseDamage, finalCurseDamage;
        public int[] baseCurseMasks, finalCurseMasks;

        private static ChapterTwo _current;
        public static ChapterTwo Current => _current ?? (_current = Load());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Invalidate() => _current = null;

        public static bool Contains(string id) => id != null && id.StartsWith("c2_", StringComparison.Ordinal);

        public static MapNode NodeBy(string id) => Contains(id) ? Current.nodes.FirstOrDefault(node => node.id == id) : null;

        public static EncounterDef EncounterBy(string id) =>
            Contains(id) ? Current.encounters.FirstOrDefault(encounter => encounter.id == id) : null;

        private static ChapterTwo Load()
        {
            var file = Resources.Load<TextAsset>("Balance/ChapterTwo");
            if (!file) throw new InvalidOperationException("找不到封灯渡的配置 Balance/ChapterTwo.json。");
            var chapter = JsonUtility.FromJson<ChapterTwo>(file.text);
            if (chapter == null || chapter.nodes == null || chapter.encounters == null ||
                chapter.holdLane < 0 || chapter.holdLane > 2 || chapter.holdRounds < 1 ||
                chapter.holdRequired < 1 || chapter.holdRequired > chapter.holdRounds ||
                chapter.registryHeal < 0 || chapter.firstCurse < 1 || chapter.delayedCurse < chapter.firstCurse ||
                chapter.curseInterval < 1 || chapter.phaseThreshold < 1 || chapter.phaseThreshold >= 100 ||
                chapter.baseCurseDamage < 1 || chapter.finalCurseDamage < 1 ||
                !ValidMasks(chapter.baseCurseMasks) || !ValidMasks(chapter.finalCurseMasks))
                throw new InvalidOperationException("封灯渡配置中的守灯或灯咒数值无效。");
            return chapter;
        }

        private static bool ValidMasks(int[] masks) =>
            masks != null && masks.Length > 0 && masks.All(mask => mask > 0 && mask <= 7);
    }
}
