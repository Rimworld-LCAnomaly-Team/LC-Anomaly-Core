using System.Reflection;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Defs;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LC17Validation;

// 在空白测试地图上同步执行，所有测试目标都是临时收容的异想体，不推进世界时间。
public static class AbnormalityReleaseValidation
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static void CheckEggArt()
    {
        var seen = new HashSet<UnityEngine.Texture2D>();
        foreach (var egg in DefDatabase<ThingDef>.AllDefs.OfType<ThingDef_AbnormalityEgg>())
        {
            var props = egg.comps.OfType<LC_CompProperties_InteractableEgg>().Single();
            var item = ContentFinder<UnityEngine.Texture2D>.Get(egg.graphicData.texPath);
            var command = ContentFinder<UnityEngine.Texture2D>.Get(props.activateTexPath);
            if (item == null || command == null || item.width != 512 || item.height != 512 ||
                command.width != 128 || command.height != 128 || !seen.Add(item) || !seen.Add(command) ||
                props.activateTexPath != "UI/Commands/Smash" + egg.defName)
                throw new InvalidOperationException("Invalid egg art or smash command: " + egg.defName);
        }
        if (seen.Count == 0) throw new InvalidOperationException("No containment egg art loaded.");
        Log.Message($"[LC17] Egg textures loaded: {seen.Count / 2} distinct egg and command pairs.");
    }

    public static void Run(Map map)
    {
        CheckEggArt();
        CheckPaleDamage(map);
        if (map.mapPawns.AllPawnsSpawned.Any(p => p.TryGetComp<CompAbnormality>() != null
            || p.def.defName.StartsWith("LCOrdeal_", StringComparison.Ordinal)))
            throw new InvalidOperationException("Abnormality release validation requires a fresh map without active LC encounters.");

        var lc = GameComponent_LC.Instance;
        var rooms = new List<Building_AbnormalityContainmentTerminal>();
        var pawns = new List<Pawn>();
        var letters = Find.LetterStack.LettersListForReading.ToHashSet();
        var birdEggDef = DefDatabase<ThingDef>.GetNamed("PunishingBirdEgg");
        var existingEggs = map.listerThings.ThingsOfDef(birdEggDef).ToHashSet();
        var originalPoints = lc.CurWarningPoints;
        var entries = new[] { "PunishingBird", "DerFreischutz", "LittleRedRidingHoodedMercenary", "BackwardClock" }
            .Select(name => DefDatabase<AbnormalityCodexEntryDef>.GetNamed(name)).ToArray();
        var discovered = entries.ToDictionary(entry => entry, entry => entry.Discovered);
        var intel = entries.ToDictionary(entry => entry, lc.GetUnlockedCodexIntel);
        var saved = lc.AnomalyStatusSavedDict.ToArray();

        Building_AbnormalityContainmentTerminal Contain(string name)
        {
            var room = GameplayValidation.SpawnTestContainmentTerminal(map);
            rooms.Add(room);
            if (!room.TryCaptureThing(ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(name + "Egg"))))
                throw new InvalidOperationException($"Cannot contain {name} for release validation.");
            pawns.Add(room.HeldPawn);
            return room;
        }

        try
        {
            CheckMagicBullet(Contain("DerFreischutz").HeldAbnormality);
            var birdRoom = Contain("PunishingBird");
            Pawn bird = birdRoom.HeldPawn;
            CheckIdentityAndLetter(birdRoom, birdEggDef, entries[0]);
            var mercenary = Contain("LittleRedRidingHoodedMercenary").HeldAbnormality;
            var clock = Contain("BackwardClock").HeldToolComp;
            mercenary.PeBoxComp.CurAmountIndiPebox = 30;
            if (!(bool)Call(mercenary, "RequestMercenaryHunt", bird) || mercenary.parent.Faction != Faction.OfPlayer)
                throw new InvalidOperationException("Could not hire Little Red for the rewind test.");
            // 不给回溯指定真实启动者，验证目标筛选时不会抹除殖民者。
            int count = (int)Call(clock, "ExecuteTimeRewindNow", (object)null);
            if (count != 1 || !bird.Destroyed || !map.listerThings.ThingsOfDef(birdEggDef).Any(e => !existingEggs.Contains(e))
                || !mercenary.parent.Spawned || mercenary.parent.Faction != Faction.OfPlayer
                || !(bool)mercenary.GetType().GetProperty("IsHired").GetValue(mercenary))
                throw new InvalidOperationException("Rewind failed to suppress only the hostile bird and spare hired Little Red.");
            if (!(bool)Call(mercenary, "RecallFromHunt"))
                throw new InvalidOperationException("Hired Little Red cannot be recalled after rewind.");
            Log.Message("[LC17] Abnormality release checks passed: shot lock, seventh shot, masked names, escape letter, hired ally.");
        }
        finally
        {
            foreach (var room in rooms) GameplayValidation.CleanupTestContainmentTerminal(room);
            foreach (var pawn in pawns.Where(p => !p.Destroyed)) pawn.Destroy();
            foreach (var egg in map.listerThings.ThingsOfDef(birdEggDef).Except(existingEggs).ToArray()) egg.Destroy();
            foreach (var letter in Find.LetterStack.LettersListForReading.Except(letters).ToArray())
                Find.LetterStack.RemoveLetter(letter);
            lc.CurWarningPoints = originalPoints;
            lc.AnomalyStatusSavedDict.Clear();
            foreach (var item in saved) lc.AnomalyStatusSavedDict[item.Key] = item.Value;
            foreach (var entry in entries)
            {
                entry.Discovered = false;
                if (discovered[entry]) entry.Discovered = true;
                if (intel[entry] != CodexIntelSection.None) lc.UnlockCodexIntelFree(entry, intel[entry]);
            }
        }
    }

    private static void CheckMagicBullet(CompAbnormality gun)
    {
        var type = gun.GetType();
        var shots = type.GetField("shotsFired", Instance);
        var cursed = type.GetField("pendingIsCursedSeventh", Instance);
        var pending = type.GetField("pendingTargetCell", Instance);
        var origin = gun.parent.Position;
        foreach (int prior in new[] { 0, 6 })
        {
            shots.SetValue(gun, prior);
            gun.PeBoxComp.CurAmountIndiPebox = 20;
            bool first = (bool)Call(gun, "RequestMagicBulletAt", origin + IntVec3.East);
            var cell = (IntVec3)pending.GetValue(gun);
            bool second = (bool)Call(gun, "RequestMagicBulletAt", origin + IntVec3.West);
            if (!first || second || gun.PeBoxComp.CurAmountIndiPebox != 10 || (int)shots.GetValue(gun) != (prior + 1) % 7
                || (bool)cursed.GetValue(gun) != (prior == 6) || (IntVec3)pending.GetValue(gun) != cell)
                throw new InvalidOperationException($"Repeated order overwrote Magic Bullet request {prior + 1}.");
            if (prior == 6)
            {
                Call(gun, "QliphothMeltdown");
                if ((int)type.GetField("queuedMeltdownShots", Instance).GetValue(gun) != 1
                    || (IntVec3)pending.GetValue(gun) != cell || !(bool)cursed.GetValue(gun))
                    throw new InvalidOperationException("A meltdown overwrote the seventh Magic Bullet.");
            }
            // 不向殖民者实际发射第七发。
            Call(gun, "ResetFiringSequence");
        }
    }

    private static void CheckPaleDamage(Map map)
    {
        var pawn = GameplayValidation.SpawnValidationColonist(map, map.Center);
        Hediff adjustment = null;
        try
        {
            pawn.apparel.DestroyAll();
            var torso = pawn.RaceProps.body.corePart;
            float original = DamageUtils.GetPartMaxHealth(torso, pawn);
            bool ebf = ModsConfig.IsActive("V1024.EBFramework");
            if (ebf)
            {
                // 临时给这名测试员工的躯干增加 20 HP，防止仅消除日志却仍读到原版值。
                var propsType = GenTypes.GetTypeInAnyAssembly("EBF.Hediffs.HediffCompProperties_MaxHPAdjust");
                var props = (HediffCompProperties)Activator.CreateInstance(propsType);
                propsType.GetField("linearAdjustment").SetValue(props, 20);
                var def = new HediffDef
                {
                    defName = "LC17_TestTorso", label = "test torso",
                    hediffClass = typeof(HediffWithComps), comps = new() { props }
                };
                adjustment = pawn.health.AddHediff(def, torso);
            }
            float max = DamageUtils.GetPartMaxHealth(torso, pawn);
            float expected = ebf ? original + 20f : MathF.Ceiling(torso.def.hitPoints * pawn.HealthScale);
            var method = typeof(LCAnomalyCore.DamageWorker.DamageWorker_FourColor)
                .GetMethod("GetPaleDamage", BindingFlags.Static | BindingFlags.NonPublic);
            float pale = (float)method.Invoke(null, new object[] { 15f, pawn });
            float factor = Math.Max(.01f, pawn.GetStatValue(RimWorld.StatDefOf.IncomingDamageFactor));
            if (Math.Abs(max - expected) > .01f || Math.Abs(pale - Math.Max(1f, expected * .15f / factor)) > .01f)
                throw new InvalidOperationException($"Pale damage: EBF={ebf}, {original} -> {max}, expected {expected}, damage {pale}");
            var result = pawn.TakeDamage(new DamageInfo(LCAnomalyCore.Defs.DamageDefOf.LC_PaleDamage, 15f,
                weapon: ThingDef.Named("EgoWeapon_ApocalypseBird")));
            if (result.totalDamageDealt <= 0f || !pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(h => h.Part == torso))
                throw new InvalidOperationException("Twilight PALE did not injure the core part");
            Log.Message($"[LC17] PALE passed: EBF={ebf}, max HP {original} -> {max}, 15 points -> {pale}, Twilight injury");
        }
        finally
        {
            // Destroy 后测试员工仍可能进入世界人物列表，不能把动态 Def 留在测试存档里。
            if (adjustment != null) pawn.health.RemoveHediff(adjustment);
            pawn.Destroy();
        }
    }

    private static void CheckIdentityAndLetter(Building_AbnormalityContainmentTerminal room, ThingDef eggDef,
        AbnormalityCodexEntryDef entry)
    {
        var lc = GameComponent_LC.Instance;
        var bird = room.HeldPawn;
        var comp = room.HeldAbnormality;
        var egg = ThingMaker.MakeThing(eggDef);
        entry.Discovered = false;
        if (lc.TryUnlockCodexIntelWithPeBox(entry, CodexIntelSection.BasicInfo, out _) || entry.Discovered)
            throw new InvalidOperationException("An undiscovered entry was revealed by a failed purchase.");
        entry.Discovered = true;
        comp.PeBoxComp.CurAmountIndiPebox = entry.IntelUnlockCost;
        if (lc.TryUnlockCodexIntelWithPeBox(entry, CodexIntelSection.ManagementTips, out _)
            || lc.TryUnlockCodexIntelWithPeBox(entry, CodexIntelSection.All, out _)
            || comp.PeBoxComp.CurAmountIndiPebox != entry.IntelUnlockCost)
            throw new InvalidOperationException("Notes revealed before basic intel, or charged for a rejected purchase.");
        const string code = "O-02-56";
        if (bird.LabelShort != code || !egg.LabelNoCount.Contains(code) || !egg.LabelNoParenthesis.Contains(code)
            || !egg.DescriptionFlavor.Contains(code) || !egg.DescriptionDetailed.Contains(code) || egg.DescriptionHyperlinks.Any()
            || AbnormalityUtility.GetDisplayName(eggDef) != code)
            throw new InvalidOperationException($"Undisclosed name leaked: pawn={bird.LabelShort}, egg={egg.LabelNoCount}, detail={egg.DescriptionDetailed}.");

        room.EjectContents();
        int callbacks = 0;
        void Count(CompAbnormality escaped) { if (escaped == comp) callbacks++; }
        int points = lc.CurWarningPoints;
        var before = Find.LetterStack.LettersListForReading.ToHashSet();
        CompAbnormality.OnAnyAbnormalityEscaped += Count;
        try
        {
            comp.Notify_Escaped();
            comp.Notify_Escaped();
        }
        finally { CompAbnormality.OnAnyAbnormalityEscaped -= Count; }
        var added = Find.LetterStack.LettersListForReading.Except(before).ToArray();
        if (callbacks != 1 || added.Length != 1 || added[0] is not ChoiceLetter letter
            || !letter.Label.ToString().Contains(code) || !letter.Text.ToString().Contains(code)
            || letter.Text.ToString().Contains(entry.label, StringComparison.OrdinalIgnoreCase)
            || (Setting_LCAnomalyCore_Main.Settings.If_EnableLCWarning && lc.CurWarningPoints != Math.Min(100, points + comp.WarningPoints)))
            throw new InvalidOperationException($"Expected one masked breach letter and one warning event, got {added.Length} letters and {callbacks} events.");

        lc.UnlockCodexIntelFree(entry, CodexIntelSection.BasicInfo);
        if (bird.LabelShort == code || egg.LabelNoCount.Contains(code) || !egg.LabelNoCount.Contains(eggDef.label, StringComparison.OrdinalIgnoreCase)
            || AbnormalityUtility.GetDisplayName(eggDef) != entry.LabelCap.ToString())
            throw new InvalidOperationException("Unlocking basic intel did not update existing names.");
    }

    private static object Call(object instance, string method, params object[] args) =>
        instance.GetType().GetMethod(method, Instance).Invoke(instance, args);
}
