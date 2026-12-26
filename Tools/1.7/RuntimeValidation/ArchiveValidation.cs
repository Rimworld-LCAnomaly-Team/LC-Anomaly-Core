using LCAnomalyCore.Comp;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Render.Weapon;
using LCAnomalyCore.Util;
using LCAnomalyCore.Misc;
using LCAnomalyCore.Defs;
using RimWorld;
using UnityEngine;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace LC17Validation;

internal static class ArchiveValidation
{
    private static void Singer(ref string __result) => __result="Enchanted";

    internal static void Render(Pawn pawn,CompAbnormality comp,string name)
    {
        var old=RenderTexture.active;
        var review=OrchardValidation.ReviewDirectory(name,"frames");
        int scale=review==null ? 1 : 3;
        var rt=RenderTexture.GetTemporary(512*scale,384*scale,24);
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
        var path=review??Environment.GetEnvironmentVariable("LC17_ARCHIVE_FRAMES");
        int clock=GenTicks.TicksGame;
        var data=Traverse.Create(comp);
        bool initialBreach=comp.Escaped;
        bool orchard=comp.GetType().Name=="OrchardComp";
        bool demo=!string.IsNullOrEmpty(path) && Environment.GetEnvironmentVariable("LC17_ARCHIVE_DEMO")=="1";
        var harmony=new Harmony("LC17Validation.Enchanted");
        var getter=AccessTools.PropertyGetter(comp.GetType(),"Unit");
        // 魅惑员工平时由歌唱机额外提交。复用同一个离屏相机单独检查这个投影。
        if (name=="Enchanted")
            harmony.Patch(getter,postfix:new HarmonyMethod(typeof(ArchiveValidation),nameof(Singer)));
        try
        {
            pawn.Drawer.renderer.EnsureGraphicsInitialized();
            if (!string.IsNullOrEmpty(path)) Directory.CreateDirectory(path);
            using var reader=new StreamReader(comp.GetType().Assembly.GetManifestResourceStream("LCAbnormalities.Clips.tsv")!);
            int count=0;
            while (reader.ReadLine() is string line)
            {
                var fields=line.Split(' ');
                if (fields[0]!=name) continue;
                string pose=fields[1];
                int duration=int.Parse(fields[3]);
                if (orchard)
                    data.Field("escaped").SetValue(initialBreach || name switch
                    {
                        "MoonPiano" => pose is not ("Idle" or "Open" or "Close" or "Playing" or "Closed"),
                        "Firebird" or "CloudedMonk" or "ForsakenMurderer" => pose is not ("Idle" or "Heal"),
                        _ => false
                    });
                bool sequence=demo && pose is "Idle" or "Run" or "Grind" or "Work" or "Hit" or "Beam" or "Three" or "Charge" or "Howl";
                int samples=sequence ? 48 : review!=null ? 8 : string.IsNullOrEmpty(path) && !orchard && !SignalsValidation.Units.Contains(name) ? 1 : 4;
                for (int i=0;i<samples;i++)
                foreach (var left in new[]{false,true})
                {
                    if (left && sequence && i>=4) continue;
                    int elapsed=duration*(i*3+1)/(samples*3);
                    if (review!=null) Find.TickManager.DebugSetTicksGame(clock+i*7);
                    data.Field("clip").SetValue(pose);
                    data.Field("started").SetValue(GenTicks.TicksGame-elapsed);
                    data.Field("until").SetValue(GenTicks.TicksGame+duration-elapsed);
                    data.Field("left").SetValue(left);
                    // The light at the end of 4_dead extends beyond the normal full-body crop.
                    float zoom=review!=null && name=="Firebird" && pose=="Fall" ? .155f : .36f;
                    Find.PawnCacheRenderer.RenderPawn(pawn,rt,new Vector3(0,0,.7f),zoom,0,Rot4.South);
                    RenderTexture.active=rt;
                    tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                    tex.Apply();
                    if (tex.GetPixels32().Count(c=>c.a>20)<120)
                        throw new InvalidOperationException($"Blank {name} {pose} at {elapsed}/{duration}");
                    count++;
                    if (demo && !left && pose==(name=="BigBadWolf"?"Quiet":"Idle") && i==0)
                    {
                        var portrait=RenderTexture.GetTemporary(1024,768,24);
                        var icon=new Texture2D(1024,768,TextureFormat.RGBA32,false);
                        try
                        {
                            Find.PawnCacheRenderer.RenderPawn(pawn,portrait,new Vector3(0,0,.54f),.82f,0,Rot4.South);
                            RenderTexture.active=portrait;
                            icon.ReadPixels(new Rect(0,0,1024,768),0,0);
                            icon.Apply();
                            File.WriteAllBytes(Path.Combine(path,$"{name}_Portrait.png"),icon.EncodeToPNG());
                        }
                        finally
                        {
                            RenderTexture.active=rt;
                            RenderTexture.ReleaseTemporary(portrait);
                            UnityEngine.Object.Destroy(icon);
                        }
                    }
                    if (!string.IsNullOrEmpty(path))
                        File.WriteAllBytes(Path.Combine(path,$"{name}_{pose}_{i}_{(left?"L":"R")}.png"),tex.EncodeToPNG());
                }
            }
            if (count<(name is "RedShoes" or "QueenBee" ? 4 : 6)) throw new InvalidOperationException("Incomplete archive index "+name);
            Log.Message($"[LC17] {name} rendered {count} skeleton samples.");
            data.Field("until").SetValue(0);
            data.Field("clip").SetValue((string)null);
            data.Field("left").SetValue(false);
        }
        finally
        {
            if (review!=null) Find.TickManager.DebugSetTicksGame(clock);
            if (orchard) data.Field("escaped").SetValue(initialBreach);
            if (name=="Enchanted") harmony.Unpatch(getter,HarmonyPatchType.Postfix,harmony.Id);
            RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(tex);
        }
    }

