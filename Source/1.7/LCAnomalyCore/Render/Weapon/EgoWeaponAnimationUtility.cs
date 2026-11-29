using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Render.Weapon
{
    /// <summary>E.G.O. 武器动画通用关键帧插值、坐标镜像、精灵绘制与挥砍残影工具集。</summary>
    public static class EgoWeaponAnimationUtility
    {
        private static readonly Dictionary<Texture, Material> ghostMatCache = new Dictionary<Texture, Material>();

        /// <summary>为 Cutout 类武器材质获取支持 Alpha 混合的透明材质缓存（用于半透明残影）。</summary>
        public static Material GetGhostMaterial(Material sourceMat)
        {
            if (sourceMat == null)
            {
                return null;
            }

            if (sourceMat.shader != ShaderDatabase.Cutout
                && sourceMat.shader != ShaderDatabase.CutoutComplex
                && sourceMat.shader != ShaderDatabase.CutoutFlying
                && sourceMat.shader != ShaderDatabase.CutoutComplexBlend)
            {
                return sourceMat;
            }

            Texture tex = sourceMat.mainTexture;
            if (tex == null || ShaderDatabase.Transparent == null || !UnityData.IsInMainThread)
            {
                return sourceMat;
            }

            if (ghostMatCache.TryGetValue(tex, out Material cached) && cached != null)
            {
                return cached;
            }

            Material transparentMat = MaterialPool.MatFrom(new MaterialRequest(tex, ShaderDatabase.Transparent));
            if (transparentMat != null)
            {
                ghostMatCache[tex] = transparentMat;
                return transparentMat;
            }

            return sourceMat;
        }

        /// <summary>在关键帧序列中按规范化进度或 Tick 平滑插值武器位置、角度与缩放。</summary>
        public static WeaponKeyframe SampleWeapon(WeaponKeyframe[] keys, float t)
        {
            if (keys == null || keys.Length == 0)
            {
                return new WeaponKeyframe(t, 0f, 0f, 0f, 1f);
            }

            if (t <= keys[0].T)
            {
                return keys[0];
            }

            int last = keys.Length - 1;
            if (t >= keys[last].T)
            {
                return keys[last];
            }

            for (int i = 0; i < last; i++)
            {
                WeaponKeyframe a = keys[i];
                WeaponKeyframe b = keys[i + 1];
                if (t >= a.T && t <= b.T)
                {
                    float span = b.T - a.T;
                    float u = span > 0.0001f ? Mathf.Clamp01((t - a.T) / span) : 0f;
                    float posX = Mathf.Lerp(a.PosX, b.PosX, u);
                    float posZ = Mathf.Lerp(a.PosZ, b.PosZ, u);
                    float angle = a.AngleDeg + Mathf.DeltaAngle(a.AngleDeg, b.AngleDeg) * u;
                    float scale = Mathf.Lerp(a.Scale, b.Scale, u);
                    return new WeaponKeyframe(t, posX, posZ, angle, scale);
                }
            }

            return keys[last];
        }

        /// <summary>在关键帧序列中平滑插值持握者的身体位移与前倾/后仰角。</summary>
        public static BodyKeyframe SampleBody(BodyKeyframe[] keys, float t)
        {
            if (keys == null || keys.Length == 0)
            {
                return new BodyKeyframe(t, 0f, 0f, 0f);
            }

            if (t <= keys[0].T)
            {
                return keys[0];
            }

            int last = keys.Length - 1;
            if (t >= keys[last].T)
            {
                return keys[last];
            }

            for (int i = 0; i < last; i++)
            {
                BodyKeyframe a = keys[i];
                BodyKeyframe b = keys[i + 1];
                if (t >= a.T && t <= b.T)
                {
                    float span = b.T - a.T;
                    float u = span > 0.0001f ? Mathf.Clamp01((t - a.T) / span) : 0f;
                    float ox = Mathf.Lerp(a.OffsetX, b.OffsetX, u);
                    float oz = Mathf.Lerp(a.OffsetZ, b.OffsetZ, u);
                    float lean = a.LeanDeg + Mathf.DeltaAngle(a.LeanDeg, b.LeanDeg) * u;
                    return new BodyKeyframe(t, ox, oz, lean);
                }
            }

            return keys[last];
        }

        /// <summary>将规范化右侧朝向的身体位移与倾角转换至世界坐标系。</summary>
        public static EgoWeaponBodyPose ToWorldBodyPose(float localOffsetX, float localOffsetZ, float localLeanDeg, bool facingLeft)
        {
            float sign = facingLeft ? -1f : 1f;
            return new EgoWeaponBodyPose(new Vector3(localOffsetX * sign, 0f, localOffsetZ), localLeanDeg * sign, hasOverride: true);
        }

        /// <summary>以规范化本地偏移、旋转角与大小绘制单个武器精灵（自动处理朝左时的水平翻转）。</summary>
        public static void DrawWeaponSprite(
            Material mat,
            Vector3 basePos,
            float altitudeY,
            float localPosX,
            float localPosZ,
            float localAngleDeg,
            Vector2 drawSize,
            bool facingLeft,
            float scale = 1f,
            float alpha = 1f,
            Color? tint = null,
            MaterialPropertyBlock propBlock = null,
            bool spriteNativeFacingLeft = false)
        {
            if (mat == null || alpha <= 0.01f)
            {
                return;
            }

            float sign = facingLeft ? -1f : 1f;
            Vector3 worldPos = new Vector3(basePos.x + localPosX * sign, altitudeY, basePos.z + localPosZ);
            Quaternion rot = Quaternion.AngleAxis(localAngleDeg * sign, Vector3.up);
            Vector3 meshScale = new Vector3(drawSize.x * scale, 1f, drawSize.y * scale);
            Mesh mesh = (facingLeft ^ spriteNativeFacingLeft) ? MeshPool.plane10Flip : MeshPool.plane10;
            Matrix4x4 matrix = Matrix4x4.TRS(worldPos, rot, meshScale);

            Material drawMat = mat;
            bool hasAlphaOrTint = propBlock != null || tint.HasValue || alpha < 0.999f;
            if (alpha < 0.99f || (tint.HasValue && tint.Value.a < 0.99f))
            {
                drawMat = GetGhostMaterial(mat) ?? mat;
            }

            if (hasAlphaOrTint)
            {
                MaterialPropertyBlock block = propBlock ?? new MaterialPropertyBlock();
                Color c = tint ?? Color.white;
                c.a *= alpha;
                block.SetColor(ShaderPropertyIDs.Color, c);
                GenDraw.DrawMeshNowOrLater(mesh, matrix, drawMat, drawNow: false, properties: block);
            }
            else
            {
                GenDraw.DrawMeshNowOrLater(mesh, matrix, drawMat, drawNow: false);
            }
        }

        /// <summary>在高速挥砍窗口期间绘制半透明重影残影轨迹。</summary>
        public static void DrawWeaponAfterimages(
            Material mat,
            WeaponKeyframe[] keys,
            float elapsedTicks,
            Vector3 basePos,
            float altitudeY,
            Vector2 drawSize,
            bool facingLeft,
            Color ghostTint,
            MaterialPropertyBlock propBlock = null)
        {
            if (mat == null || keys == null || keys.Length == 0)
            {
                return;
            }

            float[] lags = { 1.5f, 3.2f, 5.0f };
            float[] alphas = { 0.42f, 0.26f, 0.14f };

            for (int i = 0; i < lags.Length; i++)
            {
                float sampleT = elapsedTicks - lags[i];
                if (sampleT < 0f)
                {
                    continue;
                }

                WeaponKeyframe kf = SampleWeapon(keys, sampleT);
                DrawWeaponSprite(
                    mat,
                    basePos,
                    altitudeY - 0.002f * (i + 1),
                    kf.PosX,
                    kf.PosZ,
                    kf.AngleDeg,
                    drawSize,
                    facingLeft,
                    kf.Scale,
                    alphas[i],
                    ghostTint,
                    propBlock);
            }
        }

        /// <summary>计算施放者朝向目标平面的 RimWorld 瞄准角（0=北, 90=东, 180=南, 270=西）。</summary>
        public static float ResolveAimAngle(Pawn pawn, Vector3 targetPos)
        {
            if (pawn != null && (targetPos - pawn.DrawPos).MagnitudeHorizontalSquared() > 0.001f)
            {
                return (targetPos - pawn.DrawPos).AngleFlat();
            }

            return pawn != null ? pawn.Rotation.AsAngle : 90f;
        }
    }
}
