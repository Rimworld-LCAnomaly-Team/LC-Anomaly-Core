using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LC17Validation;

/// <summary>仅测试进程拦截靶子的伤害，实际执行各异想体自己的攻击事件。</summary>
internal static class DirectAttackValidation
{
    private static Pawn target;
    private static int damageEvents;

    private static bool Absorb(Pawn __instance, ref bool __1)
    {
        if (__instance != target) return true;
        damageEvents++;
        __1 = true;
        return false;
    }

    internal static void Run(Pawn employee)
    {
        var patch = new Harmony("LC17Validation.DirectAttack");
        var settings = Setting_LCAnomalyCore_Main.Settings;
        var previous = settings.HitMode;
        target = employee;
        Rand.PushState(121305);
        try
        {
            patch.Patch(AccessTools.Method(typeof(Pawn), "PreApplyDamage"),
                prefix: new HarmonyMethod(typeof(DirectAttackValidation), nameof(Absorb)));
            foreach (string kind in new[] { "PunishingBird", "Schadenfreude", "LaetitiaMonster",
                "FuneralOfDeadButterflies", "LittleRedRidingHoodedMercenary" })
            {
                var actor = PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed(kind),
                    LCContainmentUtility.AbnormalityFaction, forceGenerateNewPawn: true));
                try
                {
                    GenSpawn.Spawn(actor, target.Position + IntVec3.East, target.Map);
                    var comp = actor.GetComp<CompAbnormality>();
                    comp?.Notify_Escaped();
                    var state = Traverse.Create(comp);
                    switch (kind)
                    {
                        case "PunishingBird":
                            Verify(kind, 1, () => state.Method("ApplyCalmPeckImpact", target).GetValue());
                            break;
                        case "Schadenfreude":
                            Verify(kind, 1, () =>
                            {
                                state.Field("pendingDrillTarget").SetValue(target);
                                state.Method("DeliverDrillStrikeImpact", actor).GetValue();
                            });
                            break;
                        case "LaetitiaMonster":
                            Verify(kind, 2, () => Traverse.Create(actor).Method("AttackDirect", target).GetValue());
                            break;
                        case "FuneralOfDeadButterflies":
                            actor.Position = target.Position + IntVec3.East * 4;
                            Verify(kind, 2, () =>
                            {
                                state.Field("pendingSalvoTarget").SetValue(target);
                                state.Method("ExecutePendingSalvoImpact").GetValue();
                            });
                            break;
                        case "LittleRedRidingHoodedMercenary":
                            var action = AccessTools.Field(comp.GetType(), "actionState");
                            action.SetValue(comp, Enum.Parse(action.FieldType, "AttackAxe"));
                            Verify(kind, 1, () => state.Method("ExecuteSickleStrike", actor, target, 5f, false, false).GetValue());
                            actor.Position = target.Position + IntVec3.East * 4;
                            Verify(kind + " buckshot", 2, () =>
                            {
                                state.Method("ExecuteShotgunBlast", actor, target, true).GetValue();
                                var pellets = actor.Position.GetThingList(actor.Map).OfType<Projectile>().Where(p => p.Launcher == actor).ToList();
                                if (pellets.Count != 2) throw new InvalidOperationException("Expected two pellets.");
                                damageEvents = pellets.Count(p => p.usedTarget.Thing == target && (p.HitFlags & ProjectileHitFlags.IntendedTarget) != 0);
                                foreach (var pellet in pellets) pellet.Destroy();
                            });
                            break;
                    }
                }
                finally
                {
                    if (actor.Spawned) actor.DeSpawn();
                    if (!actor.Destroyed) actor.Destroy();
                }
            }
            Log.Message("[LC17 Validation] DIRECT HIT PASS; peck, drill, stun, dual damage, sickle and buckshot");
        }
        finally
        {
            patch.UnpatchAll(patch.Id);
            target = null;
            settings.HitMode = previous;
            Rand.PopState();
        }
    }

    private static void Verify(string name, int parts, Action attack)
    {
        var settings = Setting_LCAnomalyCore_Main.Settings;
        bool hit = false, missed = false;
        settings.HitMode = LCHitMode.Lobotomy;
        for (int i = 0; i < 96 && !(hit && missed); i++)
        {
            damageEvents = 0;
            attack();
            if (damageEvents == parts) hit = true;
            else if (damageEvents == 0) missed = true;
            else throw new InvalidOperationException($"{name} applied only {damageEvents} of {parts} parts.");
        }
        if (!hit || !missed) throw new InvalidOperationException($"{name} hit={hit} miss={missed}");
        foreach (var mode in new[] { LCHitMode.Vanilla, LCHitMode.Guaranteed })
        {
            settings.HitMode = mode;
            damageEvents = 0;
            attack();
            if (damageEvents != parts) throw new InvalidOperationException($"{name} failed in {mode}");
        }
    }
}
