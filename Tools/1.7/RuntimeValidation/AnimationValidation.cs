using RimWorld;
using UnityEngine;
using Verse;

namespace LC17Validation;

/// <summary>在实际 Pawn 的渲染树中解析轨道，可选导出动画采样帧供目检。</summary>
internal sealed class AnimationValidation
{
    private readonly List<AnimationDef> remaining = DefDatabase<AnimationDef>.AllDefsListForReading
        .Where(def => Startup.IsSeries(def) && def.keyframeParts?.Count > 0).ToList();
    private readonly string output = Environment.GetEnvironmentVariable("LC17_ANIMATION_FRAMES");
    private int clips;
    private int tracks;
    private int facingChecks;

    internal static void CheckOrdealTint(Pawn pawn, Color expected)
    {
        var renderer = pawn.Drawer.renderer;
        renderer.EnsureGraphicsInitialized();
        var parms = new PawnDrawParms { pawn = pawn, facing = Rot4.South, tint = Color.white };
        int checkedNodes = 0;
        void CheckNode(PawnRenderNode node)
        {
            if (node.PrimaryGraphic != null && node.GetType().Name == "PawnRenderNode_DawnPart")
            {
                foreach (bool portrait in new[] { false, true })
                {
                    parms.flags = portrait ? PawnRenderFlags.Portrait : default;
                    var mat = node.Worker.GetFinalizedMaterial(node, parms);
                    var block = node.Worker.GetMaterialPropertyBlock(node, mat, parms);
                    var tint = block.GetColor(ShaderPropertyIDs.Color);
                    if (tint != mat.color * (portrait ? Color.white : expected))
                        throw new InvalidOperationException($"Ordeal tint mismatch: {node.Props.tagDef}, {tint}, portrait={portrait}.");
                }
                ++checkedNodes;
            }
            if (node.children != null)
                foreach (var child in node.children) CheckNode(child);
        }
        CheckNode(renderer.renderTree.rootNode);
        if (checkedNodes == 0) throw new InvalidOperationException("Missing ordeal art layers.");
    }

    internal void Check(Pawn pawn)
    {
        // 导出额外视角时可能初始化图形或拟态缓存，避免改变后续玩法测试的随机序列。
        Rand.PushState();
        try { CheckAnimations(pawn); }
        finally { Rand.PopState(); }
    }

    private void CheckAnimations(Pawn pawn)
    {
        var renderer = pawn.Drawer.renderer;
        renderer.EnsureGraphicsInitialized();
        var tree = renderer.renderTree;
        var original = renderer.CurAnimation;
        int start = tree.animationStartTick;
        bool changed = false;
        if (!string.IsNullOrEmpty(output) && Startup.IsSeries(pawn.kindDef))
        {
            var folder = Directory.CreateDirectory(Path.Combine(output, "Portraits"));
            foreach (float zoom in new[] { 1f, 0.35f })
            {
                Capture(pawn, Path.Combine(folder.FullName, $"{pawn.kindDef.defName}_{(int)(zoom * 100)}.png"), zoom, true);
            }
        }
        try
        {
            foreach (AnimationDef clip in remaining.ToArray())
            {
                if (clip.defName == "OneSin_Idle" && pawn.kindDef.defName != "OneSin") continue;
                if (clip.defName.StartsWith("JudgementBird_VictimHang") != pawn.RaceProps.Humanlike) continue;
                if (!clip.keyframeParts.Keys.All(tag => tree.TryGetNodeByTag(tag, out _))) continue;
                changed = true;
                renderer.SetAnimation(clip);
                renderer.EnsureGraphicsInitialized();
                foreach (var tag in clip.keyframeParts.Keys)
                {
                    if (!tree.TryGetNodeByTag(tag, out var node) || !tree.TryGetAnimationPartForNode(node, out _))
                        throw new InvalidOperationException($"Unresolved track {clip.defName}/{tag.defName} on {pawn.kindDef}.");
                    CheckFacing(pawn, node);
                }
                if (!string.IsNullOrEmpty(output))
                {
                    Directory.CreateDirectory(output);
                    using var state = new AnimationSampleState(pawn, clip);
                    bool fourDirections = string.Equals(clip.modContentPack?.PackageId, "darthcy.lc.abnormalities", StringComparison.OrdinalIgnoreCase);
                    if (fourDirections) state.Face(Rot4.South);
                    for (int i = 0; i < 4; ++i)
                    {
                        int tick = i * clip.durationTicks / 4;
                        state.Seek(tick);
                        tree.animationStartTick = Find.TickManager.TicksGame - tick;
                        string file = $"{clip.defName}_{i}.png";
                        float zoom = SampleZoom(clip.defName);
                        Capture(pawn, Path.Combine(output, file), zoom, false);
                        if (fourDirections)
                        {
                            foreach (var (folder, facing) in new[] { ("West", Rot4.West), ("East", Rot4.East), ("North", Rot4.North) })
                            {
                                state.Face(facing);
                                Capture(pawn, Path.Combine(Directory.CreateDirectory(Path.Combine(output, folder)).FullName, file), zoom, false, facing);
                            }
                            state.Face(Rot4.South);
                        }
                    }
                }
                clips++;
                tracks += clip.keyframeParts.Count;
                remaining.Remove(clip);
            }
        }
        finally
        {
            if (changed)
            {
                renderer.SetAnimation(original);
                tree.animationStartTick = start;
                renderer.EnsureGraphicsInitialized();
                PortraitsCache.SetDirty(pawn);
            }
        }
    }

