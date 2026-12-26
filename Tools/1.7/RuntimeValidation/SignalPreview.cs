using HarmonyLib;
using LCAnomalyCore.Comp;
using RimWorld;
using UnityEngine;
using Verse;

namespace LC17Validation;

/// <summary>Render the equipment-free tool rigs with the installed game shader, including every lamp and screen attachment.</summary>
internal static class SignalPreview
{
    private static Action frame;
    private static bool DrawRig()
    {
        if (frame==null) return true;
        frame();
        return false;
    }

    internal static void Export(CompAbnormalityTool tool,string id)
    {
        if (id is not ("Theresia" or "Happiness" or "HellTrain" or "Express")) return;
        var root=Environment.GetEnvironmentVariable("LC17_SIGNALS_REVIEW");
        var path=string.IsNullOrEmpty(root)?null:Path.Combine(root,"tools");
        if (path!=null) Directory.CreateDirectory(path);
        var view=new Harmony("LC17Validation.SignalPreview");
        var draw=AccessTools.Method(typeof(PawnCacheRenderer),"OnPostRender");
        var assembly=tool.GetType().Assembly;
        using var reader=new StreamReader(assembly.GetManifestResourceStream("LCAbnormalities.Clips.tsv")!);
        var rig=Traverse.Create(tool).Field("mesh").GetValue();
        var render=AccessTools.Method(rig.GetType(),"Draw");
        bool train=id=="Express";
        var at=new Vector3(0,.35f,0);
        var basis=train ? Matrix4x4.Translate(at) : Traverse.Create(tool).Method("DrawMatrix",at).GetValue<Matrix4x4>();
        int scale=path==null ? 1 : 2;
        var rt=RenderTexture.GetTemporary((train?960:420)*scale,(train?320:420)*scale,24);
        int count=0;
        try
        {
            view.Patch(draw,prefix:new HarmonyMethod(typeof(SignalPreview),nameof(DrawRig)));
            while (reader.ReadLine() is string line)
            {
                var parts=line.Split(' ');
                if (parts[0]!=id) continue;
                int duration=int.Parse(parts[3]);
                int samples=path==null?1:6;
                for(int i=0;i<samples;i++)
                {
                    int age=(i*2+1)*duration/(2*samples);
                    bool west=train && i>=samples/2;
                    frame=()=>render.Invoke(rig,new object[]{id,parts[1],age,west,basis,true,false,0,null});
                    var look=train?new Vector3(west?4.62f:-4.62f,0,.25f):new Vector3(0,0,.74f);
                    Find.PawnCacheRenderer.RenderPawn((Pawn)tool.parent,rt,look,train?.43f:.48f,0,Rot4.South);
                    var tex=rt.CreateTexture2D(TextureFormat.RGBA32,false);
                    try
                    {
                        if (tex.GetPixels32().Count(c=>c.a>20)<120)
                            throw new InvalidOperationException($"Blank {id} {parts[1]} at {age}");
                        if (path!=null) File.WriteAllBytes(Path.Combine(path,$"{id}_{parts[1]}_{i}.png"),tex.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.Destroy(tex); }
                    count++;
                }
            }
            Log.Message($"[LC17] Signals {id} rendered {count} tool samples.");
        }
        finally
        {
            frame=null;
            view.Unpatch(draw,HarmonyPatchType.Prefix,view.Id);
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
