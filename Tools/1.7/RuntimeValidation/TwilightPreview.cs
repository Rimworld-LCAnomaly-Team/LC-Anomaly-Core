using HarmonyLib;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using UnityEngine;
using Verse;

namespace LC17Validation;

// 只在显式要求导出时使用离屏相机。将地图上延迟提交的武器网格放进同一次相机绘制。
internal static class TwilightPreview
{
    private static Pawn wearer;
    private static bool drawing;
    private static Action archiveFrame;
    private static readonly Dictionary<Material, Material> copies = new();

    private static void DrawEquipment()
    {
        if (wearer == null) return;
        drawing = true;
        try
        {
            if (archiveFrame != null) { archiveFrame(); return; }
            PawnRenderUtility.DrawEquipmentAndApparelExtras(wearer, new Vector3(0, .35f, 0), Rot4.West, PawnRenderFlags.None);
            if (!EgoWeaponAnimationManager.TryGetActive(wearer, out var play) || play.ClipId != "TwilightZenith") return;
            var beats = Traverse.Create(GenTypes.GetTypeInAnyAssembly("LCAbnormalities.BlackForest.TwilightWeaponAnimHandler"))
                .Field("Beats").GetValue<int[]>();
            for (int i = 0; i < beats.Length; ++i)
            {
                float dt = Find.TickManager.TicksGame - play.StartTick - beats[i];
                if (dt < -4 || dt >= 16) continue;
                var vfx = GenTypes.GetTypeInAnyAssembly("LCAbnormalities.BlackForest.TwilightVfx");
                AccessTools.Method(vfx, "Impact").Invoke(null, new object[] { new Vector3(-2.65f, 0, 0), i, dt, true });
            }
        }
        finally { drawing = false; }
    }

    internal static void DrawImmediately(Action draw)
    {
        drawing=true;
        try { draw(); }
        finally
        {
            drawing=false;
            foreach (var copy in copies.Values) UnityEngine.Object.Destroy(copy);
            copies.Clear();
        }
    }

    private static void Immediate(ref Matrix4x4 matrix, ref Material mat, ref bool drawNow, MaterialPropertyBlock properties)
    {
        if (!drawing) return;
        drawNow = true;
        // 将地图顶层的落点特效放回离屏相机的近裁面以内。
        if (matrix.m13 >= AltitudeLayer.MoteOverhead.AltitudeFor())
            matrix.m13 += .42f - AltitudeLayer.MoteOverhead.AltitudeFor();
        if (properties == null) return;
        if (!copies.TryGetValue(mat, out var copy)) copies.Add(mat, copy = new Material(mat));
        copy.SetColor(ShaderPropertyIDs.Color, properties.GetColor(ShaderPropertyIDs.Color));
        mat = copy;
    }

