using RimWorld;
using UnityEngine;
using Verse;

namespace LC17Validation;

/// <summary>独立导出五种原版体型、四向防具和饰品叠穿效果，不触碰玩家存档。</summary>
internal static class OrchardWardrobe
{
    internal static void Verify(Map map,string[] ids)
    {
        bool signal=ids==SignalsValidation.Units;
        bool advent=ids is ["WhiteNight"];
        // 全批防具在同一个角色、同一相机上试穿。保留各批次默认的抽样范围。
        string archivePath=advent?Environment.GetEnvironmentVariable("LC17_ARCHIVE_WARDROBE"):null;
        bool archive=!string.IsNullOrWhiteSpace(archivePath);
        string folder=archive?archivePath:Environment.GetEnvironmentVariable(advent?"LC17_ADVENT_WARDROBE":signal?"LC17_SIGNALS_WARDROBE":"LC17_ORCHARD_WARDROBE");
        if (string.IsNullOrEmpty(folder)) return;
        if (archive)
            ids=DefDatabase<ThingDef>.AllDefsListForReading
                .Where(d=>d.modContentPack?.PackageId.Equals("darthcy.lc.abnormalities",StringComparison.OrdinalIgnoreCase)==true
                    && d.IsApparel && d.defName.StartsWith("Apparel_") && d.defName.EndsWith("Suit"))
                .Select(d=>d.defName[8..^4]).OrderBy(d=>d,StringComparer.Ordinal).ToArray();
        Directory.CreateDirectory(folder);
        var actor=GameplayValidation.SpawnValidationColonist(map,map.Center);
        var old=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(768,768,24);
        var tex=new Texture2D(768,768,TextureFormat.RGBA32,false);
        int written=0;
        try
        {
            actor.equipment.DestroyAllEquipment();
            actor.apparel.DestroyAll();
            actor.story.hairDef=DefDatabase<HairDef>.GetNamed("BriefPonytail");
            actor.style.beardDef=BeardDefOf.NoBeard;
            actor.story.HairColor=new Color(.24f,.18f,.16f);
            void Export(string body,string name)
            {
                actor.Drawer.renderer.SetAllGraphicsDirty();
                actor.Drawer.renderer.EnsureGraphicsInitialized();
                foreach (var facing in new[]{Rot4.South,Rot4.East,Rot4.North,Rot4.West})
                {
                    Find.PawnCacheRenderer.RenderPawn(actor,rt,new Vector3(0,0,.06f),.87f,0,facing);
                    RenderTexture.active=rt;
                    tex.ReadPixels(new Rect(0,0,768,768),0,0);
                    tex.Apply();
                    if (tex.GetPixels32().Count(c=>c.a>20)<1500)
                        throw new InvalidOperationException("Empty garment render "+name+" "+body+" "+facing);
                    File.WriteAllBytes(Path.Combine(folder,$"Human_{body}_{name}_{facing.AsInt}.png"),tex.EncodeToPNG());
                    written++;
                }
            }
            foreach (string body in new[]{"Male","Female","Thin","Hulk","Fat"})
            {
                actor.story.bodyType=DefDatabase<BodyTypeDef>.GetNamed(body);
                if (archive)
                {
                    // Otherwise every body inherits a different random head on each run.
                    actor.story.headType = DefDatabase<HeadTypeDef>.GetNamed(body switch
                    {
                        "Female" => "Female_AverageNormal",
                        "Thin" => "Female_NarrowPointy",
                        "Hulk" => "Male_AverageWide",
                        "Fat" => "Male_NarrowWide",
                        _ => "Male_AverageNormal"
                    });
                }
                foreach (var unit in ids)
                {
                    actor.apparel.DestroyAll();
                    if (unit!="DimensionalRefraction")
                    {
                        var suit=(Apparel)ThingMaker.MakeThing(ThingDef.Named("Apparel_"+unit+"Suit"));
                        actor.apparel.Wear(suit,false);
                        if (suit.Wearer!=actor) throw new InvalidOperationException("Cannot wear "+unit);
                        Export(body,suit.def.defName);
                    }
                    if (archive) continue;
                    if ((!advent && body!="Female") || unit is "LadyFacingWall" or "CrumblingArmor") continue;
                    if (unit=="DimensionalRefraction")
                        actor.apparel.Wear((Apparel)ThingMaker.MakeThing(ThingDef.Named("Apparel_Frequency176MHzSuit")),false);
                    var gift=(Apparel)ThingMaker.MakeThing(ThingDef.Named("Accessory_"+unit));
                    actor.apparel.Wear(gift,false);
                    if (gift.Wearer!=actor || actor.apparel.WornApparel.Count!=2)
                        throw new InvalidOperationException("Gift replaced suit "+unit);
                    Export(body,gift.def.defName);
                    if (advent)
                    {
                        actor.apparel.Wear((Apparel)ThingMaker.MakeThing(ThingDef.Named("Accessory_ApocalypseBird")),false);
                        if (actor.apparel.WornApparel.Count!=3) throw new InvalidOperationException("Wings conflict on "+body);
                        Export(body,"BothWings");
                    }
                }
                if (archive)
                {
                    foreach (var giftDef in DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.IsApparel &&
                        d.modContentPack?.PackageId.Equals("darthcy.lc.abnormalities",StringComparison.OrdinalIgnoreCase)==true &&
                        d.defName.StartsWith("Accessory_")))
                    {
                        string unit=giftDef.defName[10..];
                        string suit=unit switch
                        {
                            "DimensionalRefraction"=>"Frequency176MHz", "Censored"=>"ApocalypseBird",
                            "SingingMachine"=>"AllAroundHelper", _=>unit
                        };
                        actor.apparel.DestroyAll();
                        actor.apparel.Wear((Apparel)ThingMaker.MakeThing(ThingDef.Named("Apparel_"+suit+"Suit")),false);
                        actor.apparel.Wear((Apparel)ThingMaker.MakeThing(giftDef),false);
                        if (actor.apparel.WornApparel.Count!=2)
                            throw new InvalidOperationException("Gift and armor conflict: "+giftDef+" / "+body);
                        Export(body,giftDef.defName);
                        if (unit=="WhiteNight")
                        {
                            actor.apparel.Wear((Apparel)ThingMaker.MakeThing(ThingDef.Named("Accessory_ApocalypseBird")),false);
                            if (actor.apparel.WornApparel.Count!=3) throw new InvalidOperationException("Wings conflict on "+body);
                            Export(body,"BothWings");
                        }
                    }
                }
            }
        }
        finally
        {
            RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(tex);
            actor.Destroy();
        }
        if (written!=(archive?(62+63+1)*5*4:advent?60:signal?96:404)) throw new InvalidOperationException("Orchard wardrobe samples "+written);
        Log.Message($"[LC17] Wardrobe passed, {written} images for {ids.Length} units.");
    }
}
