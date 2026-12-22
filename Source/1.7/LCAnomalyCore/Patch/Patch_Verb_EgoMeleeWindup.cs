using HarmonyLib;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch;

// 在进入 Bursting 之前拦截，避免提前发出攻击通知、命中日志或写入冷却。
[HarmonyPatch(typeof(Verb), nameof(Verb.WarmupComplete))]
internal static class Patch_Verb_EgoMeleeWindup
{
    private static bool Prefix(Verb __instance)
    {
        if (__instance is not Verb_MeleeAttack melee || !melee.CasterIsPawn || melee.EquipmentSource is not { } weapon ||
            !EgoWeaponAnimationManager.TryGetHandler(weapon.def.defName, out var handler)) return true;
        var pawn = melee.CasterPawn;
        if (pawn?.equipment?.Primary != weapon || pawn.MentalStateDef == MentalStateDefOf.SocialFighting ||
            melee.CurrentTarget.Thing is not { } target) return true;
        return !handler.TryStartMeleeWindup(pawn, weapon, target, melee);
    }
}
