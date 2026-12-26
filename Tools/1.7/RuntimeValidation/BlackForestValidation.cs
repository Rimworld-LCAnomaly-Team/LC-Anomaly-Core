using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using UnityEngine;
using Verse;

namespace LC17Validation;

internal static class BlackForestValidation
{
    private static readonly string[] Birds = { "PunishingBird", "JudgementBird", "BigBird" };
    private static readonly string[] Eggs = { "LC_ForestBeak", "LC_ForestScale", "LC_ForestLamp" };

    private static MapComponent Event(Map map) =>
        map.GetComponent(GenTypes.GetTypeInAnyAssembly("LCAbnormalities.BlackForest.MapComponent_BlackForest"));

    private static void Check(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException("Black Forest: " + step);
    }

    private static void Advance(MapComponent encounter, int ticks)
    {
        for (int i = 0; i < ticks; ++i) encounter.MapComponentTick();
    }

    private static Pawn Release(Map map, string name)
    {
        var room = GameplayValidation.SpawnTestContainmentTerminal(map);
        Check(room.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named(name + "Egg"))), "capture " + name);
        Pawn bird = room.HeldPawn;
        bird.GetComp<CompAbnormalityHoldingPlatformTarget>().Escape();
        Check(bird.Spawned && bird.GetComp<CompAbnormality>().Escaped, "escape " + name);
        GameplayValidation.CleanupTestContainmentTerminal(room);
        return bird;
    }

    private static Thing FindOne(Map map, string name) =>
        map.listerThings.ThingsOfDef(ThingDef.Named(name)).SingleOrDefault();

    private static void Break(Thing target)
    {
        Check(TargetingParameters.ForAttackAny().CanTarget(new TargetInfo(target)), "cannot target " + target);
        target.TakeDamage(new DamageInfo(RimWorld.DamageDefOf.Bomb, 5000f));
        Check(target.Destroyed, "damage failed");
    }

    private static void Render(Pawn pawn)
    {
        var data = Traverse.Create(pawn);
        string original = data.Field("clip").GetValue<string>();
        int frame = data.Field("frame").GetValue<int>();
        bool right = data.Field("right").GetValue<bool>();
        string path = Environment.GetEnvironmentVariable("LC17_BIRD_FRAMES");
        var rt = RenderTexture.GetTemporary(896, 512, 24);
        var tex = new Texture2D(896, 512, TextureFormat.RGBA32, false);
        var old = RenderTexture.active;
        try
        {
            pawn.Drawer.renderer.EnsureGraphicsInitialized();
            if (!string.IsNullOrEmpty(path)) Directory.CreateDirectory(path);
            foreach (string clip in new[] { "Standing", "Walking", "Attack1", "Attack2", "Casting", "Ultimate", "WingLaserStart",
                "WingLaserFire", "WingLaserEnd", "WarpIn", "WarpOut", "Dead" })
            foreach (bool mirror in new[] { false, true })
            {
                data.Field("clip").SetValue(clip);
                data.Field("frame").SetValue(clip == "WarpIn" ? 12 : clip == "WarpOut" ? 60 : clip == "WingLaserEnd" ? 50 : clip == "Ultimate" ? 240 : 115);
                data.Field("right").SetValue(mirror);
                Find.PawnCacheRenderer.RenderPawn(pawn, rt, new Vector3(0,0,2.5f), 0.22f, 0, Rot4.South);
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0,0,896,512),0,0);
                tex.Apply();
                if (!string.IsNullOrEmpty(path))
                    File.WriteAllBytes(Path.Combine(path, clip + (mirror ? "_R" : "_L") + ".png"), tex.EncodeToPNG());
                var pixels = tex.GetPixels32();
                Check(pixels.Count(c => c.a > 20) > 120, "empty mesh " + clip);
                if (clip == "Standing")
                    Check(pixels.Count(c => c.r > 180 && c.g > 120 && c.b < 80) > 150, "missing wing eyes");
            }
            string sequence = Environment.GetEnvironmentVariable("LC17_BIRD_SEQUENCE");
            if (!string.IsNullOrEmpty(sequence))
            {
                Directory.CreateDirectory(sequence);
                data.Field("right").SetValue(false);
                int index = 0;
                foreach (var (clip, ticks) in new (string, int)[] {
                    ("Standing",220), ("Walking",200), ("WarpIn",72), ("WarpOut",72),
                    ("Attack1",200), ("Attack2",200), ("Casting",382), ("WingLaserStart",280),
                    ("WingLaserFire",240), ("WingLaserEnd",100), ("Ultimate",330), ("Dead",260) })
                {
                    data.Field("clip").SetValue(clip);
                    for (int tick = 0; tick < ticks; tick += 3)
                    {
                        data.Field("frame").SetValue(tick);
                        Find.PawnCacheRenderer.RenderPawn(pawn, rt, new Vector3(0,0,2.5f), 0.22f, 0, Rot4.South);
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0,0,896,512),0,0);
                        tex.Apply();
                        File.WriteAllBytes(Path.Combine(sequence, $"{index++:D4}.png"), tex.EncodeToPNG());
                    }
                }
            }
        }
        finally
        {
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(tex);
            data.Field("clip").SetValue(original);
            data.Field("frame").SetValue(frame);
            data.Field("right").SetValue(right);
        }
    }

    private static Pawn Merge(Map map)
    {
        var gate = FindOne(map, "LC_BossGateWay");
        var encounter = Event(map);
        Check(gate != null, "missing entrance");
        Traverse.Create(gate).Method("DrawAt", gate.DrawPos, false).GetValue();
        Advance(encounter, 1);
        for (int i = 0; i < 3; ++i)
        {
            Pawn p = (Pawn)FindOne(map, Birds[i]);
            Check(p.CurJobDef == JobDefOf.Goto || p.Position.InHorDistOf(gate.Position, 2.4f), "no gathering job");
            p.Position = gate.Position + new IntVec3(i-1, 0, 0);
            p.Notify_Teleported();
        }
        Advance(encounter, 1);
        Check(gate.Destroyed && Eggs.All(s => FindOne(map, s) != null), "merge");
        Check(!map.mapPawns.AllPawnsSpawned.Any(p => Birds.Contains(p.def.defName)), "unconsumed bird");
        return (Pawn)FindOne(map, "LC_ApocalypseBird");
    }

    private static void PlaceBeside(Pawn p, Thing target)
    {
        p.Position = GenRadial.RadialCellsAround(target.Position, 5f, false).First(c => c.InBounds(p.Map) &&
            c.Standable(p.Map) && c.GetFirstPawn(p.Map) == null && GenSight.LineOfSight(c, target.Position, p.Map));
        p.Notify_Teleported();
    }

    private static void StepStrike(Thing runner, Pawn pawn, Thing target, int from, int until)
    {
        var tick = Traverse.Create(runner).Method("Tick");
        var draw = Traverse.Create(runner).Method("DrawAt", runner.DrawPos, false);
        for (int i = from; i <= until; ++i)
        {
            int hp = target.HitPoints;
            tick.GetValue();
            if (i == 196) { Check(runner.Destroyed, "strike cleanup"); break; }
            Check(runner.Spawned && (i is 60 or 74 or 112 or 138) == (target.HitPoints != hp), $"strike at {i}, hp {hp}->{target.HitPoints}");
            if (hp == target.HitPoints) continue;
            Check(EgoWeaponAnimationManager.TryGetActive(pawn, out var play) && play.ClipId == "TwilightZenith", "missing combo");
            play.StartTick = Find.TickManager.TicksGame - i;
            draw.GetValue();
            PawnRenderUtility.DrawEquipmentAndApparelExtras(pawn, pawn.DrawPos, Rot4.East, PawnRenderFlags.None);
        }
    }

    internal static void Prepare(Map map)
    {
        var encounter = Event(map);
        var fields = Traverse.Create(encounter);
        string Stage() => fields.Field("stage").GetValue().ToString();
        var first = Release(map, Birds[0]);
        first.GetComp<CompAbnormality>().suppressEggOnDeath = true;
        Release(map, Birds[1]);
        Check(Stage() == "Idle", "two birds without third");
        Release(map, Birds[2]);
        Check(Stage() == "Idle", "wild bird triggered event");
        first.Destroy();
        first = Release(map, Birds[0]);
        Check(Stage() == "Gathering", "no gathering");
        var alert = (Alert)Activator.CreateInstance(GenTypes.GetTypeInAnyAssembly("LCAbnormalities.BlackForest.Alert_BlackForest"));
        Check(alert.GetReport().AllCulprits.Count() == 4, "entrance alert");
        Break(FindOne(map, "LC_BossGateWay"));
        Check(Stage() == "Idle", "interruption");
        first.Destroy();
        FindOne(map, Birds[1]).Destroy();
        var room = GameplayValidation.SpawnTestContainmentTerminal(map);
        Check(room.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named(Birds[1] + "Egg"))), "third capture");
        var third = room.HeldPawn;
        Release(map, Birds[0]);
        Check(third.GetComp<CompAbnormality>().Escaped, "automatic third escape");
        GameplayValidation.CleanupTestContainmentTerminal(room);
        var boss = Merge(map);
        Check(Traverse.Create(Event(Find.Maps.Single(m => m != map))).Field("stage").GetValue().ToString() == "Idle",
            "cross-map event");
        Check(!boss.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(), "spawned injured");
        boss.TakeDamage(new DamageInfo(RimWorld.DamageDefOf.Bomb, 5000));
        Check(boss.Spawned && !boss.Downed && !boss.Dead && !boss.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(), "direct damage");
        Render(boss);
        Advance(encounter, 172);
        encounter.MapComponentUpdate();
        Check(Traverse.Create(boss).Field("clip").GetValue<string>() == "Casting", "no judgement");
        for (int i = 0; i < 3; ++i)
        {
            var egg = FindOne(map, Eggs[i]);
            Check(egg.GetInspectString().Contains($"ALEPH   {egg.HitPoints} / {egg.MaxHitPoints}"), "egg label " + egg);
            var draw = Traverse.Create(egg).Method("DrawAt", egg.DrawPos, false);
            draw.GetValue();
            egg.HitPoints = egg.MaxHitPoints / 3;
            draw.GetValue();
            egg.HitPoints = egg.MaxHitPoints - 100;
            int hp = egg.HitPoints;
            var color = new[] { "Red", "Pale", "Black" }[i];
            egg.TakeDamage(new DamageInfo(DefDatabase<DamageDef>.GetNamed("LC_" + color + "Damage"), 20f));
            Check(egg.HitPoints == hp + 40, "absorption " + color);
            Check(egg.GetInspectString().Contains($"ALEPH   {hp + 40} / {egg.MaxHitPoints}"), "stale health " + color);
            egg.TakeDamage(new DamageInfo(LCAnomalyCore.Defs.DamageDefOf.LC_WhiteDamage, 50f));
            int loss = hp + 40 - egg.HitPoints;
            Check(loss == (i == 2 ? 24 : 10), $"white damage at ALEPH defense {loss}");
        }
        Break(FindOne(map, Eggs[0]));
        Check(alert.GetReport().AllCulprits.Count() == 3, "dead egg in alert");
        var lamp = FindOne(map, Eggs[2]);
        var tester = GameplayValidation.SpawnValidationColonist(map, lamp.Position);
        PlaceBeside(tester, lamp);
        tester.equipment.DestroyAllEquipment();
        tester.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_ApocalypseBird")));
        tester.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("LC_TwilightZenith"), true)
            .comps.OfType<CompAbilityEffect>().Single().Apply(lamp, LocalTargetInfo.Invalid);
        var runner = FindOne(map, "LC_TwilightStrike");
        Check(runner != null, "no strike runner");
        StepStrike(runner, tester, lamp, 1, 61);
        ValidationComponent.Remember(tester, "twilightTester");
        ValidationComponent.Remember(runner);
        ValidationComponent.Remember(boss);
        ValidationComponent.Remember(FindOne(map, Eggs[1]));
        CheckSweep(map, false);
        Log.Message("[LC17 Validation] FOREST SAVING; entrance, third escape, 24 renders, absorption, casting");
    }

    private static void CheckSweep(Map map, bool loading)
    {
        const string key = "sweepTester";
        var pawn = loading ? map.mapPawns.FreeColonistsSpawned.Single(p => ValidationComponent.IsSaved(p,key))
            : GameplayValidation.SpawnValidationColonist(map,map.Center);
        if (!loading)
        {
            pawn.equipment.DestroyAllEquipment();
            pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_ApocalypseBird")));
            var cell = GameplayValidation.FindSafeBuildingCell(map);
            pawn.Position = cell + IntVec3.East;
            pawn.Notify_Teleported();
            var wall = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel),cell,map);
            var attack = pawn.equipment.Primary.GetComp<CompEquippable>().AllVerbs.OfType<Verb_MeleeAttack>().First();
            Check(attack.TryStartCastOn(wall) && wall.HitPoints == wall.MaxHitPoints &&
                EgoWeaponAnimationManager.IsPlaying(pawn,"TwilightSweep"), "premature sweep or missing windup");
            ValidationComponent.Remember(pawn,key);
        }
        var stance = (Stance_Busy)pawn.stances.curStance;
        Check(stance.GetType().Name=="Stance_TwilightSweep", "missing sweep stance: "+stance);
        var target = stance.focusTarg.Thing;
        var verb = stance.verb;
        int total = verb.verbProps.AdjustedCooldownTicks(verb,pawn);
        for (int t = loading ? 32 : 1; t <= (loading ? 63 : 31); t++)
        {
            stance.startedTick = GenTicks.TicksGame - t;
            if (EgoWeaponAnimationManager.TryGetActive(pawn,out var clip)) clip.StartTick=stance.startedTick;
            stance.StanceTick();
            Check((target.HitPoints < target.MaxHitPoints) == (t == 63) &&
                EgoWeaponAnimationManager.TryGetActive(pawn,out var play) && play.StartTick == stance.startedTick,
                $"sweep at {t}: {target.HitPoints}/{target.MaxHitPoints}, {pawn.stances.curStance}");
        }
        if (!loading) return;
        int hp = target.HitPoints;
        stance.StanceTick();
        Check(target.HitPoints == hp && pawn.stances.curStance is Stance_Cooldown cd &&
            cd.ticksLeft == Math.Max(1,total-63), "duplicate hit or extended cooldown");
        foreach (bool disarm in new[]{false,true})
        {
            pawn.stances.CancelBusyStanceHard();
            Check(verb.TryStartCastOn(target), "second sweep failed");
            var interrupted = (Stance_Busy)pawn.stances.curStance;
            if(disarm) pawn.equipment.DestroyAllEquipment();
            else { pawn.Position += IntVec3.East; pawn.Notify_Teleported(); }
            interrupted.startedTick = GenTicks.TicksGame - 63;
            interrupted.StanceTick();
            Check(target.HitPoints == hp, "interrupted sweep hit");
            if (!disarm) { pawn.Position -= IntVec3.East; pawn.Notify_Teleported(); }
        }
        target.Destroy();
        pawn.Destroy();
        Log.Message("[LC17] Twilight sweep passed: save at 31, contact at 63, cooldown, range and disarm.");
    }

    internal static void Verify(Map map)
    {
        CheckSweep(map, true);
        var encounter = Event(map);
        var boss = (Pawn)FindOne(map, "LC_ApocalypseBird");
        var data = Traverse.Create(boss);
        Check(ValidationComponent.IsSaved(boss) && FindOne(map, Eggs[0]) == null &&
            ValidationComponent.IsSaved(FindOne(map, Eggs[1])), "boss or egg persistence");
        Check(data.Field("frame").GetValue<int>() == 100 && data.Field("clip").GetValue<string>() == "Casting", "lost animation");
        var runner = FindOne(map, "LC_TwilightStrike");
        var tester = map.mapPawns.FreeColonistsSpawned.Single(p => ValidationComponent.IsSaved(p, "twilightTester"));
        Check(ValidationComponent.IsSaved(runner) && Traverse.Create(runner).Field("age").GetValue<int>() == 61, "lost combo");
        StepStrike(runner, tester, FindOne(map, Eggs[2]), 62, 85);
        tester.equipment.DestroyAllEquipment();
        Traverse.Create(runner).Method("Tick").GetValue();
        Check(runner.Destroyed && !EgoWeaponAnimationManager.IsPlaying(tester), "equipment interruption");
        tester.Destroy();
        int Count(string name) => map.listerThings.ThingsOfDef(ThingDef.Named(name)).Count;
        int[] eggs = Birds.Select(b => Count(b + "Egg")).ToArray();
        var witness = GameplayValidation.SpawnValidationColonist(map, map.Center);
        witness.apparel.DestroyAll();
        var before = witness.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
        Advance(encounter,185);
        Check(witness.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity) > before, "judgement missed");
        witness.Destroy();
        Break(FindOne(map, Eggs[1]));
        Check(data.Field("clip").GetValue<string>() == "Standing", "judgement not interrupted");
        Advance(encounter,220+200+144+200+281);
        Check(data.Field("clip").GetValue<string>() == "WingLaserFire", "no wing attack");
        encounter.MapComponentUpdate();
        Break(FindOne(map, Eggs[2]));
        Check(data.Field("clip").GetValue<string>() == "Dead", "missing death animation");
        Advance(encounter,259);
        Check(boss.Spawned, "early removal");
        Advance(encounter,601);
        Check(boss.Destroyed, "boss cleanup");
        for (int i = 0; i < 3; ++i) Check(Count(Birds[i] + "Egg") == eggs[i] + 1, "egg return " + Birds[i]);
        foreach (string name in new[] { "EgoWeapon_ApocalypseBird", "Apparel_ApocalypseBirdSuit", "Accessory_ApocalypseBird" })
            Check(Count(name) == 1, "reward " + name);
        var wearer = GameplayValidation.SpawnValidationColonist(map, map.Center);
        wearer.apparel.DestroyAll();
        wearer.equipment.DestroyAllEquipment();
        var weapon = (ThingWithComps)FindOne(map, "EgoWeapon_ApocalypseBird");
        weapon.DeSpawn();
        wearer.equipment.AddEquipment(weapon);
        foreach (var name in new[] { "Apparel_ApocalypseBirdSuit", "Accessory_ApocalypseBird" })
            wearer.apparel.Wear((Apparel)FindOne(map, name), dropReplacedApparel: false);
        Check(wearer.apparel.WornApparel.Count == 2 && wearer.abilities.GetAbility(
            DefDatabase<AbilityDef>.GetNamed("LC_TwilightZenith"), includeTemporary: true) != null, "Twilight loadout");
        TwilightPreview.Export(wearer);
        foreach (string bird in Birds) Release(map, bird);
        var gate = FindOne(map, "LC_BossGateWay");
        Check(gate != null, "second entrance");
        var strike = wearer.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("LC_TwilightZenith"), true);
        PlaceBeside(wearer, gate);
        int gateHp = gate.HitPoints;
        var effect = strike.comps.OfType<CompAbilityEffect>().Single();
        Check(effect.Valid(new LocalTargetInfo(gate)) && !effect.Valid(new LocalTargetInfo(wearer)), "heavy strike targeting");
        effect.Apply(gate, LocalTargetInfo.Invalid);
        Check(gate.HitPoints == gateHp, "premature damage");
        StepStrike(FindOne(map, "LC_TwilightStrike"), wearer, gate, 1, 196);
        Check(gate.HitPoints < gateHp, "heavy strike damage");
        effect.Apply(gate, LocalTargetInfo.Invalid);
        runner = FindOne(map, "LC_TwilightStrike");
        wearer.Position = GenRadial.RadialCellsAround(gate.Position, 12, false).First(c =>
            !c.InHorDistOf(gate.Position, 7) && c.InBounds(map) && c.Standable(map) && c.GetFirstPawn(map) == null);
        wearer.Notify_Teleported();
        Traverse.Create(runner).Method("Tick").GetValue();
        Check(runner.Destroyed && !EgoWeaponAnimationManager.IsPlaying(wearer), "range interruption");
        Log.Message("[LC17 Validation] TWILIGHT PASS; delayed strikes, save/load, disarm and range");

        int ticks = 0;
        while (gate.Spawned && ticks++ < 2500)
        {
            // This loop runs inside one frame. Flush pending paths at each gathering
            // interval just as normal game frames would, without moving the birds.
            Find.TickManager.DoSingleTick();
            if (ticks % 30 == 0) GameplayValidation.FinishPendingPaths(map);
        }
        GameplayValidation.FinishPendingPaths(map);
        if (gate.Spawned)
            foreach (var bird in Birds)
            {
                var p = (Pawn)FindOne(map, bird);
                Log.Message($"[LC17 Validation] {bird} at {p?.Position} job={p?.CurJob} gate={gate.Position}");
            }
        Check(FindOne(map, "LC_ApocalypseBird") != null, "natural convergence");
        // During actual map ticks colonists can pick up loose rewards. Compare ground counts across
        // the deterministic settlement only, so hauling cannot mask or simulate a duplicate award.
        int weapons = Count("EgoWeapon_ApocalypseBird"), suits = Count("Apparel_ApocalypseBirdSuit"),
            wings = Count("Accessory_ApocalypseBird");
        foreach (string egg in Eggs) Break(FindOne(map, egg));
        encounter.MapComponentUpdate();
        Advance(encounter, 261);
        Check(Count("EgoWeapon_ApocalypseBird") == weapons && Count("Apparel_ApocalypseBirdSuit") == suits &&
            Count("Accessory_ApocalypseBird") == wings + 1, "repeat suppression");
        Log.Message($"[LC17 Validation] FOREST WALK PASS; ticks={ticks}");
        Log.Message("[LC17 Validation] FOREST PASS; save/load, damage, interruption, death, three eggs, Twilight");
    }
}
