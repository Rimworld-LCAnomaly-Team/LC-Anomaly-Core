using System.Collections.Generic;
using LCAnomalyCore.Util;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.GameComponent
{
    /// <summary>
    /// 主管战术子弹实时视觉特效管理器：渲染天降光束轨迹、扩散靶环与十字锁定准星（纯瞬态不写存档）。
    /// </summary>
    [StaticConstructorOnStartup]
    public class MapComponent_LCBulletVfx : Verse.MapComponent
    {
        private struct BulletVfxInstance
        {
            public Vector3 targetPos;
            public float radius;
            public Color color;
            public int ageTicks;
            public int durationTicks;
            public bool isExecution;
        }

        private static readonly Material MatBeamCore = MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.MoteGlow, Color.white);
        private static readonly Material MatReticleRing = MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.TransparentPostLight, Color.white);

        private readonly List<BulletVfxInstance> activeEffects = new List<BulletVfxInstance>();
        private readonly MaterialPropertyBlock propBlock = new MaterialPropertyBlock();

        /// <summary>初始化 <c>MapComponent_LCBulletVfx</c> 类的新实例。</summary>
        public MapComponent_LCBulletVfx(Map map) : base(map)
        {
        }

        /// <summary>当前地图正在播放的主管战术子弹特效数量。</summary>
        public int ActiveEffectCount => activeEffects.Count;

        /// <summary>在目标格位生成对应类型的主管战术子弹轨迹光束与扩散环特效。</summary>
        public void SpawnBulletEffect(IntVec3 targetCell, EManagerBulletType bulletType)
        {
            if (map == null || !targetCell.InBounds(map))
            {
                return;
            }

            Vector3 pos = targetCell.ToVector3Shifted();
            pos.y = AltitudeLayer.MetaOverlays.AltitudeFor();
            activeEffects.Add(new BulletVfxInstance
            {
                targetPos = pos,
                radius = ManagerBulletUtility.GetBulletRadius(bulletType),
                color = ManagerBulletUtility.GetBulletAccentColor(bulletType),
                ageTicks = 0,
                durationTicks = 34,
                isExecution = bulletType == EManagerBulletType.Execution
            });
        }

        /// <inheritdoc />
        public override void MapComponentTick()
        {
            base.MapComponentTick();
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                BulletVfxInstance inst = activeEffects[i];
                inst.ageTicks++;
                if (inst.ageTicks >= inst.durationTicks)
                {
                    activeEffects.RemoveAt(i);
                }
                else
                {
                    activeEffects[i] = inst;
                }
            }
        }

        /// <inheritdoc />
        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if (Find.CurrentMap != map || activeEffects.Count == 0)
            {
                return;
            }

            for (int i = 0; i < activeEffects.Count; i++)
            {
                DrawEffect(activeEffects[i]);
            }
        }

        private void DrawEffect(BulletVfxInstance inst)
        {
            float lifeProgress = Mathf.Clamp01((float)inst.ageTicks / Mathf.Max(1, inst.durationTicks));
            float fade = Mathf.Pow(1f - lifeProgress, 1.35f);
            Color baseCol = inst.color;

            // 1. Sky-to-ground trajectory flash beam (first 16 ticks)
            if (inst.ageTicks < 16)
            {
                float beamT = inst.ageTicks / 16f;
                float beamAlpha = (1f - beamT) * 0.92f;
                float width = (inst.isExecution ? 0.62f : 0.44f) * (1f - beamT * 0.85f);
                const float beamLength = 15f;

                Vector3 beamCenter = inst.targetPos + new Vector3(0f, 0.08f, beamLength * 0.5f * (1f - beamT * 0.35f));
                Matrix4x4 beamMatrix = Matrix4x4.TRS(beamCenter, Quaternion.identity, new Vector3(width, 1f, beamLength));
                propBlock.Clear();
                propBlock.SetColor(ShaderPropertyIDs.Color, new Color(baseCol.r, baseCol.g, baseCol.b, beamAlpha));
                GenDraw.DrawMeshNowOrLater(MeshPool.plane10, beamMatrix, MatBeamCore, drawNow: false, properties: propBlock);

                // Bright inner white core
                Matrix4x4 coreMatrix = Matrix4x4.TRS(beamCenter + new Vector3(0f, 0.01f, 0f), Quaternion.identity, new Vector3(width * 0.42f, 1f, beamLength));
                propBlock.Clear();
                propBlock.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, beamAlpha));
                GenDraw.DrawMeshNowOrLater(MeshPool.plane10, coreMatrix, MatBeamCore, drawNow: false, properties: propBlock);
            }

            // 2. Expanding targeting shockwave & cardinal reticle bars
            float curRadius = Mathf.Lerp(inst.radius * 0.35f, inst.radius * 1.08f, Mathf.Sqrt(lifeProgress));
            Color ringCol = new Color(baseCol.r, baseCol.g, baseCol.b, fade * 0.85f);
            propBlock.Clear();
            propBlock.SetColor(ShaderPropertyIDs.Color, ringCol);

            // Inner flash disc during initial impact
            if (lifeProgress < 0.45f)
            {
                float flashAlpha = (1f - lifeProgress / 0.45f) * 0.42f;
                propBlock.Clear();
                propBlock.SetColor(ShaderPropertyIDs.Color, new Color(baseCol.r, baseCol.g, baseCol.b, flashAlpha));
                Matrix4x4 flashMatrix = Matrix4x4.TRS(inst.targetPos + new Vector3(0f, 0.02f, 0f), Quaternion.identity, new Vector3(curRadius * 0.7f, 1f, curRadius * 0.7f));
                GenDraw.DrawMeshNowOrLater(MeshPool.plane10, flashMatrix, MatBeamCore, drawNow: false, properties: propBlock);
            }

            // Perimeter ring segments + cardinal crosshair lock ticks (100% GenDraw.DrawMeshNowOrLater, no Graphics.DrawMesh)
            const int segments = 16;
            float circumference = 2f * Mathf.PI * Mathf.Max(0.4f, curRadius);
            float segLen = (circumference / segments) * 0.88f;
            float ringThickness = inst.isExecution ? 0.14f : 0.10f;
            propBlock.Clear();
            propBlock.SetColor(ShaderPropertyIDs.Color, ringCol);
            for (int s = 0; s < segments; s++)
            {
                float angleDeg = s * (360f / segments) + inst.ageTicks * 2.5f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angleRad) * curRadius, 0.04f, Mathf.Sin(angleRad) * curRadius);
                Quaternion rot = Quaternion.AngleAxis(-angleDeg + 90f, Vector3.up);
                Matrix4x4 segMat = Matrix4x4.TRS(inst.targetPos + offset, rot, new Vector3(segLen, 1f, ringThickness));
                GenDraw.DrawMeshNowOrLater(MeshPool.plane10, segMat, MatReticleRing, drawNow: false, properties: propBlock);
            }

            // 4 cardinal crosshair lock ticks
            float tickLen = Mathf.Clamp(inst.radius * 0.34f, 0.45f, 1.1f);
            for (int c = 0; c < 4; c++)
            {
                float angleDeg = c * 90f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                Vector3 tickPos = inst.targetPos + new Vector3(Mathf.Cos(angleRad) * curRadius, 0.05f, Mathf.Sin(angleRad) * curRadius);
                Quaternion rot = Quaternion.AngleAxis(-angleDeg + 90f, Vector3.up);
                Matrix4x4 tickMat = Matrix4x4.TRS(tickPos, rot, new Vector3(0.11f, 1f, tickLen));
                GenDraw.DrawMeshNowOrLater(MeshPool.plane10, tickMat, MatBeamCore, drawNow: false, properties: propBlock);
            }
        }
    }
}