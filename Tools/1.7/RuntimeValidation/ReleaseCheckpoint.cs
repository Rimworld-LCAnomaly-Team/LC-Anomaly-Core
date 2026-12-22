using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.GameComponent;
using RimWorld;
using UnityEngine;
using Verse;

namespace LC17Validation;

// Leave several operations in flight while the game is paused. Each half runs in a fresh process.
internal static class ReleaseCheckpoint
{
    private static void Check(bool value, string step)
    {
        if (!value) throw new InvalidOperationException("LC release checkpoint: " + step);
    }

    private static object Call(object obj, string name, params object[] args) =>
        AccessTools.Method(obj.GetType(), name).Invoke(obj, args);

    private static void Advance(object obj, string method, int ticks)
    {
        var update = AccessTools.Method(obj.GetType(), method);
        for (int i = 0; i < ticks; ++i) update.Invoke(obj, null);
    }

    private static List<Thing> Things(Map map, string def) => map.listerThings.ThingsOfDef(ThingDef.Named(def));

    public static void Prepare(Map map)
    {
        TransactionValidation.SavePaidDraw(map);
        var terminal = GameplayValidation.SpawnTestContainmentTerminal(map);
        Check(terminal.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("DerFreischutzEgg"))), "gun capture");
        var gun = terminal.HeldAbnormality;
        var fields = Traverse.Create(gun);
        fields.Field("shotsFired").SetValue(5);
        gun.PeBoxComp.CurAmountIndiPebox = 30;
        var aim = gun.parent.Position + IntVec3.East;
        Check((bool)Call(gun, "RequestMagicBulletAt", aim), "sixth request");
        Advance(gun, "TickFiringSequence", 150);
        var bullet = Things(map, "MagicBullet_Request").Single();
        Traverse.Create(bullet).Field("hitIds").GetValue<HashSet<int>>().Add(gun.parent.thingIDNumber);
        Check((bool)Call(gun, "RequestMagicBulletAt", aim), "seventh request");
        Advance(gun, "TickFiringSequence", 33);
        Call(gun, "QliphothMeltdown");
        Check(fields.Field("pendingIsCursedSeventh").GetValue<bool>() && gun.PeBoxComp.CurAmountIndiPebox == 10,
            "seventh curse and price");

        var pawn = GameplayValidation.SpawnValidationColonist(map, map.Center);
        pawn.equipment.DestroyAllEquipment();
        var weapon = (ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_DerFreischutz"));
        pawn.equipment.AddEquipment(weapon);
        var status = pawn.GetComp<CompPawnStatus>();
        for (int i = 0; i < 6; ++i) Check(!(bool)Call(status, "RegisterMagicBulletHit"), "early set resonance");
        Check((bool)Call(status, "TryStartResonanceCalmCooldown", Find.TickManager.TicksGame), "initial calm");
        ValidationComponent.Remember(pawn, "resonance");
        var runner = GenSpawn.Spawn(ThingDef.Named("LC_MagicBulletSkillRunnerFX"), pawn.Position, map);
        Call(runner, "Initialize", pawn, null, map.Center.ToVector3Shifted(), Vector3.right, new FloatRange(22f, 28f), 0.8f, weapon.def);
        Advance(runner, "Tick", 15);
        BlackForestValidation.Prepare(map);
        Log.Message("[LC17 Validation] CHECKPOINT SAVING; paid reroll, sixth projectile, seventh aim, queued meltdown, barrage, set hits=6");
    }

    public static void Verify(Map map)
    {
        Check(Find.Maps.Count == 2, "satellite lost");
        foreach (var core in map.listerBuildings.AllBuildingsColonistOfClass<Building_DepartmentCore>())
            core.CompPower.PowerOn = true;
        Check(GameComponent_LC.Instance.GetManagerBulletCharges(map) == 9, "colony charges changed");
        TransactionValidation.VerifyPaidDraw(map);
        var gun = map.listerBuildings.AllBuildingsColonistOfClass<Building_AbnormalityContainmentTerminal>()
            .Single(t => t.HeldPawn?.def.defName == "DerFreischutz").HeldAbnormality;
        var fields = Traverse.Create(gun);
        var bullet = Things(map, "MagicBullet_Request").Single();
        Check(Traverse.Create(bullet).Field("hitIds").GetValue<HashSet<int>>().Contains(gun.parent.thingIDNumber),
            "projectile hit history");
        var pawn = map.mapPawns.FreeColonistsSpawned.Single(p => ValidationComponent.IsSaved(p, "resonance"));
        var status = pawn.GetComp<CompPawnStatus>();
        Check((bool)Call(status, "RegisterMagicBulletHit") && !(bool)Call(status, "RegisterMagicBulletHit"), "seventh set hit");
        int cooldownStart = Traverse.Create(status).Field("resonanceLastCalmTick").GetValue<int>();
        Check(cooldownStart >= 0 && !(bool)Call(status, "TryStartResonanceCalmCooldown", cooldownStart + 59)
            && (bool)Call(status, "TryStartResonanceCalmCooldown", cooldownStart + 60), "calm cooldown");
        var runner = Things(map, "LC_MagicBulletSkillRunnerFX").Single();
        Advance(runner, "Tick", 13);
        Check(!runner.Destroyed && Traverse.Create(runner).Field("beamsFired").GetValue<bool>()
            && Things(map, "LC_MagicBulletBeamFX").Count >= 2, "barrage did not fire");
        var aim = gun.parent.Position + IntVec3.West;
        Check(fields.Field("pendingIsCursedSeventh").GetValue<bool>() && fields.Field("queuedMeltdownShots").GetValue<int>() == 1
            && !(bool)Call(gun, "RequestMagicBulletAt", aim) && gun.PeBoxComp.CurAmountIndiPebox == 10, "aim overwritten");
        Advance(gun, "TickFiringSequence", 260);
        Check(Things(map, "MagicBullet_Request").Count == 3 && gun.PeBoxComp.CurAmountIndiPebox == 10,
            "expected sixth, seventh and one meltdown shot");
        Check((bool)Call(gun, "RequestMagicBulletAt", aim) && !fields.Field("pendingIsCursedSeventh").GetValue<bool>()
            && fields.Field("shotsFired").GetValue<int>() == 1 && gun.PeBoxComp.CurAmountIndiPebox == 0, "eighth request");
        Advance(gun, "TickFiringSequence", 150);
        Check(Things(map, "MagicBullet_Request").Count == 4, "eighth projectile");
        BlackForestValidation.Verify(map);
        Log.Message("[LC17 Validation] CHECKPOINT PASS; shared=9, reroll retry, shots=6/7/8 + meltdown, hit history, barrage, set resonance and cooldown");
    }
}
