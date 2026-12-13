using UnityEngine;
using Verse;

namespace LCAnomalyCore.ModExtensions
{
    /// <summary>只影响 PawnKind 的头像取景，偏移为头像内的水平和垂直世界单位。</summary>
    public sealed class PortraitFraming : DefModExtension
    {
        public float scale = 1f;
        public Vector2 offset = Vector2.zero;
    }
}