    internal static void ExportArchive(Pawn pawn,string name,string mode)
    {
        bool idle=mode=="idle";
        var review=OrchardValidation.ReviewDirectory(name,idle ? "idle" : "ego");
        string output=review??Environment.GetEnvironmentVariable(idle ? "LC17_IDLE_FRAMES" : "LC17_EGO_FRAMES");
        if(string.IsNullOrEmpty(output)) return;
        EgoWeaponAnimPlayback play=null;
        if(!idle && !EgoWeaponAnimationManager.TryGetActive(pawn,out play)) return;
        Directory.CreateDirectory(output);
        int start=play?.StartTick ?? GenTicks.TicksGame;
        float aim=play?.AimAngleDeg ?? 0;
        var harmony=new Harmony("LC17Validation.ArchiveEquipment");
        var camera=AccessTools.Method(typeof(PawnCacheRenderer),"OnPostRender");
        var submit=AccessTools.Method(typeof(GenDraw),"DrawMeshNowOrLater",new[]{
            typeof(Mesh),typeof(Matrix4x4),typeof(Material),typeof(bool),typeof(MaterialPropertyBlock)});
        int scale=review==null ? 1 : 2;
        var rt=RenderTexture.GetTemporary(600*scale,360*scale,24);
        try
        {
            harmony.Patch(camera,postfix:new HarmonyMethod(typeof(TwilightPreview),nameof(DrawEquipment)));
            harmony.Patch(submit,prefix:new HarmonyMethod(typeof(TwilightPreview),nameof(Immediate)));
            wearer=pawn;
            pawn.Drawer.renderer.EnsureGraphicsInitialized();
            EgoWeaponAnimationManager.TryGetHandler(pawn.equipment.Primary.def.defName,out var handler);
            var track=Traverse.Create(handler);
            int beat=idle ? 0 : track.Field("Beat").GetValue<int>();
            bool paradise=name=="WhiteNight" && !idle;
            if (paradise && mode=="shot") beat=track.Property("Contact").GetValue<int>();
            var specialFx=paradise ? AccessTools.Method(GenTypes.GetTypeInAnyAssembly("LCAbnormalities.WhiteNight.AdventVisuals"),"Attack") : null;
            var tint=idle ? Color.white : track.Field("Tint").GetValue<Color>();
            var fx=AccessTools.Method(GenTypes.GetTypeInAnyAssembly("LCAbnormalities.Archive.ArchiveVfx"),"Technique");
            foreach(var facing in new[]{Rot4.East,Rot4.West})
            {
                int sign=facing==Rot4.East ? 1 : -1;
                if(!idle) EgoWeaponAnimationManager.UpdateAimAngle(pawn,facing.AsAngle);
                archiveFrame=() =>
                {
                    var origin=new Vector3(0,.35f,0);
                    if(idle)
                    {
                        var ctx=new EgoWeaponDrawContext(pawn,pawn.equipment.Primary,origin,facing,
                            PawnRenderFlags.None,facing.AsAngle,sign<0,false,true,null,0,0);
                        if(!handler.TryDrawWeapon(ctx)) throw new InvalidOperationException("Missing idle "+name);
                        return;
                    }
                    PawnRenderUtility.DrawEquipmentAndApparelExtras(pawn,origin,facing,PawnRenderFlags.None);
                    if(paradise)
                        specialFx.Invoke(null,new object[]{origin,new Vector3(sign*2.3f,.35f,0),GenTicks.TicksGame-play.StartTick-beat,mode=="shot",32f,null,null});
                    else if(mode=="art")
                        fx.Invoke(null,new object[]{name,origin,new Vector3(sign*2.3f,.35f,0),GenTicks.TicksGame-play.StartTick-beat,tint,pawn.equipment.Primary});
                };
                bool detail=paradise && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LC17_ADVENT_MOTION"));
                int stride=detail || name=="KnightOfDespair" && mode=="art" ? 1 : 3;
                for(int t=0;t<(idle ? 105 : play.DurationTicks);t+=stride)
                {
                    if(idle) Find.TickManager.DebugSetTicksGame(start+t);
                    else
                    {
                        play.StartTick=GenTicks.TicksGame-t;
                        EgoWeaponAnimationManager.TickAll();
                    }
                    bool wide=review!=null && mode=="art" &&
                        name is "SnowWhiteApple" or "Alriune" or "LittlePrince" or "MoonPiano" or "ParasiteTree" or "CherryBlossoms";
                    bool high=review!=null && mode=="art" && name is "GalaxyChild" or "Rudolta";
                    Find.PawnCacheRenderer.RenderPawn(pawn,rt,new Vector3(sign*.73f,0,high ? 1.15f : 0),
                        idle ? .64f : high ? .218f : wide ? .205f : .32f,0,facing);
                    var image=rt.CreateTexture2D(TextureFormat.RGBA32,false);
                    try{File.WriteAllBytes(Path.Combine(output,$"{name}_{mode}_{facing.AsInt}_{t:D3}.png"),image.EncodeToPNG());}
                    finally{UnityEngine.Object.Destroy(image);}
                }
            }
        }
        finally
        {
            archiveFrame=null;
            wearer=null;
            if(idle) Find.TickManager.DebugSetTicksGame(start);
            else
            {
                play.StartTick=start;
                EgoWeaponAnimationManager.UpdateAimAngle(pawn,aim);
                EgoWeaponAnimationManager.TickAll();
            }
            harmony.Unpatch(camera,HarmonyPatchType.Postfix,harmony.Id);
            harmony.Unpatch(submit,HarmonyPatchType.Prefix,harmony.Id);
            RenderTexture.ReleaseTemporary(rt);
            foreach(var copy in copies.Values) UnityEngine.Object.Destroy(copy);
            copies.Clear();
        }
    }

