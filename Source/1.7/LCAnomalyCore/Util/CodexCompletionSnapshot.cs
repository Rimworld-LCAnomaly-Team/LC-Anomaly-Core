using System;
using System.Collections.Generic;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Defs;
using LCAnomalyCore.GameComponent;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Util
{
    /// <summary>图鉴整体完成度与里程碑档位快照。</summary>
    public struct CodexCompletionSnapshot
    {
        public int totalEntries;
        public int discoveredEntries;
        public int completedEntries;
        public int unlockedSlots;
        public int totalSlots;
        public float completionPercent;
        public int milestoneTier;
    }
}