    private static void CheckWolfPose(Pawn pawn,CompAbnormality entity,string label,string expected)
    {
        string pose=Traverse.Create(entity).Property("WolfRoomPose").GetValue<string>();
        if (pose!=expected) throw new InvalidOperationException($"Wolf {label}: {pose} instead of {expected}");
        string path=Environment.GetEnvironmentVariable("LC17_ARCHIVE_FRAMES");
        if (string.IsNullOrEmpty(path)) return;
        var old=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(1024,768,24);
        var tex=new Texture2D(1024,768,TextureFormat.RGBA32,false);
        try
        {
            Find.PawnCacheRenderer.RenderPawn(pawn,rt,new Vector3(0,0,.54f),.82f,0,Rot4.South);
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1024,768),0,0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(path,$"Wolf_{label}.png"),tex.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(tex);
        }
    }

    public static void Checkpoint(Map map,bool load)
    {
        if (DefDatabase<ThingDef>.GetNamedSilentFail("LC_BlackHeart")==null) return;
        EgoSkillValidation.Checkpoint(map,load);
        OrchardValidation.Checkpoint(map,load);
        if (!load)
        {
            var room=GameplayValidation.SpawnTestContainmentTerminal(map);
            if (!room.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("QueenOfHatredEgg"))))
                throw new InvalidOperationException("Queen checkpoint failed");
            room.HeldAbnormality.QliphothCountCurrent=1;
            Traverse.Create(room.HeldAbnormality).Field("deaths").SetValue(2);
            return;
        }
        var unit=map.mapPawns.AllPawnsSpawned.Single(p=>p.def.defName=="QueenOfHatred").GetComp<CompAbnormality>();
        Log.Message($"[LC17] Archive loaded q={unit.QliphothCountCurrent} room={unit.HoldingPlaformTargetComp.CurrentlyContainedInRoom} deaths={Traverse.Create(unit).Field("deaths").GetValue<int>()}");
        if (unit.QliphothCountCurrent!=1 || !unit.HoldingPlaformTargetComp.CurrentlyContainedInRoom ||
            Traverse.Create(unit).Field("deaths").GetValue<int>()!=2)
            throw new InvalidOperationException("Queen checkpoint did not survive load");
        var staff=map.mapPawns.FreeColonistsSpawned.First();
        Traverse.Create(unit).Field("PeBoxProducedTemp").SetValue(16);
        // 终端在工作结算后可能立即触发下一轮熔毁，分别断言这两个时点。
        int beforeWave=-1;
        void Observe(Pawn worker,CompAbnormality target,LC_StudyResult result)
        {
            if (target==unit) beforeWave=unit.QliphothCountCurrent;
        }
        var waves=map.GetComponent<LCAnomalyCore.GameComponent.MapComponent_LCQliphothMeltdown>();
        int level=waves.MeltdownLevel;
        CompAbnormality.OnAnyAbnormalityStudyCompleted+=Observe;
        try { unit.Notify_Studied(staff); }
        finally { CompAbnormality.OnAnyAbnormalityStudyCompleted-=Observe; }
        if (beforeWave!=2) throw new InvalidOperationException("16 PE failed to end hysteria");
        bool wave=waves.MeltdownLevel>level;
        if (unit.QliphothCountCurrent!=(wave?1:2)) throw new InvalidOperationException("Unexpected post-work counter");
        if (wave) Log.Message("[LC17] Archive wave passed: 16 PE restored two, two deaths at meltdown returned counter to one.");
        Log.Message("[LC17] Archive checkpoint passed: queen counter, death tally, 16 PE recovery.");
    }

    private static void CheckArrival(Pawn pawn, bool heart)
    {
        var data=Traverse.Create(pawn.GetComp<CompAbnormality>());
        var destination=data.Field("destination");
        data.Field("until").SetValue(0);
        Job Next() => data.Method("NextJob").GetValue<Job>();
        void ExpectWait(IntVec3 cell)
        {
            destination.SetValue(cell);
            var wait=Next();
            if (wait?.def!=RimWorld.JobDefOf.Wait || wait.expiryInterval is <=0 or >15)
                throw new InvalidOperationException($"{pawn} repeated path to {cell}: {wait}");
        }
        ExpectWait(IntVec3.Invalid);
        ExpectWait(pawn.Position);
        if (heart) ExpectWait(pawn.Position+IntVec3.East*2);
        else
        {
            // 原版 Goto 到达时会同步再次查询思维树，必须在同一刻停在有效的等待任务。
            pawn.jobs.StartJob(JobMaker.MakeJob(RimWorld.JobDefOf.Goto,pawn.Position),JobCondition.InterruptForced);
            if (pawn.CurJobDef!=RimWorld.JobDefOf.Wait || pawn.CurJob.expiryInterval!=15)
                throw new InvalidOperationException($"Corridor arrival failed: {pawn.CurJob}");
        }
        if (!heart) ExpectWait(pawn.Position+IntVec3.East+IntVec3.North);
        var target=heart ? GameplayValidation.FindSafeBuildingCell(pawn.Map) :
            GenAdj.CardinalDirections.Select(d=>pawn.Position+d).First(c=>c.Standable(pawn.Map) && c.GetDoor(pawn.Map)==null);
        destination.SetValue(target);
        var move=Next();
        if (move?.def!=RimWorld.JobDefOf.Goto || move.targetA.Cell==pawn.Position ||
            !move.targetA.Cell.Standable(pawn.Map) || !move.targetA.Cell.InHorDistOf(target,heart ? 2.5f : 0f))
            throw new InvalidOperationException($"{pawn} failed to resume travel to {target}: {move}");
        if (!heart)
        {
            destination.SetValue(IntVec3.Invalid);
            data.Field("nextWarp").SetValue(0);
            data.Method("Corridor").GetValue();
            var end=destination.GetValue<IntVec3>();
            var first=Next();
            if (!end.InBounds(pawn.Map) || end.DistanceTo(pawn.Position)<5 ||
                (end.x!=pawn.Position.x && end.z!=pawn.Position.z) ||
                first?.def!=RimWorld.JobDefOf.Goto || first.targetA.Cell.DistanceTo(pawn.Position)!=1 ||
                first.targetA.Cell.DistanceTo(end)>=pawn.Position.DistanceTo(end))
                throw new InvalidOperationException($"Invalid maw path {pawn.Position} -> {first} -> {end}");
        }
        Log.Message($"[LC17] {pawn.def.defName} arrival passed, next destination {move.targetA.Cell}.");
    }

    private static void CheckBreachCombat(Pawn wolf, Pawn worker)
    {
        var map=wolf.Map;
        var room=GameplayValidation.SpawnTestContainmentTerminal(map);
        if (!room.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("LittleRedRidingHoodedMercenaryEgg"))))
            throw new InvalidOperationException("Little Red capture failed");
        var red=room.HeldPawn;
        var hunt=Traverse.Create(room.HeldAbnormality);
        var state=Traverse.Create(wolf.GetComp<CompAbnormality>());
        Pawn Target() => hunt.Method("FindCombatTarget").GetValue<Pawn>();
        bool Retreat() => state.Method("Flight").GetValue<bool>();
        if (wolf.HostileTo(red) || red.HostileTo(wolf))
            throw new InvalidOperationException("Contained Red is hostile");
        room.HeldAbnormality.HoldingPlaformTargetComp.Escape();
        if (!wolf.HostileTo(red) || !red.HostileTo(wolf) || wolf.HostileTo(wolf))
            throw new InvalidOperationException("Breach hostility did not apply in both directions");
        var center=GameplayValidation.FindSafeBuildingCell(map);
        red.Position=center;
        worker.Position=center+IntVec3.North;
        wolf.Position=map.AllCells.First(c=>!c.InHorDistOf(center,65) && c.Standable(map) && c.GetFirstPawn(map)==null);
        if (Target()!=wolf) throw new InvalidOperationException("Little Red preferred closer worker over wolf");
        hunt.Field("isHired").SetValue(true);
        hunt.Field("hiredTarget").SetValue(worker);
        if (Target()!=worker) throw new InvalidOperationException("Wolf overrode contract");
        hunt.Field("isHired").SetValue(false);
        hunt.Field("hiredTarget").SetValue(null);
        wolf.Position=center+IntVec3.East;
        state.Field("enemy").SetValue(null);
        state.Method("Target").GetValue();
        if (state.Field("enemy").GetValue<Pawn>()!=red)
            throw new InvalidOperationException("Wolf failed to pick closer hostile abnormality");
        state.Field("flightThreshold").SetValue(1f);
        if (Retreat() || state.Field("fleeing").GetValue<bool>())
            throw new InvalidOperationException("Wolf abandoned combat at health threshold");
        state.Field("fleeing").SetValue(true);
        if (Retreat() || state.Field("fleeing").GetValue<bool>())
            throw new InvalidOperationException("Wolf continued old retreat during combat");
        hunt.Field("actionTarget").SetValue(worker);
        hunt.Method("TickBreached").GetValue();
        if (hunt.Field("actionTarget").GetValue<Pawn>()!=wolf)
            throw new InvalidOperationException("Little Red kept old attack target");
        state.Field("clip").SetValue("Hit");
        float hp=red.health.summaryHealth.SummaryHealthPercent;
        state.Method("Strike").GetValue();
        if (red.health.summaryHealth.SummaryHealthPercent>=hp)
            throw new InvalidOperationException("Wolf strike did not damage hostile abnormality");
        state.Field("clip").SetValue("Rest");
        state.Field("until").SetValue(GenTicks.TicksGame+450);
        wolf.TakeDamage(new DamageInfo(LCAnomalyCore.Defs.DamageDefOf.LC_RedDamage,10f,1f,instigator:red));
        if (state.Field("until").GetValue<int>()>GenTicks.TicksGame || state.Field("combatUntil").GetValue<int>()<=GenTicks.TicksGame)
            throw new InvalidOperationException("Wolf remained asleep under attack");
        var lantern=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("MeatLanternEscaped"), LCContainmentUtility.AbnormalityFaction);
        GenSpawn.Spawn(lantern,EgoSkillValidation.ClearNeighbor(wolf),map);
        if (!lantern.HostileTo(wolf) || !wolf.HostileTo(lantern))
            throw new InvalidOperationException("Factionless Meat Lantern did not register as escaped");
        lantern.Destroy();
        wolf.DeSpawn();
        if (Target()==wolf || hunt.Field("huntedWolf").GetValue<Pawn>()!=null)
            throw new InvalidOperationException("Little Red did not release departed wolf");
        GenSpawn.Spawn(wolf,center+IntVec3.East,map);
        hunt.Method("ClearHuntMark").GetValue();
        red.Destroy();
        GameplayValidation.CleanupTestContainmentTerminal(room);
        Log.Message("[LC17] Breach combat passed: contained immunity, mutual hostility, wolf chase and damage, no combat retreat, Red long-range lock, retarget, contract, release, wake on damage and Meat Lantern.");
    }

    public static void Run(Map map)
    {
        if (DefDatabase<ThingDef>.GetNamedSilentFail("LC_BlackHeart")==null) return;
        EgoSkillValidation.Targets(map);
        OrchardValidation.Run(map);
        using var sounds = new SoundValidation();
        var names = new[]{"Censored","SingingMachine","MeltingLove","ArmyInBlack","KingOfGreed",
            "KnightOfDespair","QueenOfHatred","BigBadWolf","MountainOfSmilingBodies",
            "BlueStar","SilentOrchestra","Yin","BlackSwan","DreamingCurrent","QueenBee","RedShoes","HappyTeddy","SpiderBud"};
        var lc=Components.LC;
        int points=lc.CurWarningPoints;
        var letters=Find.LetterStack.LettersListForReading.ToHashSet();
        var saved=lc.AnomalyStatusSavedDict.ToArray();
        foreach (var name in names)
        {
            var room=GameplayValidation.SpawnTestContainmentTerminal(map);
            var entry=DefDatabase<AbnormalityCodexEntryDef>.GetNamed(name);
            bool known=entry.Discovered;
            var intel=lc.GetUnlockedCodexIntel(entry);
            var eggDef=ThingDef.Named(name+"Egg");
            var before=map.listerThings.ThingsOfDef(eggDef).ToHashSet();
            if (!room.TryCaptureThing(ThingMaker.MakeThing(eggDef))) throw new InvalidOperationException("Capture failed "+name);
            var pawn=room.HeldPawn;
            var entity=room.HeldAbnormality;
            if (pawn.def.defName!=name || entity.Escaped) throw new InvalidOperationException("Containment "+name);
            if (name=="Censored")
            {
                if (entity.Props.canWanderInContainmentRoom) throw new InvalidOperationException("Censored can wander");
                pawn.jobs.StartJob(JobMaker.MakeJob(RimWorld.JobDefOf.GotoWander,EgoSkillValidation.ClearNeighbor(pawn)),JobCondition.InterruptForced);
                Traverse.Create(entity).Method("TickContained").GetValue();
                if (pawn.CurJobDef==RimWorld.JobDefOf.GotoWander) throw new InvalidOperationException("Censored kept old wander job");
            }
            Render(pawn,entity,name);
            if (name=="QueenBee")
            {
                var drone=(Pawn)Traverse.Create(entity).Method("Spawn","LC_WorkerBee",pawn.Position).GetValue();
                Render(drone,drone.GetComp<CompAbnormality>(),"LC_WorkerBee");
                sounds.Clear();
                drone.Kill(null);
                sounds.Unit("LC_WorkerBee_Death");
                sounds.Unit("QueenBee_Death",0);
                if (map.listerThings.ThingsOfDef(ThingDef.Named("DyingQueenBee")).Count!=0)
                    throw new InvalidOperationException("Bee worker returned an egg");
            }
            if (name=="SingingMachine")
            {
                Render(pawn,entity,"Enchanted");
                sounds.CheckGrind(entity);
            }
            _=entity.GetPlatformGizmos().ToList();
            var gear=ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_"+name));
            if (gear.TryGetComp<CompEquippableAbility>()==null) throw new InvalidOperationException("No skill "+name);

            var worker=GameplayValidation.SpawnValidationColonist(map,pawn.Position);
            worker.equipment.DestroyAllEquipment();
            worker.equipment.AddEquipment((ThingWithComps)gear);
            var ability=worker.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("LC_Art_"+name),true);
            if (ability==null) throw new InvalidOperationException("No equipped skill "+name);
            var foe=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Megaspider"),Faction.OfInsects);
            GenSpawn.Spawn(foe,EgoSkillValidation.ClearNeighbor(worker),map);
            if (ability.comps.OfType<CompAbilityEffect>().Single().Valid(new LocalTargetInfo(pawn)))
                throw new InvalidOperationException("Targetable contained pawn "+name);
            if (name=="SingingMachine")
            {
                // 反噬会随机打中脑等要害。记录并吸收自己承受的红伤，
                // 让这名测试员工继续执行后续收容检查，不改动正式的反噬结算。
                int costs=0;
                void Recoil(Pawn victim,ref DamageInfo d)
                {
                    if (victim!=worker || d.Instigator!=null || d.Def!=LCAnomalyCore.Defs.DamageDefOf.LC_RedDamage || d.Amount<=0) return;
                    costs++;
                    d.SetAmount(0);
                }
                Patch_Thing_TakeDamage.OnIncomingDamage+=Recoil;
                try { EgoSkillValidation.Motion(worker,foe,ability,name); }
                finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Recoil; }
                if (costs==0) throw new InvalidOperationException("Missing Singing Machine recoil");
            }
            else EgoSkillValidation.Motion(worker,foe,ability,name);
            worker.stances.CancelBusyStanceHard();
            worker.equipment.DestroyAllEquipment();
            if (foe.Corpse is {Destroyed:false} corpse) corpse.Destroy();
            else if (!foe.Destroyed) foe.Destroy();
            bool Has(string id) => worker.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("LC_Archive"+id));
            void Finish(int count,EAnomalyWorkType work)
            {
                Traverse.Create(entity).Field("work").SetValue(work);
                Traverse.Create(entity).Field("PeBoxProducedTemp").SetValue(count);
                entity.Notify_Studied(worker);
            }
            switch (name)
            {
                case "BlackSwan":
                    Finish(10,EAnomalyWorkType.Instinct);
                    Finish(10,EAnomalyWorkType.Instinct);
                    Finish(2,EAnomalyWorkType.Instinct);
                    if (entity.QliphothCountCurrent!=3 || Traverse.Create(entity).Field("masks").GetValue<int>()!=24)
                        throw new InvalidOperationException("Brother transformations repeated");
                    break;
                case "SilentOrchestra":
                    Finish(15,EAnomalyWorkType.Attachment);
                    Finish(20,EAnomalyWorkType.Attachment);
                    if (entity.QliphothCountCurrent!=1) throw new InvalidOperationException("Concert judgement");
                    break;
                case "HappyTeddy":
                    entity.Notify_StudyStart(worker);
                    entity.Notify_StudyStart(worker);
                    if (Traverse.Create(entity).Field("grab").GetValue<int>()<=GenTicks.TicksGame)
                        throw new InvalidOperationException("Second visit did not trigger an embrace");
                    break;
                case "SpiderBud":
                    Traverse.Create(entity).Field("cocoons").SetValue(2);
                    int beforeBoxes=map.listerThings.ThingsOfDef(ThingDef.Named("EnkephalinBox")).Sum(t=>t.stackCount);
                    Finish(10,EAnomalyWorkType.Attachment);
                    if (map.listerThings.ThingsOfDef(ThingDef.Named("EnkephalinBox")).Sum(t=>t.stackCount)-beforeBoxes!=12)
                        throw new InvalidOperationException("Cocoon bonus missing");
                    break;
                case "KnightOfDespair":
                    Finish(14,EAnomalyWorkType.Attachment);
                    if (!Has("Vow")) throw new InvalidOperationException("Knight did not bless");
                    break;
                case "MeltingLove":
                    Finish(24,EAnomalyWorkType.Insight);
                    if (!Has("Love") || entity.QliphothCountCurrent!=2 || Traverse.Create(entity).Field("paused").GetValue<int>()<=GenTicks.TicksGame)
                        throw new InvalidOperationException("Heart, insight pause or normal result");
                    break;
                case "BigBadWolf":
                    CheckWolfPose(pawn,entity,"Before","Quiet");
                    Finish(5,EAnomalyWorkType.Attachment);
                    if (!Has("Eaten") || entity.QliphothCountCurrent!=1) throw new InvalidOperationException("Failed to swallow");
                    CheckWolfPose(pawn,entity,"Swallowed","Full");
                    Finish(19,EAnomalyWorkType.Instinct);
                    if (Has("Eaten")) throw new InvalidOperationException("Failed release");
                    CheckWolfPose(pawn,entity,"Released","Quiet");
                    break;
                case "ArmyInBlack":
                    Finish(0,EAnomalyWorkType.Repression);
                    if (entity.QliphothCountCurrent!=1) throw new InvalidOperationException("Bad repression should cost two points");
                    break;
            }
            if (name is "SingingMachine" or "QueenBee" or "RedShoes" or "HappyTeddy" or "SpiderBud")
            {
                if (name=="RedShoes") Traverse.Create(entity).Method("Tempt",worker).GetValue();
                entity.QliphothCountCurrent=0;
                if (entity.Escaped || room.HeldPawn!=pawn) throw new InvalidOperationException(name+" left containment");
                if (name=="RedShoes")
                {
                    var state=Traverse.Create(entity);
                    var pawnToRescue=state.Field("chosen").GetValue<Pawn>();
                    if (pawnToRescue!=null)
                    {
                        pawnToRescue.stances.stunner.StunFor(30,pawn);
                        state.Method("Shoes").GetValue();
                        if (state.Field("chosen").GetValue()!=null) throw new InvalidOperationException("Shoes rescue failed");
                    }
                    worker.Position=pawn.Position;
                    worker.Notify_Teleported();
                    Traverse.Create(worker.stances.stunner).Field("stunTicksLeft").SetValue(0);
                    state.Method("Tempt",worker).GetValue();
                    state.Method("Shoes").GetValue();
                    if (worker.equipment.Primary?.def.defName!="LC_ShoesAxe" || !Has("Shoes"))
                        throw new InvalidOperationException("Axe possession failed");
                }
            }
            else
            {
                if (name=="Yin")
                {
                    var second=GameplayValidation.SpawnTestContainmentTerminal(map);
                    if (!second.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("YangEgg"))))
                        throw new InvalidOperationException("Could not capture Yang");
                    var tool=second.HeldPawn.GetComp<CompAbnormalityTool>();
                    worker.Position=second.HeldPawn.Position;
                    worker.Notify_Teleported();
                    tool.OnEquipped(worker);
                    tool.OnEquippableTick(worker,60,1800);
                    if (entity.QliphothCountCurrent!=1 || !Has("Yang"))
                        throw new InvalidOperationException("Wearing Yang did not affect Yin");
                    var monk=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("CloudedMonk"),LCContainmentUtility.AbnormalityFaction);
                    var monkComp=monk.GetComp<CompAbnormality>();
                    monkComp.MarkRoamingWithoutAlert();
                    GenSpawn.Spawn(monk,EgoSkillValidation.ClearNeighbor(worker),map);
                    var hunter=Traverse.Create(monkComp);
                    tool.OnEquippableTick(worker,60,3600);
                    if (Has("Yang")) throw new InvalidOperationException("Yang buff remained");
                    var fish=map.mapPawns.AllPawnsSpawned.Single(p=>p.def.defName=="YangFish");
                    Render(fish,fish.GetComp<CompAbnormality>(),"YangFish");
                    if (hunter.Field("latestFish").GetValue<Pawn>()!=fish)
                        throw new InvalidOperationException("Monk missed silent Yang emergence");
                    var strip=OrchardValidation.Lane(map);
                    monk.Position=strip;
                    pawn.Position=strip+IntVec3.East*2;
                    fish.Position=strip+IntVec3.East*5;
                    hunter.Method("Acquire").GetValue();
                    if (hunter.Field("enemy").GetValue<Pawn>()!=fish) throw new InvalidOperationException("Monk ignored newest fish");
                    Traverse.Create(fish.GetComp<CompAbnormality>()).Field("asleep").SetValue(GenTicks.TicksGame+100);
                    hunter.Method("Acquire").GetValue();
                    if (hunter.Field("enemy").GetValue<Pawn>()!=pawn) throw new InvalidOperationException("Monk ignored active Yin");
                    Traverse.Create(fish.GetComp<CompAbnormality>()).Field("asleep").SetValue(0);
                    monk.Destroy();
                    if (tool.IsEquipped || tool.CanUseTool(worker).Accepted || fish.HostileTo(pawn))
                        throw new InvalidOperationException("Yin and Yang pairing failed");
                    pawn.TakeDamage(new DamageInfo(RimWorld.DamageDefOf.Blunt,10000));
                    if (pawn.Dead || Traverse.Create(entity).Field("asleep").GetValue<int>()<=GenTicks.TicksGame)
                        throw new InvalidOperationException("Yin did not enter dormancy");
                    fish.TakeDamage(new DamageInfo(RimWorld.DamageDefOf.Blunt,10000));
                    if (!pawn.Dead || !fish.Dead || !tool.CanUseTool(worker).Accepted)
                        throw new InvalidOperationException("Paired suppression failed");
                    GameplayValidation.CleanupTestContainmentTerminal(second);
                }
                else entity.HoldingPlaformTargetComp.Escape();
                if (name=="MeltingLove" && (!worker.Dead || map.mapPawns.AllPawnsSpawned.Count(p=>p.def.defName=="LC_SlimeLover")!=1))
                    throw new InvalidOperationException("Blessed worker did not become WAW slime");
                if (name=="ArmyInBlack")
                {
                    var hearts=map.mapPawns.AllPawnsSpawned.Where(p=>p.def.defName=="LC_BlackHeart").ToArray();
                    if (hearts.Length!=4) throw new InvalidOperationException("Expected four black hearts");
                    if (hearts.Any(h=>hearts.Any(other=>h.HostileTo(other))))
                        throw new InvalidOperationException("Black hearts attacked siblings");
                    CheckArrival(hearts[0],true);
                    foreach (var h in hearts) h.Kill(null);
                }
                else
                {
                    if (!entity.Escaped || !pawn.Spawned && name!="Yin") throw new InvalidOperationException("Failed breach "+name);
                    if (name=="KingOfGreed") CheckArrival(pawn,false);
                    if (name is "BlueStar" or "SilentOrchestra" or "BlackSwan" or "DreamingCurrent")
                    {
                        Traverse.Create(entity).Method("TickBreached").GetValue();
                        if (Traverse.Create(entity).Method("NextJob").GetValue() is not Job job ||
                            job.def==RimWorld.JobDefOf.Wait && job.expiryInterval<=0)
                            throw new InvalidOperationException("Invalid breach job "+name);
                    }
                    if (name=="SilentOrchestra")
                    {
                        var state=Traverse.Create(entity);
                        foreach (var color in new[]{"Pale","Black","White","Red"})
                        {
                            state.Field("since").SetValue(GenTicks.TicksGame-2000);
                            state.Field("pulse").SetValue(GenTicks.TicksGame+500);
                            state.Method("TickBreached").GetValue();
                            if (state.Property("Weakness").GetValue<DamageDef>().defName!="LC_"+color+"Damage")
                                throw new InvalidOperationException("Wrong movement weakness "+color);
                        }
                    }
                    if (name=="BigBadWolf")
                    {
                        sounds.Clear();
                        CheckBreachCombat(pawn,worker);
                        sounds.Unit("BigBadWolf_Hit");
                        sounds.Unit("BigBadWolf_Special",0);
                        var state=Traverse.Create(entity);
                        state.Field("clip").SetValue("Scratch");
                        state.Method("Strike").GetValue();
                        sounds.Unit("BigBadWolf_Death");
                        sounds.Unit("BigBadWolf_Hit");
                    }
                    sounds.Clear();
                    if (!pawn.Dead) pawn.Kill(null);
                    if (name is "Censored" or "BigBadWolf" or "SilentOrchestra" or "MountainOfSmilingBodies")
                        sounds.Unit(name+"_Death",0);
                }
                var returns=map.listerThings.ThingsOfDef(ThingDef.Named("Dying"+name)).OfType<LC_FX_Standard>().ToArray();
                if (returns.Length!=1) throw new InvalidOperationException(name+" expected one return, got "+returns.Length);
                returns[0].Complete();
                var egg=map.listerThings.ThingsOfDef(eggDef).Except(before).Single();
                egg.Destroy();
            }
            if (name=="KnightOfDespair" && Has("Vow")) throw new InvalidOperationException("Knight blessing remained");
            if (!worker.Destroyed && !worker.Dead) worker.Destroy();
            GameplayValidation.CleanupTestContainmentTerminal(room);
            if (!pawn.Destroyed) pawn.Destroy();
            entry.Discovered=false;
            if (known) entry.Discovered=true;
            if (intel!=CodexIntelSection.None) lc.UnlockCodexIntelFree(entry,intel);
        }
        foreach (var l in Find.LetterStack.LettersListForReading.Except(letters).ToArray()) Find.LetterStack.RemoveLetter(l);
        lc.CurWarningPoints=points;
        lc.AnomalyStatusSavedDict.Clear();
        foreach (var item in saved) lc.AnomalyStatusSavedDict[item.Key]=item.Value;
        Log.Message("[LC17] Archive checks passed: 19 captures including Yang, 18 skill casts, 13 breaches and returns, 4 black hearts, machine lock, blessing, infection, swallowing and release, both facings of all unit tracks.");
    }
}