    private void CheckFacing(Pawn pawn, PawnRenderNode node)
    {
        bool eastArtwork = pawn.kindDef.defName is "ScarecrowSearchingForWisdom" or "WarmHeartedWoodsman"
            or "FragmentOfTheUniverse" or "Ppodae";
        bool frontal = pawn.kindDef.defName is "BurrowingHeaven" or "LaetitiaMonster";
        if ((!eastArtwork && !frontal) || node.PrimaryGraphic == null) return;
        var parms = new PawnDrawParms { pawn = pawn, facing = Rot4.East, tint = Color.white };
        Mesh east = node.GetMesh(parms);
        if (east == null) return;
        parms.facing = Rot4.West;
        Mesh west = node.GetMesh(parms);
        parms.flags = PawnRenderFlags.Portrait;
        if (eastArtwork && (!MirroredPart(east, west) || node.GetMesh(parms) != east))
            throw new InvalidOperationException($"Incorrect west/portrait mirror: {pawn.kindDef}/{node.Props.tagDef}");
        if (frontal && node is LCAnomalyCore.Render.PawnRenderNode_StillState && west != east)
            throw new InvalidOperationException($"Unexpected west mesh on a front-facing joint: {pawn.kindDef}/{node.Props.tagDef}");
        facingChecks++;
    }

    // 裁剪后的平面可能偏离原点。以相同 UV 的顶点检查镜像，覆盖偏移、朝向和尺寸。
    private static bool MirroredPart(Mesh east, Mesh west)
    {
        if (west == null || east == west) return false;
        Vector3[] ev = east.vertices, wv = west.vertices;
        Vector2[] euv = east.uv, wuv = west.uv;
        if (ev.Length != 4 || wv.Length != 4 || euv.Length != 4 || wuv.Length != 4) return false;
        for (int i = 0; i < 4; i++)
        {
            // MeshMakerPlanes 的顶点顺序为左下、左上、右上、右下。
            int j = 3 - i;
            Vector3 reflected = new Vector3(-ev[i].x, ev[i].y, ev[i].z);
            if ((wv[j] - reflected).sqrMagnitude > 1e-10f || euv[i] != wuv[j]) return false;
        }
        return euv[0].x < euv[3].x && wuv[0].x > wuv[3].x;
    }

    private static float SampleZoom(string name)
    {
        // 同一段动画按动作的最大幅度统一取景。此处只控制导图镜头。
        if (name.StartsWith("BurrowingHeaven") || name.StartsWith("PunishingBird_Enraged") ||
            name.StartsWith("Woodsman_Attack") || name.StartsWith("Ppodae_Frenzy") ||
            name.StartsWith("LCOrdeal_VioletShrine") || name.StartsWith("LCOrdeal_AmberMidnight") ||
            name is "LCOrdeal_VioletNoon_Impact" or "NothingThere_TrueGoodbye" or
                "NothingThere_TrueMelee" or "Woodsman_Room_Awaken") return 0.26f;
        return 0.42f;
    }

    private static void Capture(Pawn pawn, string path, float zoom, bool portrait, Rot4? facing = null)
    {
        // 原生 Portrait 标志跳过关键帧的位移、缩放和旋转。动画按地图绘制路径导出。
        int size = portrait ? 256 : 224;
        var render = RenderTexture.GetTemporary(size, size, 24);
        try
        {
            Find.PawnCacheRenderer.RenderPawn(pawn, render, Vector3.zero, zoom, 0f, facing ?? Rot4.South, portrait: portrait);
            var frame = render.CreateTexture2D(TextureFormat.RGBA32, false);
            try { File.WriteAllBytes(path, frame.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(frame); }
        }
        finally { RenderTexture.ReleaseTemporary(render); }
    }

    internal void Finish()
    {
        if (remaining.Count != 0)
            throw new InvalidOperationException("Unbound LC animations: " + string.Join(", ", remaining.Select(c => c.defName)));
        var shaders = DefDatabase<ShaderDef>.AllDefsListForReading.Where(Startup.IsSeries).ToList();
        foreach (var shader in shaders)
            if (shader.Shader == null) throw new InvalidOperationException("Unresolved LC shader: " + shader.defName);
        Log.Message($"[LC17 Validation] SHADER PASS; count={shaders.Count}");
        Log.Message($"[LC17 Validation] ANIMATION PASS; clips={clips}; tracks={tracks}; facingChecks={facingChecks}");
    }
}
