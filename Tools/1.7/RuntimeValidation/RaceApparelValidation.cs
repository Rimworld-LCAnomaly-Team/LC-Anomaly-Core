using HarmonyLib;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LC17Validation;

/// <summary>按实际启用的种族验证 HAR 路由、换装及四向渲染。无目标种族时显式跳过。</summary>
internal static class RaceApparelValidation
{
    private static readonly (string mod, string name, string race, string kind, string[] bodies, int suits, int accessories)[] Cases =
    {
        ("miho.fortifiedoutremer", "Miho", "Alien_Miho", "Miho_Colonist", ["Female", "Thin"], 62, 24),
        ("asel.monolynrace", "Monolyn", "MNRace", "Monolyn_WandererPlayer", ["Thin"], 62, 23),
        ("ancot.kiirorace", "Kiiro", "Kiiro_Race", "Kiiro_Colonist", ["Female"], 62, 4),
        ("ancot.milirarace", "Milira", "Milira_Race", "Milira_Colonist", ["Female"], 62, 3)
    };

    public static void Run(Map map)
    {
        var active = Cases.Where(c => ModsConfig.IsActive(c.mod)).ToArray();
        int expected = Environment.GetEnvironmentVariable("LC17_TEST_SUITE") switch
        {
            "Races" => 4,
            "Ancot" => 2,
            "Miho" or "Monolyn" => 1,
            _ => 0
        };
        if (expected > 0 && (active.Length != expected || !ModsConfig.IsActive("darthcy.lc.har.patch")))
            throw new InvalidOperationException($"HAR suite expected the patch and {expected} races, loaded {active.Length} races.");
        if (!ModsConfig.IsActive("darthcy.lc.har.patch") || active.Length == 0)
        {
            Log.Message("[LC17 Validation] HAR SKIP; no active race and patch combination.");
            return;
        }
        string output = Environment.GetEnvironmentVariable("LC17_HAR_FRAMES");
        int size = RenderSize();
        if (!string.IsNullOrWhiteSpace(output)) Directory.CreateDirectory(output);
        bool loading = Environment.GetEnvironmentVariable("LC17_TEST_MODE") == "load";
        string legacyId = Environment.GetEnvironmentVariable("LC17_HAR_LEGACY_BENCH_ID");
        if (loading && !string.IsNullOrWhiteSpace(legacyId))
        {
            // TestLegacyHarSave.ps1 reserves consecutive IDs for the old bench, work piece and its ingredient.
            int benchId = int.Parse(legacyId);
            var recovered = map.listerThings.AllThings.Single(t => t.ThingID == $"Plasteel{benchId}");
            var gear = map.listerThings.AllThings.Single(t => t.ThingID == $"Apparel_OneSinSuit{benchId + 2}");
            // LC_Apparel_EGO disables hit points. The converter preserves extra XML fields, which
            // RimWorld intentionally skips for indestructible suits when restoring an Apparel.
            if (recovered.stackCount != 50 || gear is not Apparel || gear.stackCount != 1 ||
                gear.Position != recovered.Position || (gear.def.useHitPoints && gear.HitPoints != 31))
                throw new InvalidOperationException($"HAR migration: {recovered.ThingID} x{recovered.stackCount} at {recovered.Position}, " +
                    $"{gear.ThingID} x{gear.stackCount} at {gear.Position}, class={gear.GetType().Name}, hp={gear.HitPoints}.");
            Log.Message($"[LC17 Validation] HAR MIGRATION PASS; bench={benchId}; plasteel={recovered.stackCount}; gear={gear.ThingID}");
        }
        int outfits = 0, restored = 0;
        var har = AccessTools.TypeByName("AlienRace.RaceRestrictionSettings")
            ?? throw new InvalidOperationException("HAR assembly is not loaded.");
        var canWear = AccessTools.Method(har, "CanWear", [typeof(ThingDef), typeof(ThingDef)])
            ?? throw new InvalidOperationException("HAR CanWear entry point changed.");
        // An entire suite runs in one game frame. Reuse the CPU readback instead of queuing
        // hundreds of full-size Texture2Ds for destruction at the end of that frame.
        var render = RenderTexture.GetTemporary(size, size, 24);
        Texture2D frame = null;
        Rand.PushState(121517);
        try
        {
            if (!string.IsNullOrWhiteSpace(output))
                frame = new Texture2D(size, size, TextureFormat.RGBA32, false);
            foreach (var test in active)
            {
                var route = DefDatabase<RaceApparelGraphicDef>.GetNamed("LC_RaceApparel_" + test.name);
                var race = DefDatabase<ThingDef>.GetNamed(test.race);
                var kind = DefDatabase<PawnKindDef>.GetNamed(test.kind);
                if (kind.race != race || route.raceDefName != test.race ||
                    route.entries.Count != test.suits + test.accessories ||
                    route.entries.Select(e => e.apparelDefName).Distinct().Count() != test.suits + test.accessories ||
                    route.entries.Count(e => e.apparelDefName.StartsWith("Apparel_") && e.apparelDefName.EndsWith("Suit")) != test.suits ||
                    route.entries.Count(e => e.apparelDefName.StartsWith("Accessory_")) != test.accessories)
                    throw new InvalidOperationException($"HAR coverage mismatch for {test.name}.");
                foreach (string body in test.bodies)
                {
                    string marker = $"LC17Har{test.name}{body}";
                    var retained = route.entries.Where(e => e.apparelDefName is "Apparel_MeatLanternSuit" or "Accessory_MeatLantern").ToArray();
                    Pawn pawn;
                    if (loading)
                    {
                        pawn = map.mapPawns.AllPawnsSpawned.SingleOrDefault(p => p.Name?.ToStringShort == marker);
                        if (pawn?.def != race || pawn.story.bodyType.defName != body || pawn.apparel.WornApparel.Count != retained.Length)
                            throw new InvalidOperationException($"HAR saved pawn or outfit missing: {marker}.");
                        foreach (var entry in retained)
                        {
                            var item = pawn.apparel.WornApparel.Single(a => a.def.defName == entry.apparelDefName);
                            CheckGraphic(pawn, item, entry, body);
                        }
                        Render(pawn, output, marker + "_loaded", render, frame);
                        restored++;
                        Log.Message($"[LC17 Validation] HAR RESTORED; pawn={marker}; items={retained.Length}");
                    }
                    else
                    {
                        pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, Faction.OfPlayer,
                            forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 25f));
                        if (pawn.def != race) throw new InvalidOperationException($"HAR generated {pawn.def} for {test.race}.");
                        pawn.Name = new NameSingle(marker);
                        pawn.story.bodyType = DefDatabase<BodyTypeDef>.GetNamed(body);
                        GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(map.Center, map, 20), map);
                        pawn.equipment.DestroyAllEquipment();
                    }
                    pawn.apparel.DestroyAll();
                    CheckUnmapped(pawn, canWear);
                    foreach (var entry in route.entries.OrderBy(e => e.apparelDefName))
                    {
                        var def = DefDatabase<ThingDef>.GetNamed(entry.apparelDefName);
                        if (RaceCompatibilityUtility.CanBypassHarWearRestriction(def, race) != (route.allowWear && entry.allowWear) ||
                            canWear.Invoke(null, [def, race]) is not true)
                            throw new InvalidOperationException($"HAR wear permission missing: {race}/{def}.");
                        // Review the pin and its actual backing garment in a single camera pass.
                        bool pair = def.defName.StartsWith("Accessory_", StringComparison.Ordinal);
                        if (pair)
                        {
                            string suit = def.defName[10..] switch
                            {
                                "DimensionalRefraction" => "Frequency176MHz",
                                "Censored" => "ApocalypseBird",
                                "SingingMachine" => "AllAroundHelper",
                                var unit => unit
                            };
                            pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(ThingDef.Named("Apparel_" + suit + "Suit")), false);
                        }
                        var item = (Apparel)ThingMaker.MakeThing(def);
                        pawn.apparel.Wear(item, dropReplacedApparel: false);
                        if (pair && pawn.apparel.WornApparel.Count != 2)
                            throw new InvalidOperationException($"Gift replaced suit: {test.race}/{body}/{def}.");
                        CheckGraphic(pawn, item, entry, body);
                        if (entry.apparelDefName == "Apparel_MeatLanternSuit")
                        {
                            // Exercise the unsupported body lookup without mutating the race's body or graphics tree.
                            string fallback = test.name == "Monolyn" ? "Thin" : "Female";
                            if (route.defaultFallbackBodyType != fallback ||
                                !ApparelGraphicRecordGetter.TryGetGraphicApparel(item, BodyTypeDefOf.Hulk, false, out var rec) ||
                                rec.graphic?.path != entry.wornGraphicPath + "_" + fallback)
                                throw new InvalidOperationException($"HAR missing Hulk -> {fallback} fallback for {test.race}.");
                            DrawOnMap(pawn);
                            Log.Message($"[LC17 Validation] HAR FALLBACK; race={test.name}; body={body}; Hulk -> {fallback}");
                        }
                        Render(pawn, output, $"{test.name}_{body}_{def.defName}", render, frame);
                        if (def.defName is "Apparel_ApocalypseBirdSuit" or "Apparel_WhiteNightSuit")
                        {
                            bool paradise=def.defName == "Apparel_WhiteNightSuit";
                            var wing = (Apparel)ThingMaker.MakeThing(ThingDef.Named(paradise ? "Accessory_WhiteNight" : "Accessory_ApocalypseBird"));
                            pawn.apparel.Wear(wing, dropReplacedApparel: false);
                            if (!pawn.apparel.WornApparel.Contains(item) || !pawn.apparel.WornApparel.Contains(wing))
                                throw new InvalidOperationException($"{wing.def} conflicts with suit for {test.race}.");
                            Render(pawn, output, $"{test.name}_{body}_"+(paradise?"WhiteNight":"Twilight"), render, frame);
                            outfits++;
                            if (paradise)
                            {
                                var other=(Apparel)ThingMaker.MakeThing(ThingDef.Named("Accessory_ApocalypseBird"));
                                pawn.apparel.Wear(other,dropReplacedApparel:false);
                                if (pawn.apparel.WornApparel.Count!=3)
                                    throw new InvalidOperationException($"Wings conflict on {test.race}.");
                                Render(pawn,output,$"{test.name}_{body}_BothWings",render,frame);
                                outfits++;
                            }
                        }
                        pawn.apparel.DestroyAll();
                        outfits++;
                    }
                    foreach (var entry in retained)
                        pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(entry.apparelDefName)),
                            dropReplacedApparel: false);
                    Log.Message($"[LC17 Validation] HAR WORN; race={test.name}; body={body}; entries={route.entries.Count}");
                }
            }
            Log.Message($"[LC17 Validation] HAR PASS; races={active.Length}; outfits={outfits}; renders={outfits * 4}; restoredRenders={restored * 4}; size={size}");
        }
        finally
        {
            Rand.PopState();
            if (frame != null) UnityEngine.Object.Destroy(frame);
            RenderTexture.ReleaseTemporary(render);
        }
    }

    private static void CheckUnmapped(Pawn pawn, System.Reflection.MethodInfo canWear)
    {
        // This accessory has no HAR variant in any of the four packs. A race may independently
        // forbid it. Never grant access just to exercise the graphics path.
        var def = DefDatabase<ThingDef>.GetNamed("Accessory_OneSin");
        if (RaceCompatibilityUtility.CanBypassHarWearRestriction(def, pawn.def))
            throw new InvalidOperationException($"HAR unexpectedly whitelisted {def} for {pawn.def}.");
        bool permitted = canWear.Invoke(null, [def, pawn.def]) is true;
        if (permitted && pawn.def.defName is "Kiiro_Race" or "Milira_Race")
            throw new InvalidOperationException($"HAR no longer enforces the exclusive apparel list for {pawn.def}.");
        var item = (Apparel)ThingMaker.MakeThing(def);
        try
        {
            if (permitted)
            {
                pawn.apparel.Wear(item, dropReplacedApparel: false);
                if (item.Wearer != pawn)
                    throw new InvalidOperationException($"Unmapped {def} not worn by {pawn.def}.");
            }
            if (RaceCompatibilityUtility.TryResolveGraphicRecord(item, pawn.story.bodyType, false, out _) ||
                !ApparelGraphicRecordGetter.TryGetGraphicApparel(item, pawn.story.bodyType, false, out var rec) ||
                rec.graphic?.path != def.apparel.wornGraphicPath)
                throw new InvalidOperationException($"Unexpected override of {def} for {pawn.def}.");
            if (permitted) DrawOnMap(pawn);
            Log.Message($"[LC17 Validation] HAR UNMAPPED; race={pawn.def}; item={def}; allowed={permitted}; path={rec.graphic.path}");
        }
        finally
        {
            if (item.Wearer == pawn) pawn.apparel.Remove(item);
            if (!item.Destroyed) item.Destroy();
        }
    }

    private static void DrawOnMap(Pawn pawn)
    {
        var renderer = pawn.Drawer.renderer;
        renderer.SetAllGraphicsDirty();
        renderer.EnsureGraphicsInitialized();
        renderer.RenderPawnAt(pawn.DrawPos, Rot4.South);
    }

    private static void CheckGraphic(Pawn pawn, Apparel item, RaceApparelGraphicEntry entry, string body)
    {
        var path = entry.wornGraphicPath;
        if (item.def.defName.StartsWith("Apparel_")) path += "_" + body;
        if (item.Wearer != pawn || !ApparelGraphicRecordGetter.TryGetGraphicApparel(item,
                pawn.story.bodyType, false, out var record) || record.graphic?.path != path)
            throw new InvalidOperationException($"HAR graphic mismatch: {pawn.def}/{item.def}, expected {path}.");
        foreach (string facing in new[] { "south", "east", "north" })
            if (ContentFinder<Texture2D>.Get(path + "_" + facing, false) == null)
                throw new InvalidOperationException($"HAR missing texture: {path}_{facing}.");
    }

    private static int RenderSize()
    {
        string raw = Environment.GetEnvironmentVariable("LC17_HAR_RENDER_SIZE");
        if (string.IsNullOrWhiteSpace(raw)) return 256;
        if (int.TryParse(raw, out int size) && size is >= 64 and <= 4096) return size;
        throw new ArgumentException("LC17_HAR_RENDER_SIZE must be an integer in 64..4096, e.g. 256, 512 or 1024.");
    }

    private static void Render(Pawn pawn, string output, string id, RenderTexture render, Texture2D frame)
    {
        pawn.Drawer.renderer.SetAllGraphicsDirty();
        pawn.Drawer.renderer.EnsureGraphicsInitialized();
        foreach (var facing in new[] { Rot4.South, Rot4.East, Rot4.North, Rot4.West })
        {
            Find.PawnCacheRenderer.RenderPawn(pawn, render, Vector3.zero, 0.7f, 0f, facing);
            if (frame == null) continue;
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = render;
                frame.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0);
                frame.Apply();
            }
            finally { RenderTexture.active = previous; }
            File.WriteAllBytes(Path.Combine(output, $"{id}_{facing.AsInt}.png"), frame.EncodeToPNG());
        }
    }
}
