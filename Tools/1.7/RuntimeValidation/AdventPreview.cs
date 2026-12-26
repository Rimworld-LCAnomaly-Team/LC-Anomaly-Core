using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Jobs;
using LCAnomalyCore.Misc;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Render.Weapon;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static LC17Validation.GameplayValidation;
using static LC17Validation.ValidationComponent;
using Damage = LCAnomalyCore.Defs.DamageDefOf;
using Terminal = LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal;

namespace LC17Validation;

internal static class AdventPreview
{
    private static Action frame;
    private static bool DrawRig()
    {
        if (frame==null) return true;
        frame();
        return false;
    }

    internal static void Render(Pawn pawn,string pose,string filename,bool west=false,int age=30,int duration=180)
    {
        string path=Environment.GetEnvironmentVariable("LC17_ADVENT_PREVIEW");
        string motion=Environment.GetEnvironmentVariable("LC17_ADVENT_MOTION");
        var comp=pawn.GetComp<CompAbnormality>();
        var state=Traverse.Create(comp);
        int now=GenTicks.TicksGame;
        int start=state.Field("started").GetValue<int>(), until=state.Field("until").GetValue<int>();
        bool left=state.Field("left").GetValue<bool>();
        string clip=state.Field("clip").GetValue<string>();
        var harmony=new Harmony("LC17Validation.AdventPreview");
        var draw=AccessTools.Method(typeof(PawnCacheRenderer),"OnPostRender");
        bool export=!path.NullOrEmpty() || !motion.NullOrEmpty();
        bool beam=pose=="Beam";
        bool world=export && (beam || pose=="Baptize" || pawn.def.defName=="PlagueDoctor" || pose=="Idle" && pawn.def.defName=="WhiteNight");
        var ray=beam ? state.Field("ray").GetValue<Vector3>() : default;
        var submit=AccessTools.Method(typeof(GenDraw),"DrawMeshNowOrLater",new[]{
            typeof(Mesh),typeof(Matrix4x4),typeof(Material),typeof(bool),typeof(MaterialPropertyBlock)});
        int scale=export ? 2:1;
        var rt=RenderTexture.GetTemporary(640*scale,520*scale,24);
        var render=AccessTools.Method(comp.GetType(),"Render");
        try
        {
            state.Field("clip").SetValue(pose);
            state.Field("left").SetValue(west);
            state.Field("started").SetValue(now-age);
            state.Field("until").SetValue(now-age+duration);
            var matrix=Matrix4x4.Translate(new Vector3(0,.35f,0));
            if (world)
            {
                harmony.Patch(submit,prefix:new HarmonyMethod(typeof(TwilightPreview),"Immediate"));
                if (beam) state.Field("ray").SetValue(new Vector3(west ? -2.28f:2.28f,.35f,.55f));
                frame=()=>TwilightPreview.DrawImmediately(()=>render.Invoke(comp,new object[]{matrix,false}));
            }
            else frame=()=>render.Invoke(comp,new object[]{matrix,true});
            harmony.Patch(draw,prefix:new HarmonyMethod(typeof(AdventPreview),nameof(DrawRig)));
            Find.PawnCacheRenderer.RenderPawn(pawn,rt,new Vector3(0,0,.6f),.36f,0,Rot4.South);
            if (beam)
            {
                var mesh=state.Field("bodyMesh").GetValue();
                var anchor=AccessTools.Method(mesh.GetType(),"TryAnchor");
                if (!new[]{"Wand_circle","Wand_light"}.Any(slot=>(bool)anchor.Invoke(mesh,new object[]{slot,null})))
                    throw new InvalidOperationException("Wand has no active beam origin");
            }
            var tex=rt.CreateTexture2D(TextureFormat.RGBA32,false);
            try
            {
                int n=tex.GetPixels32().Count(x=>x.a>20);
                if (n<300) throw new InvalidOperationException($"Empty advent rig {pawn.def} {pose} {age}");
                if (!path.NullOrEmpty())
                {
                    Directory.CreateDirectory(path);
                    File.WriteAllBytes(Path.Combine(path,filename+".png"),tex.EncodeToPNG());
                }
            }
            finally { UnityEngine.Object.Destroy(tex); }
            // Advance the pose in the validation camera only. The simulation
            // stays at the checkpoint, including the positions of the targets.
            if (!motion.NullOrEmpty())
            {
                int ticks=filename switch
                {
                    "empty" or "blessed11" or "blessed12" or "inside3" or "outside" => 300,
                    "kiss" => 120,
                    "calling" or "ApostleGuardianUp" or "ApostleScytheDownstrokeWest" or
                    "ApostleWandBeam" or "ApostleSpearAim" or "ApostleSpearDash" => duration,
                    _ => 0
                };
                if (ticks>0)
                {
                    Directory.CreateDirectory(motion);
                    for(int t=0;t<ticks;t+=3)
                    {
                        state.Field("started").SetValue(now-t);
                        state.Field("until").SetValue(now-t+ticks);
                        Find.PawnCacheRenderer.RenderPawn(pawn,rt,new Vector3(0,0,.6f),.36f,0,Rot4.South);
                        var image=rt.CreateTexture2D(TextureFormat.RGBA32,false);
                        try { File.WriteAllBytes(Path.Combine(motion,$"{filename}_{t:D3}.png"),image.EncodeToPNG()); }
                        finally { UnityEngine.Object.Destroy(image); }
                    }
                }
            }
        }
        finally
        {
            state.Field("started").SetValue(start);
            state.Field("until").SetValue(until);
            state.Field("clip").SetValue(clip);
            state.Field("left").SetValue(left);
            frame=null;
            if (beam) state.Field("ray").SetValue(ray);
            if (world) harmony.Unpatch(submit,HarmonyPatchType.Prefix,harmony.Id);
            harmony.Unpatch(draw,HarmonyPatchType.Prefix,harmony.Id);
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