    internal static void Export(Pawn pawn)
    {
        string output = Environment.GetEnvironmentVariable("LC17_TWILIGHT_FRAMES");
        if (string.IsNullOrEmpty(output)) return;
        Directory.CreateDirectory(output);
        var original = pawn.story.bodyType;
        var hair = pawn.story.hairDef;
        var beard = pawn.style.beardDef;
        var color = pawn.story.HairColor;
        var harmony = new Harmony("LC17Validation.Twilight");
        var camera = AccessTools.Method(typeof(PawnCacheRenderer), "OnPostRender");
        var submit = AccessTools.Method(typeof(GenDraw), "DrawMeshNowOrLater", new[] {
            typeof(Mesh), typeof(Matrix4x4), typeof(Material), typeof(bool), typeof(MaterialPropertyBlock) });
        var rt = RenderTexture.GetTemporary(960, 640, 24);
        void Save(string name, float zoom, Rot4 facing)
        {
            var offset = wearer == null ? Vector3.zero : new Vector3(-.64f, 0, 0);
            Find.PawnCacheRenderer.RenderPawn(pawn, rt, offset, zoom, 0, facing);
            var tex = rt.CreateTexture2D(TextureFormat.RGBA32, false);
            try { File.WriteAllBytes(Path.Combine(output, name + ".png"), tex.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(tex); }
        }
        try
        {
            pawn.story.hairDef = DefDatabase<HairDef>.GetNamed("BriefPonytail");
            pawn.style.beardDef = BeardDefOf.NoBeard;
            pawn.story.HairColor = new Color(.42f, .13f, .18f);
            foreach (string name in new[] { "Male", "Female", "Thin", "Hulk", "Fat" })
            {
                pawn.story.bodyType = DefDatabase<BodyTypeDef>.GetNamed(name);
                pawn.Drawer.renderer.SetAllGraphicsDirty();
                pawn.Drawer.renderer.EnsureGraphicsInitialized();
                foreach (Rot4 facing in new[] { Rot4.South, Rot4.East, Rot4.North, Rot4.West })
                    Save($"{name}_{facing.AsInt}", .7f, facing);
            }
            pawn.story.bodyType = BodyTypeDefOf.Female;
            pawn.Drawer.renderer.SetAllGraphicsDirty();
            pawn.Drawer.renderer.EnsureGraphicsInitialized();
            harmony.Patch(camera, postfix: new HarmonyMethod(typeof(TwilightPreview), nameof(DrawEquipment)));
            harmony.Patch(submit, prefix: new HarmonyMethod(typeof(TwilightPreview), nameof(Immediate)));
            wearer = pawn;
            int index = 0;
            foreach (var (clip, duration) in new[] { ("TwilightSweep", 120), ("TwilightZenith", 196) })
            {
                EgoWeaponAnimationManager.Play(pawn, pawn.equipment.Primary, clip, duration, 270f);
                if (!EgoWeaponAnimationManager.TryGetActive(pawn, out var play)) throw new InvalidOperationException(clip);
                for (int t = 0; t < duration; t += 2)
                {
                    play.StartTick = Find.TickManager.TicksGame - t;
                    EgoWeaponAnimationManager.TickAll();
                    Save($"{index++:D4}", .33f, Rot4.West);
                    if (clip == "TwilightSweep" && t == 62)
                    {
                        play.StartTick--;
                        EgoWeaponAnimationManager.TickAll();
                        Save("SweepContact_063", .33f, Rot4.West);
                    }
                }
            }
        }
        finally
        {
            wearer = null;
            harmony.Unpatch(camera, HarmonyPatchType.Postfix, harmony.Id);
            harmony.Unpatch(submit, HarmonyPatchType.Prefix, harmony.Id);
            EgoWeaponAnimationManager.Stop(pawn);
            pawn.story.hairDef = hair;
            pawn.style.beardDef = beard;
            pawn.story.HairColor = color;
            pawn.story.bodyType = original;
            pawn.Drawer.renderer.SetAllGraphicsDirty();
            RenderTexture.ReleaseTemporary(rt);
            foreach (var copy in copies.Values) UnityEngine.Object.Destroy(copy);
            copies.Clear();
        }
    }
}

